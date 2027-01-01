using System.IO.Compression;
using Game.Rules;

namespace Game.Server;

/// <summary>A person's place in a room. Kept in a file with it.</summary>
sealed class Seat
{
    public int id, country = -1;
    public bool standIn, ready;
    /// <summary>When the person last closed the match, null while it is open.</summary>
    public DateTime? left;
    /// <summary>Number of the last chat line seen.</summary>
    public int read;
    // Since then: provinces at that time, money earned, what happened.
    public int before;
    public double money;
    public List<NewsData> news = [];
}

/// <summary>A chat line and who may read it.</summary>
sealed class Spoken
{
    public LineData line;
    public int from;
    /// <summary>Persons; null for everybody.</summary>
    public int[] to;
}

/// <summary>What a room keeps in its file.</summary>
sealed class RoomFile
{
    public int id, level, winner = -1, scenario;
    /// <summary>Which of <see cref="MatchMaps"/>; files from before there was a choice do not say.</summary>
    public int map = MatchMaps.Newest;
    public string code;
    /// <summary>Open rooms are for everybody and start by themselves.</summary>
    public bool quick, open;
    public RoomState state;
    public DateTime made, over;
    public List<Seat> seats = [];
    public List<Spoken> spoken = [];
    public int lines;
}

/// <summary>A room and its match. Everything in here happens under the lock of the hub.</summary>
sealed class Room(RoomFile file, Limits limits)
{
    const int MostNews = 12, MostLines = 200;
    /// <summary>Real seconds the clock may fall behind before the rest is dropped, as after the computer slept.</summary>
    const double MostOwed = 5;

    public readonly RoomFile File = file;
    public Match Match { get; private set; }
    /// <summary>Number of the map the match is or will be played on.</summary>
    public int Map => File.map;
    /// <summary>The file no longer says what is true; the match has moved since it was saved.</summary>
    public bool Dirty = true, MatchDirty;

    /// <summary>When an open room starts, or null while too few people are there.</summary>
    public DateTime? Starts;
    public double StartsIn => Starts == null ? -1 : Math.Max(0, (Starts.Value - DateTime.UtcNow).TotalSeconds);
    public Scenario Scenario => (Scenario)File.scenario;
    /// <summary>Countries people may take in this room.</summary>
    public bool[] SeatsOn(MatchMap map) => map.PlanOf(Scenario)?.Seats ?? map.playable;

    readonly List<Command> waiting = [];
    double owed, sinceSent;
    /// <summary>An order was carried out; whoever gave it waits to see it.</summary>
    bool acted;
    Witness witness;

    public bool Running => File.state == RoomState.Running;
    public Seat Of(int person) => File.seats.Find(s => s.id == person);
    /// <summary>Orders as they were carried out, for the journal.</summary>
    public Action<DueData> Done;
    /// <summary>Somebody has left an open match to a computer.</summary>
    public Action<int> Fled;
    /// <summary>A computer took over or gave back.</summary>
    public bool SeatsChanged;

    public void Begin(MatchMap map, int seed)
    {
        File.state = RoomState.Running;
        Take(Match.New(map, c => File.seats.Exists(s => s.country == c), File.quick, (Difficulty)File.level, seed, Scenario), Map);
        foreach (var s in File.seats)
        {
            s.left = DateTime.UtcNow;
            s.before = Match.World.CountProvinces(s.country);
        }
        Dirty = MatchDirty = true;
    }

    public void Take(Match match, int map)
    {
        (Match, File.map) = (match, map);
        var w = match.World;
        witness = new Witness(w);
        w.ProvinceCaptured += (p, from, to) =>
        {
            Tell(to, NewsKind.Taken, p, from);
            Tell(from, NewsKind.Lost, p, to);
        };
        w.ResearchFinished += (c, t) => Tell(c, NewsKind.Researched, -1, c, (int)t);
        w.WorksStruck += (f, p, _) => { if (f.Count > 0) Tell(w.OwnerOf(p), NewsKind.Wrecked, p, f.Owner, (int)Math.Round(w.DamageOf(p) * 100)); };
        w.BlockadeChanged += (p, by) => { if (by >= 0) Tell(w.OwnerOf(p), NewsKind.Blockade, p, by); };
        w.TradeChanged += (t, by) =>
        {
            if (by < 0) return;
            Tell(t.A, NewsKind.Freighter, t.From, by);
            Tell(t.B, NewsKind.Freighter, t.To, by);
        };
        w.RevoltStarted += p => Tell(w.OwnerOf(p), NewsKind.Revolt, p, -1);
        w.Incited += (p, by) => Tell(w.OwnerOf(p), NewsKind.Incited, p, by);
        // Armies that came for somebody who was away, and what the planes left of them.
        var stopped = new Dictionary<int, (int size, NewsData news)>();
        w.FlightStarted += f => { if (f.Guards && f.Target != null && !stopped.ContainsKey(f.Target.Id)) stopped[f.Target.Id] = (f.Target.Size, null); };
        w.AirStruck += (f, target, lost) =>
        {
            Down(f.Owner, lost);
            if (!f.Guards || !stopped.TryGetValue(target.Id, out var s)) return;
            var seat = File.seats.Find(x => x.country == f.Owner);
            if (seat?.left == null) return;
            if (s.news == null || !seat.news.Contains(s.news))
            {
                Tell(f.Owner, NewsKind.Stopped, target.To, target.Owner, s.size);
                stopped[target.Id] = (s.size, seat.news[^1]);
            }
            stopped[target.Id].news.more = target.Size;
        };
        w.WorksStruck += (f, _, lost) => Down(f.Owner, lost);
        w.PlanesFled += (c, from, to, away, lost) =>
        {
            if (away > 0) Tell(c, NewsKind.Fled, from, c, away, to);
            Down(c, lost);
        };
        w.ProjectStarted += (c, k, p) => { if (k == Project.Space) foreach (var s in File.seats) if (s.country != c) Tell(s.country, NewsKind.Project, p, c, (int)k); };
        w.ProjectFinished += (c, k, p) => Tell(c, NewsKind.Project, p, c, (int)k);
        w.ProjectLost += (c, k, p) => Tell(c, NewsKind.Razed, p, c, (int)k);
        w.CountryRose += (c, p) =>
        {
            foreach (var s in File.seats) if (s.country != c && (match.World.AtWar(s.country, c) || File.seats.Exists(x => x.country == c))) Tell(s.country, NewsKind.Rose, p, c);
        };
        w.CountryFell += c => { if (File.seats.Exists(s => s.country == c)) TellOthers(c, NewsKind.Fell); };
    }

    /// <summary>All planes lost while somebody was away are one piece of news.</summary>
    void Down(int country, int lost)
    {
        var seat = File.seats.Find(s => s.country == country);
        if (lost == 0 || seat?.left == null) return;
        var known = seat.news.Find(n => n.kind == (int)NewsKind.Downed);
        if (known != null) known.what += lost; else Tell(country, NewsKind.Downed, -1, country, lost);
    }

    void Tell(int country, NewsKind kind, int province, int other, int what = 0, int more = 0)
    {
        var seat = File.seats.Find(s => s.country == country);
        if (seat?.left == null) return;
        seat.news.Add(new NewsData { kind = (int)kind, province = province, country = other, what = what, more = more });
        if (seat.news.Count > MostNews) seat.news.RemoveAt(0);
    }

    void TellOthers(int country, NewsKind kind)
    {
        foreach (var s in File.seats) if (s.country != country) Tell(s.country, kind, -1, country);
    }

    /// <summary>Orders are carried out at the beginning of the next tick, a fraction of a second away.</summary>
    public void Order(Command c) => waiting.Add(c);

    /// <summary>Orders that turned out not to be possible.</summary>
    public readonly List<(Command command, CommandResult result)> Refused = [];

    public void Advance(double seconds)
    {
        if (!Running) return;
        sinceSent += seconds;
        owed = Math.Min(owed + seconds * limits.Speed, MostOwed * Math.Max(1, limits.Speed));
        double tick = Match.Step / Match.Rate;
        while (owed >= tick && Running)
        {
            owed -= tick;
            RunTick();
        }
    }

    public void RunTick()
    {
        foreach (var c in waiting) Carry(c);
        waiting.Clear();
        Match.Run();
        MatchDirty = true;
        if (Match.World.Time % World.Hour < Match.Step)
            foreach (var s in File.seats) if (s.left != null) s.money += Math.Max(0, Match.World.IncomeOf(s.country, Resource.Money));
        if (Match.World.Winner < 0) return;
        File.state = RoomState.Over;
        File.winner = Match.World.Winner;
        File.over = DateTime.UtcNow;
        Dirty = true;
    }

    /// <summary>Carries out an order now and writes down when, so that the match can be played again after a crash.</summary>
    public void Carry(Command c)
    {
        var due = new DueData { tick = Match.Tick, command = c };
        var result = Match.Do(c);
        acted = true;
        Done?.Invoke(due);
        if (result != CommandResult.Ok) Refused.Add((c, result));
    }

    /// <summary>Whether it is time to show everybody how the match stands.</summary>
    public bool TimeToShow => acted || !Running || sinceSent >= (File.quick ? .2 : .4);

    /// <summary>What a player has to be told since the last time.</summary>
    public RunData Show(Lens lens) => new() { room = File.id, view = Pack(lens.Look(witness)) };

    /// <summary>All a player may know, for a game that has just opened the match.</summary>
    public Lens Look(int country, out string view)
    {
        var lens = new Lens(Match.World, country);
        view = Pack(lens.Look());
        return lens;
    }

    /// <summary>Everybody has been told.</summary>
    public void Shown()
    {
        witness.Clear();
        acted = false;
        sinceSent = 0;
    }

    public static string Pack(byte[] save)
    {
        var stream = new MemoryStream();
        using (var zip = new GZipStream(stream, CompressionLevel.Fastest)) zip.Write(save);
        return Convert.ToBase64String(stream.ToArray());
    }

    // ---- Coming and going ----

    /// <summary>The person opens the match. Returns what happened meanwhile, or null after a short absence.</summary>
    public AwayData Return(Seat seat)
    {
        AwayData away = null;
        double gone = seat.left == null ? 0 : (DateTime.UtcNow - seat.left.Value).TotalSeconds;
        if (gone >= limits.WorthTelling(File.quick) && Match.World.Winner < 0)
        {
            var raid = Raid(seat.country);
            var news = new List<NewsData>(seat.news);
            if (raid != null) news.Insert(0, raid);
            away = new AwayData { seconds = gone, money = seat.money, before = seat.before, now = Match.World.CountProvinces(seat.country), news = [.. news] };
        }
        seat.left = null;
        seat.news.Clear();
        seat.money = 0;
        seat.read = File.lines;
        if (seat.standIn)
        {
            seat.standIn = false;
            Order(Command.GiveBack(seat.country));
        }
        Dirty = SeatsChanged = true;
        return away;
    }

    public void Go(Seat seat)
    {
        seat.left = DateTime.UtcNow;
        seat.read = File.lines;
        if (Match != null) seat.before = Match.World.CountProvinces(seat.country);
        Dirty = SeatsChanged = true;
    }

    /// <summary>Lets a computer look after countries whose people have been away for too long.</summary>
    public void WatchSeats()
    {
        if (!Running) return;
        foreach (var s in File.seats)
        {
            if (s.standIn || s.left == null || Match.World.HasFallen(s.country) || (DateTime.UtcNow - s.left.Value).TotalSeconds < limits.StandInAfter(File)) continue;
            s.standIn = Dirty = SeatsChanged = true;
            Order(Command.StandIn(s.country));
            TellOthers(s.country, NewsKind.StandIn);
            if (File.open) Fled?.Invoke(s.id);
        }
    }

    /// <summary>Somebody wants to be forgotten: nothing they said stays, and a computer takes the country for good.</summary>
    public void Forget(int person)
    {
        Dirty |= File.spoken.RemoveAll(s => s.from == person) > 0;
        if (Of(person) is not { } seat) return;
        seat.news.Clear();
        Dirty = SeatsChanged = true;
        if (!Running || seat.standIn) return;
        seat.left ??= DateTime.UtcNow;
        seat.standIn = true;
        Order(Command.StandIn(seat.country));
        TellOthers(seat.country, NewsKind.StandIn);
    }

    /// <summary>The next enemy army on its way to land of this country, with the real seconds until it is there.</summary>
    public NewsData Raid(int country)
    {
        if (!Running) return null;
        var w = Match.World;
        NewsData next = null;
        foreach (var a in w.Armies)
        {
            if (!a.OnRoad || !w.AtWar(a.Owner, country)) continue;
            int goal = a.Path.Count > 0 ? a.Path[^1] : a.To;
            if (w.OwnerOf(goal) != country) continue;
            double seconds = w.TimeLeft(a) / Match.Rate;
            if (next == null || seconds < next.seconds) next = new NewsData { kind = (int)NewsKind.Raid, province = goal, country = a.Owner, what = a.Size, seconds = seconds };
        }
        return next;
    }

    // ---- Chat ----

    public Spoken Speak(Seat from, string name, SayData say)
    {
        int[] to = null;
        if (say.to == Wire.Allies && Match != null)
        {
            var pact = Match.World.PactOf(from.country);
            to = [.. File.seats.FindAll(s => pact.Contains(s.country)).ConvertAll(s => s.id)];
        }
        else if (say.to >= 0)
        {
            var other = File.seats.Find(s => s.country == say.to);
            if (other == null) return null;
            to = [from.id, other.id];
        }
        var spoken = new Spoken
        {
            from = from.id,
            to = to,
            line = new LineData { room = File.id, number = ++File.lines, country = from.country, to = say.to, sign = say.sign, province = say.province, name = name, text = say.text }
        };
        File.spoken.Add(spoken);
        if (File.spoken.Count > MostLines) File.spoken.RemoveAt(0);
        Dirty = true;
        return spoken;
    }

    public static bool MayRead(Spoken s, Person person) => (s.to == null || Array.IndexOf(s.to, person.id) >= 0) && !person.blocked.Contains(s.from);
    public LineData[] LinesFor(Person person) => [.. File.spoken.FindAll(s => MayRead(s, person)).ConvertAll(s => s.line)];
    public int Unread(Seat seat, Person person) => File.spoken.FindAll(s => s.line.number > seat.read && s.from != seat.id && MayRead(s, person)).Count;
}
