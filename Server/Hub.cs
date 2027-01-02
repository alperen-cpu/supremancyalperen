using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Game.Rules;

namespace Game.Server;

/// <summary>Knows all people, rooms and open connections. One lock guards everything; work under it takes milliseconds.</summary>
sealed class Hub(MatchMaps maps, Store store, Limits limits, Passport passport, Apple apple, ILogger<Hub> log) : BackgroundService
{
    readonly object gate = new();
    readonly PersonsFile persons = store.LoadPersons();
    readonly List<Room> rooms = [];
    readonly List<Line> lines = [];
    bool personsDirty;
    /// <summary>Numbers of those who may not come in any more.</summary>
    HashSet<int> banned = store.LoadBanned();
    /// <summary>Newcomers of today from every address, and complaints of today by every person.</summary>
    readonly Dictionary<string, int> newcomers = [], summaries = [], going = [];
    readonly Dictionary<int, HashSet<(int, int)>> complaints = [];
    /// <summary>How much every person has said lately. By person, so that a new connection does not help.</summary>
    readonly Dictionary<int, Talk> talks = [];
    sealed class Talk { public double left; public DateTime last, until; public int times; }
    /// <summary>Not set at first, so that old complaints also go on a server that is restarted every day.</summary>
    DateTime today;
    readonly DateTime started = DateTime.UtcNow;

    // ---- Clock ----

    protected override async Task ExecuteAsync(CancellationToken stopping)
    {
        lock (gate)
        {
            foreach (var room in store.LoadRooms(maps, limits, log)) Keep(room);
            log.LogInformation("{rooms} oda açıldı", rooms.Count);
            foreach (var p in persons.persons)
            {
                // From before anybody looked at this.
                if (p.seen == default) (p.seen, p.played) = (DateTime.UtcNow, true);
            }
            OpenLobbies();
        }
        var watch = Stopwatch.StartNew();
        double before = 0, nextSave = limits.SaveEvery, nextLook = 0;
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(40));
        try
        {
            while (await timer.WaitForNextTickAsync(stopping))
            {
                double now = watch.Elapsed.TotalSeconds;
                lock (gate)
                {
                    foreach (var room in rooms.ToArray()) Safely(room, () => Drive(room, now - before));
                    if (now >= nextLook)
                    {
                        nextLook = now + 1;
                        // A phone that lost its network says nothing at all, not even goodbye.
                        foreach (var l in lines) if (l.Silence > Wire.Silence || l.Person == null && l.Age > limits.Greeting) l.Cut();
                        foreach (var room in rooms.ToArray()) Safely(room, () => Look(room));
                        OpenLobbies();
                        if (personsDirty) store.Save(persons);
                        personsDirty = false;
                    }
                    if (now >= nextSave)
                    {
                        nextSave = now + limits.SaveEvery;
                        Tidy();
                        foreach (var room in rooms) if (room.MatchDirty) Safely(room, () => store.SaveMatch(room));
                    }
                }
                before = now;
            }
        }
        catch (OperationCanceledException) { }
        lock (gate)
        {
            foreach (var room in rooms)
            {
                if (room.MatchDirty) store.SaveMatch(room);
                if (!Unwritten(room)) store.SaveRoom(room);
            }
            store.Save(persons);
        }
    }

    /// <summary>One broken match must not stop the others.</summary>
    void Safely(Room room, Action work)
    {
        try
        {
            work();
        }
        catch (Exception e)
        {
            log.LogError(e, "Oda {id} hata verdi", room.File.id);
        }
    }

    void Drive(Room room, double seconds)
    {
        if (!room.Running) return;
        room.Advance(seconds);
        if (room.TimeToShow) Tell(room);
        foreach (var (command, result) in room.Refused)
        {
            var seat = room.File.seats.Find(s => s.country == command.country);
            foreach (var l in lines) if (l.Match == room && l.Person.id == seat?.id) l.Send(Wire.Refused, new RefusedData { room = room.File.id, kind = command.kind, result = (int)result });
        }
        room.Refused.Clear();
        if (room.File.state == RoomState.Over) Remember(room);
    }

    /// <summary>Keeps what the match teaches about how fair the game is. No names and no numbers of people.</summary>
    void Remember(Room room)
    {
        var file = room.File;
        var report = MatchReport.Of(room.Match.World, maps[room.Map], room.Map, c => file.seats.Exists(s => s.country == c), (Difficulty)file.level, file.open ? ReportSource.Open : ReportSource.Friends, file.quick, "");
        if (report == null) return;
        foreach (var c in report.countries) c.left = file.seats.Exists(s => s.country == c.country && s.standIn);
        store.Remember(report);
    }

    /// <summary>A phone tells of a match against computers. Nobody asks who it is.</summary>
    void Hear(Line line, MatchReport report)
    {
        var counted = report.going ? going : summaries;
        counted.TryGetValue(line.Address, out int today);
        // Only the server knows about matches among people.
        report.source = (int)ReportSource.Device;
        if (today >= (report.going ? limits.GoingPerAddress : limits.SummariesPerAddress) || !report.IsSound())
        {
            line.Cut();
            return;
        }
        counted[line.Address] = today + 1;
        if (report.going) store.RememberGoing(report, limits.MostGoing);
        else store.Remember(report);
        line.Send(Wire.Kept, new RoomData());
    }

    /// <summary>Everybody gets a view of their own.</summary>
    void Tell(Room room)
    {
        foreach (var l in lines) if (l.Match == room) l.Send(Wire.Run, room.Show(l.Lens));
        room.Shown();
    }

    /// <summary>Once a second: absent people, old rooms, files.</summary>
    void Look(Room room)
    {
        room.WatchSeats();
        if (room.File.open && room.File.state == RoomState.Waiting) Watch(room);
        if (room.SeatsChanged)
        {
            room.SeatsChanged = false;
            foreach (var l in lines) if (l.Match == room) l.Send(Wire.Seats, new SeatsData { room = room.File.id, seats = SeatsOf(room, l.Person) });
        }
        var now = DateTime.UtcNow;
        if (room.File.state == RoomState.Over && now - room.File.over > (room.File.open ? limits.KeepOpenOver : limits.KeepOver) || room.File.state == RoomState.Waiting && !room.File.open && now - room.File.made > limits.KeepWaiting)
        {
            rooms.Remove(room);
            store.Delete(room);
            foreach (var l in lines)
            {
                if (l.Match == room) l.Match = null;
                if (l.Lobby == room) l.Lobby = null;
            }
        }
        else if (room.Dirty && !Unwritten(room)) store.SaveRoom(room);
    }

    void Keep(Room room)
    {
        rooms.Add(room);
        room.Done = due => store.Note(room, due);
        room.Fled = id =>
        {
            // Not their fault when the server itself was away.
            if (DateTime.UtcNow - started < TimeSpan.FromMinutes(limits.FledWait >= 60 ? 5 : 0) || PersonOf(id) is not { } person) return;
            person.fled.Add(new Person.Flight { room = room.File.id, at = DateTime.UtcNow });
            personsDirty = true;
        };
    }

    /// <summary>Forgets people who never played, and looks who has been banned.</summary>
    void Tidy()
    {
        var now = DateTime.UtcNow;
        if (now.Date != today)
        {
            today = now.Date;
            newcomers.Clear();
            summaries.Clear();
            going.Clear();
            complaints.Clear();
            store.TidyReports(now.AddDays(-limits.ForgetReports));
        }
        foreach (var (id, t) in talks) if (now - t.last > TimeSpan.FromMinutes(10) && now > t.until) talks.Remove(id);
        banned = store.LoadBanned();
        foreach (var l in lines)
        {
            if (l.Person == null || !Banned(l.Person)) continue;
            Fail(l, Trouble.Banned);
            l.Person = Leave(l);
        }
        var here = new HashSet<int>();
        foreach (var l in lines) if (l.Person != null) here.Add(l.Person.id);
        foreach (var r in rooms) foreach (var s in r.File.seats) here.Add(s.id);
        int gone = persons.persons.RemoveAll(p => !here.Contains(p.id) && !banned.Contains(p.id) && (now - p.seen).TotalDays > (p.played ? limits.ForgetPlayed : limits.ForgetAfter));
        foreach (var p in persons.persons) gone += p.fled.RemoveAll(f => now - f.at > TimeSpan.FromDays(1));
        if (gone > 0) personsDirty = true;
    }

    /// <summary>Takes a connection out of everything; it stays open but is nobody.</summary>
    Person Leave(Line line)
    {
        CloseMatch(line);
        LeaveLobby(line);
        return null;
    }

    Person PersonOf(int id) => persons.persons.Find(p => p.id == id);
    /// <summary>The same account may be on several devices.</summary>
    bool Same(Person a, Person b) => a == b || a.account != null && a.account == b.account;
    bool Banned(Person person) => banned.Count > 0 && persons.persons.Exists(p => banned.Contains(p.id) && Same(p, person));

    /// <summary>Real seconds until somebody who has run away may join strangers again.</summary>
    double Held(Person person)
    {
        var now = DateTime.UtcNow;
        var fled = new List<DateTime>();
        foreach (var p in persons.persons) if (Same(p, person)) foreach (var f in p.fled) if (now - f.at < TimeSpan.FromDays(1)) fled.Add(f.at);
        if (fled.Count < 2) return 0;
        return Math.Max(0, (fled.Max() - now).TotalSeconds + limits.FledWait * (fled.Count == 2 ? 1 : fled.Count == 3 ? 3 : 12));
    }

    /// <summary>Whether somebody may sit down among strangers. Tells them if not.</summary>
    bool Welcome(Line line, Room room)
    {
        var person = line.Person;
        double held = Held(person);
        if (limits.NeedAccount && person.account == null) Fail(line, Trouble.Account);
        else if (held > 0) Fail(line, Trouble.Waiting, held);
        else if (room.File.seats.Exists(s => PersonOf(s.id) is { } other && Same(other, person))) Fail(line, Trouble.Twice);
        else return true;
        return false;
    }

    // ---- Connections ----

    public async Task Serve(Line line, CancellationToken stopping)
    {
        lock (gate)
        {
            if (lines.Count >= limits.Lines || lines.FindAll(l => l.Address == line.Address).Count >= limits.LinesPerAddress) return;
            lines.Add(line);
        }
        try
        {
            await line.Run(text =>
            {
                lock (gate)
                {
                    try
                    {
                        Hear(line, text);
                    }
                    catch (JsonException)
                    {
                        line.Cut();
                    }
                    catch (Exception e)
                    {
                        log.LogError(e, "İstek işlenemedi");
                        line.Cut();
                    }
                }
            }, stopping);
        }
        finally
        {
            lock (gate)
            {
                lines.Remove(line);
                if (line.Person != null) line.Person.seen = DateTime.UtcNow;
                CloseMatch(line);
                LeaveLobby(line);
            }
        }
    }

    void Hear(Line line, string text)
    {
        int space = text.IndexOf(' ');
        string word = space < 0 ? text : text[..space], json = space < 0 ? "{}" : text[(space + 1)..];
        T Read<T>() => JsonSerializer.Deserialize<T>(json, Json.Options) ?? throw new JsonException();
        if (word == Wire.Hello)
        {
            Greet(line, Read<HelloData>());
            return;
        }
        if (word == Wire.Summary)
        {
            Hear(line, Read<MatchReport>());
            return;
        }
        if (line.Person == null) return;
        switch (word)
        {
            case Wire.List: line.Send(Wire.Rooms, new CardsData { cards = [.. rooms.FindAll(r => r.Of(line.Person.id) != null && !Unwritten(r)).ConvertAll(r => CardOf(r, r.Of(line.Person.id)))] }); break;
            case Wire.Create: Create(line, Read<CreateData>()); break;
            case Wire.Join: Join(line, Read<JoinData>().code); break;
            case Wire.Enter: Enter(line, Read<RoomData>()); break;
            case Wire.Pick: Pick(line, Read<RoomData>().country); break;
            case Wire.Start: Start(line); break;
            case Wire.Lobbies: line.Send(Wire.LobbyList, ListLobbies()); break;
            case Wire.Wait: Wait(line, Read<WaitData>().scenario); break;
            case Wire.Ready: Ready(line, Read<WaitData>().ready); break;
            case Wire.Leave: Quit(line); break;
            case Wire.Open: Open(line, Read<RoomData>()); break;
            case Wire.Close:
                CloseMatch(line);
                if (line.Lobby?.File.open == true) Quit(line); else LeaveLobby(line);
                break;
            case Wire.Order: Order(line, Read<OrderData>()); break;
            case Wire.Say: Say(line, Read<SayData>()); break;
            case Wire.Block: Block(line, Read<BlockData>()); break;
            case Wire.Report: Report(line, Read<ReportData>()); break;
            case Wire.Erase: if (!line.Erasing) _ = Erase(line, line.Person, Read<EraseData>().apple); break;
        }
    }

    static void Fail(Line line, Trouble trouble, double seconds = 0) => line.Send(Wire.Error, new ErrorData { trouble = (int)trouble, seconds = seconds });

    void Greet(Line line, HelloData hello)
    {
        if (hello.version != Wire.Version)
        {
            Fail(line, Trouble.Version);
            return;
        }
        if (hello.token == null || hello.token.Length is < 32 or > 128) return;
        string key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(hello.token)));
        var person = persons.persons.Find(p => p.key == key);
        // One connection is one person.
        if (line.Person != null && line.Person != person) return;
        if (person == null)
        {
            int came = newcomers.GetValueOrDefault(line.Address);
            if (persons.persons.Count >= limits.Persons || came >= limits.NewPerAddress)
            {
                Fail(line, Trouble.Crowded);
                return;
            }
            newcomers[line.Address] = came + 1;
            persons.persons.Add(person = new Person { id = persons.next++, key = key });
        }
        if (Banned(person))
        {
            Fail(line, Trouble.Banned);
            return;
        }
        string name = Clean(hello.name, Wire.NameLength);
        bool allowed = Manners.Allows(name);
        if (name.Length > 0 && allowed) person.name = name;
        else if (person.name == null || !Manners.Allows(person.name)) person.name = "Oyuncu " + person.id;
        person.medals = Medals.CleanBadge(hello.medals);
        person.seen = DateTime.UtcNow;
        personsDirty = true;
        line.Person = person;
        SayWelcome(line);
        if (!allowed) Fail(line, Trouble.BadName);
        if (!string.IsNullOrEmpty(hello.pass) && person.account == null && !line.Checking && line.Checks++ < 5) _ = Check(line, person, hello.pass);
    }

    static void SayWelcome(Line line) => line.Send(Wire.Welcome, new WelcomeData { id = line.Person.id, name = line.Person.name, account = line.Person.account != null });

    /// <summary>Asks whose account it is, without anybody else having to wait for the answer.</summary>
    async Task Check(Line line, Person person, string pass)
    {
        line.Checking = true;
        string account = await passport.OwnerOf(pass).ConfigureAwait(false);
        lock (gate)
        {
            line.Checking = false;
            int wanted = line.Wanted;
            line.Wanted = -1;
            if (account != null)
            {
                person.account = account;
                personsDirty = true;
            }
            if (line.Person != person || !lines.Contains(line)) return;
            if (Banned(person))
            {
                Fail(line, Trouble.Banned);
                line.Person = Leave(line);
                return;
            }
            if (account != null) line.Send(Wire.Known, new WelcomeData { id = person.id, name = person.name, account = true });
            if (wanted >= 0) Wait(line, wanted);
        }
    }

    /// <summary>Forgets a player, and with an account also what the same account has done on other devices.</summary>
    async Task Erase(Line line, Person person, string code)
    {
        line.Erasing = true;
        bool revoked = await apple.Revoke(code).ConfigureAwait(false);
        lock (gate)
        {
            var gone = persons.persons.FindAll(p => Same(p, person));
            foreach (var l in lines.ToArray())
            {
                if (l.Person == null || !gone.Contains(l.Person)) continue;
                l.Person = Leave(l);
                if (l != line) l.Cut();
            }
            foreach (var room in rooms.ToArray())
            {
                foreach (var p in gone)
                {
                    room.Forget(p.id);
                    if (room.File.state == RoomState.Waiting) room.File.seats.RemoveAll(s => s.id == p.id);
                }
                if (room.File.state != RoomState.Waiting) continue;
                if (room.File.open) Count(room);
                else if (room.File.seats.Count == 0)
                {
                    rooms.Remove(room);
                    store.Delete(room);
                    continue;
                }
                ShowLobby(room);
            }
            persons.persons.RemoveAll(gone.Contains);
            foreach (var p in persons.persons) p.blocked.RemoveAll(id => gone.Exists(g => g.id == id));
            foreach (var p in gone)
            {
                talks.Remove(p.id);
                complaints.Remove(p.id);
            }
            store.Save(persons);
            line.Erasing = false;
            line.Send(Wire.Erased, new ErasedData { apple = revoked });
            log.LogInformation("{count} oyuncu kaydı istek üzerine silindi", gone.Count);
        }
    }

    /// <summary>One line of plain characters.</summary>
    static string Clean(string text, int most)
    {
        if (text == null) return "";
        var clean = new StringBuilder();
        foreach (var rune in text.EnumerateRunes())
        {
            if (clean.Length + rune.Utf16SequenceLength > most) break;
            var kind = Rune.GetUnicodeCategory(rune);
            if (kind is System.Globalization.UnicodeCategory.Control or System.Globalization.UnicodeCategory.Format or System.Globalization.UnicodeCategory.LineSeparator or System.Globalization.UnicodeCategory.ParagraphSeparator) continue;
            clean.Append(rune.ToString());
        }
        return clean.ToString().Trim();
    }

    // ---- Rooms ----

    string NameOf(int person) => PersonOf(person)?.name ?? "Eski oyuncu";
    string NameOf(int person, Person reader) => reader.blocked.Contains(person) ? "Oyuncu " + person : NameOf(person);
    Room Find(int id) => rooms.Find(r => r.File.id == id);
    bool Present(Room room, int person) => lines.Exists(l => l.Person?.id == person && (l.Match == room || l.Lobby == room));

    SeatData[] SeatsOf(Room room, Person reader) => [.. room.File.seats.ConvertAll(s => new SeatData
    {
        id = s.id, country = s.country, name = NameOf(s.id, reader), medals = PersonOf(s.id)?.medals ?? 0, blocked = reader.blocked.Contains(s.id), standIn = s.standIn, online = Present(room, s.id), host = !room.File.open && s == room.File.seats[0], ready = s.ready
    })];

    CardData CardOf(Room room, Seat seat)
    {
        var card = new CardData
        {
            room = room.File.id, state = (int)room.File.state, country = seat.country, winner = room.File.winner, code = room.File.code, quick = room.File.quick, scenario = room.File.scenario, map = room.Map,
            unread = room.Unread(seat, PersonOf(seat.id)), others = [.. room.File.seats.FindAll(s => s != seat).ConvertAll(s => NameOf(s.id, PersonOf(seat.id)))]
        };
        if (room.Match == null) return card;
        var w = room.Match.World;
        card.time = w.Time;
        card.provinces = w.Plan?.Goal > 0 ? w.CountTeam(seat.country) : w.PointsOf(seat.country);
        card.owners = new int[w.ProvinceCount];
        for (int p = 0; p < card.owners.Length; p++) card.owners[p] = w.OwnerOf(p);
        if (room.Raid(seat.country) is { } raid) (card.raid, card.raidAt, card.raidBy, card.raidSize) = (raid.seconds, raid.province, raid.country, raid.what);
        return card;
    }

    void ShowLobby(Room room)
    {
        foreach (var l in lines)
            if (l.Lobby == room)
                l.Send(Wire.Lobby, new LobbyData { room = room.File.id, you = l.Person.id, code = room.File.code, quick = room.File.quick, open = room.File.open, scenario = room.File.scenario, map = room.Map, starts = room.StartsIn, level = room.File.level, seats = SeatsOf(room, l.Person), lines = room.LinesFor(l.Person) });
    }

    void Create(Line line, CreateData wish)
    {
        if (rooms.Count >= limits.Rooms || rooms.FindAll(r => r.File.state != RoomState.Over && r.Of(line.Person.id) != null).Count >= limits.RoomsPerPerson)
        {
            Fail(line, Trouble.TooMany);
            return;
        }
        int scenario = Enum.IsDefined((Scenario)wish.scenario) ? wish.scenario : 0;
        int map = MatchMaps.Offers(wish.map, (Scenario)scenario) ? wish.map : MatchMaps.Newest;
        var room = Make(wish.quick || scenario != 0, wish.level, scenario, map, false);
        room.File.seats.Add(new Seat { id = line.Person.id });
        Sit(line, room);
    }

    Room Make(bool quick, int level, int scenario, int map, bool open)
    {
        string code;
        do code = RandomNumberGenerator.GetString(Wire.CodeSigns, Wire.CodeLength); while (rooms.Exists(r => r.File.code == code));
        int id = 1;
        foreach (var r in rooms) id = Math.Max(id, r.File.id + 1);
        var room = new Room(new RoomFile { id = id, code = code, quick = quick, level = Math.Clamp(level, 0, 2), scenario = scenario, map = map, open = open, made = DateTime.UtcNow }, limits);
        Keep(room);
        return room;
    }

    void Join(Line line, string code)
    {
        code = (code ?? "").Trim().ToUpperInvariant();
        var room = rooms.Find(r => r.File.code == code);
        if (room == null)
        {
            Fail(line, Trouble.NoRoom);
            if (++line.Misses >= 20) line.Cut();
            return;
        }
        if (room.Of(line.Person.id) == null)
        {
            if (room.File.state != RoomState.Waiting) { Fail(line, Trouble.Started); return; }
            if (room.File.seats.Count >= Places(room)) { Fail(line, Trouble.Full); return; }
            if (room.File.open && !Welcome(line, room)) return;
            room.File.seats.Add(new Seat { id = line.Person.id, country = room.File.open ? Offer(room) : -1 });
            room.Dirty = true;
        }
        if (room.File.state == RoomState.Waiting) Sit(line, room);
        else Open(line, new RoomData { room = room.File.id });
    }

    void Enter(Line line, RoomData wish)
    {
        var room = Find(wish.room);
        if (room?.Of(line.Person.id) == null) Fail(line, Trouble.NoRoom);
        else if (room.File.state == RoomState.Waiting) Sit(line, room);
        else Open(line, wish);
    }

    void Sit(Line line, Room room)
    {
        CloseMatch(line);
        if (line.Lobby != room) LeaveLobby(line);
        line.Lobby = room;
        room.Of(line.Person.id).left = null;
        if (room.File.open) Count(room);
        ShowLobby(room);
    }

    void LeaveLobby(Line line)
    {
        var room = line.Lobby;
        line.Lobby = null;
        if (room != null) ShowLobby(room);
    }

    void Pick(Line line, int country)
    {
        var room = line.Lobby;
        if (room == null || room.File.state != RoomState.Waiting || country < 0 && room.File.open) return;
        var seats = room.SeatsOn(maps[room.Map]);
        if (country < -1 || country >= seats.Length || country >= 0 && !seats[country]) return;
        if (country >= 0 && room.File.seats.Exists(s => s.country == country && s.id != line.Person.id))
        {
            Fail(line, Trouble.Taken);
            return;
        }
        room.Of(line.Person.id).country = country;
        room.Dirty = true;
        ShowLobby(room);
    }

    void Quit(Line line)
    {
        var room = line.Lobby;
        if (room == null || room.File.state != RoomState.Waiting) return;
        room.File.seats.RemoveAll(s => s.id == line.Person.id);
        room.Dirty = true;
        foreach (var l in lines) if (l != line && l.Lobby == room && l.Person.id == line.Person.id) l.Lobby = null;
        if (room.File.open) Count(room);
        LeaveLobby(line);
        if (room.File.seats.Count > 0 || room.File.open) return;
        rooms.Remove(room);
        store.Delete(room);
    }

    void Start(Line line)
    {
        var room = line.Lobby;
        if (room == null || room.File.state != RoomState.Waiting || room.File.open || room.File.seats[0].id != line.Person.id) return;
        if (room.File.seats.Count < 2 || room.File.seats.Exists(s => s.country < 0))
        {
            Fail(line, Trouble.NotReady);
            return;
        }
        Begin(room);
    }

    void Begin(Room room)
    {
        room.Begin(maps[room.Map], RandomNumberGenerator.GetInt32(1, int.MaxValue / 2));
        store.SaveMatch(room);
        store.SaveRoom(room);
        foreach (var s in room.File.seats) if (PersonOf(s.id) is { } person) person.played = personsDirty = true;
        foreach (var l in lines.FindAll(l => l.Lobby == room)) Open(l, new RoomData { room = room.File.id });
    }

    // ---- Open rooms ----

    static bool Unwritten(Room room) => room.File.open && room.File.state == RoomState.Waiting;
    int Places(Room room) => Array.FindAll(room.SeatsOn(maps[room.Map]), s => s).Length;

    /// <summary>There is always one room to walk into for every scenario.</summary>
    void OpenLobbies()
    {
        foreach (var scenario in Enum.GetValues<Scenario>())
            if (scenario != Scenario.Free && !rooms.Exists(r => Unwritten(r) && r.Scenario == scenario) && rooms.Count < limits.Rooms) Make(true, (int)Difficulty.Normal, (int)scenario, MatchMaps.Newest, true);
    }

    LobbiesData ListLobbies()
    {
        var people = new HashSet<int>();
        foreach (var l in lines) if (l.Lobby?.File.open == true || l.Match?.File.open == true) people.Add(l.Person.id);
        return new LobbiesData
        {
            players = people.Count,
            lobbies = [.. rooms.FindAll(Unwritten).ConvertAll(r => new OpenLobbyData { scenario = r.File.scenario, seats = r.File.seats.Count, most = Places(r), starts = r.StartsIn })]
        };
    }

    void Wait(Line line, int scenario)
    {
        if (line.Checking && line.Person.account == null)
        {
            line.Wanted = scenario;
            return;
        }
        OpenLobbies();
        var room = rooms.Find(r => Unwritten(r) && r.File.scenario == scenario);
        if (room == null) { Fail(line, Trouble.TooMany); return; }
        if (room.Of(line.Person.id) == null)
        {
            if (room.File.seats.Count >= Places(room)) { Fail(line, Trouble.Full); return; }
            if (!Welcome(line, room)) return;
            room.File.seats.Add(new Seat { id = line.Person.id, country = Offer(room) });
        }
        Sit(line, room);
    }

    /// <summary>A free country for a newcomer, in the team with fewer people.</summary>
    int Offer(Room room)
    {
        var plan = maps[room.Map].PlanOf(room.Scenario);
        bool Taken(int c) => room.File.seats.Exists(s => s.country == c);
        int People(int c) => plan.Team[c] < 0 ? 0 : room.File.seats.FindAll(s => s.country >= 0 && plan.Team[s.country] == plan.Team[c]).Count;
        var free = new List<int>();
        for (int c = 0; c < plan.Seats.Length; c++) if (plan.Seats[c] && !Taken(c)) free.Add(c);
        int least = free.Min(People);
        free.RemoveAll(c => People(c) > least);
        return free[RandomNumberGenerator.GetInt32(free.Count)];
    }

    void Ready(Line line, bool ready)
    {
        var room = line.Lobby;
        if (room == null || !Unwritten(room)) return;
        room.Of(line.Person.id).ready = ready;
        Count(room);
        ShowLobby(room);
    }

    /// <summary>Sets the clock of an open room after somebody came, went or got ready.</summary>
    void Count(Room room)
    {
        var seats = room.File.seats;
        if (seats.Count < 2)
        {
            room.Starts = null;
            return;
        }
        room.Starts ??= DateTime.UtcNow.AddSeconds(limits.Countdown);
        if (seats.TrueForAll(s => s.ready) && room.StartsIn > Wire.ShortCountdown) room.Starts = DateTime.UtcNow.AddSeconds(Wire.ShortCountdown);
    }

    /// <summary>Once a second: places of people who vanished become free again, and the match begins when it is time.</summary>
    void Watch(Room room)
    {
        var now = DateTime.UtcNow;
        foreach (var s in room.File.seats) s.left = Present(room, s.id) ? null : s.left ?? now;
        if (room.File.seats.RemoveAll(s => s.left != null && (now - s.left.Value).TotalSeconds > limits.KeepSeat) > 0)
        {
            Count(room);
            ShowLobby(room);
        }
        // Nobody can read what was said before the room was empty.
        if (room.File.seats.Count == 0) room.File.spoken.Clear();
        if (room.Starts != null && room.StartsIn <= 0) Begin(room);
    }

    // ---- Matches ----

    void Open(Line line, RoomData wish)
    {
        var room = Find(wish.room);
        var seat = room?.Of(line.Person.id);
        if (seat == null || room.Match == null)
        {
            Fail(line, Trouble.NoRoom);
            return;
        }
        if (line.Match != room) CloseMatch(line);
        LeaveLobby(line);
        // Whoever is already listening must have heard everything, or the newcomer would hear it twice.
        Tell(room);
        int unread = room.Unread(seat, line.Person);
        // Whoever comes back has not run away.
        if (line.Person.fled.RemoveAll(f => f.room == room.File.id) > 0) personsDirty = true;
        var away = room.Return(seat);
        line.Match = room;
        line.Lens = room.Look(seat.country, out string view);
        line.Send(Wire.Opened, new OpenedData
        {
            room = room.File.id, country = seat.country, quick = room.File.quick, open = room.File.open, scenario = room.File.scenario, map = room.Map, level = (int)room.Match.Difficulty, seats = SeatsOf(room, line.Person), lines = room.LinesFor(line.Person), unread = unread,
            view = view, goesOn = wish.goesOn, wasAway = away != null, away = away
        });
    }

    void CloseMatch(Line line)
    {
        var room = line.Match;
        line.Match = null;
        line.Lens = null;
        if (room == null || line.Person == null || Present(room, line.Person.id)) return;
        if (room.Of(line.Person.id) is { } seat) room.Go(seat);
    }

    void Order(Line line, OrderData order)
    {
        var room = line.Match;
        if (room == null || !room.Running || room.File.id != order.room || order.command == null || order.command.FromServer) return;
        order.command.country = room.Of(line.Person.id).country;
        room.Order(order.command);
    }

    /// <summary>Counts a line somebody wants to say. Returns the real seconds they have to be silent, or 0.</summary>
    double Hush(int person)
    {
        var now = DateTime.UtcNow;
        if (!talks.TryGetValue(person, out var t)) talks[person] = t = new Talk { left = limits.Talk, last = now };
        if (now < t.until) return (t.until - now).TotalSeconds;
        t.left = Math.Min(limits.Talk, t.left + (now - t.last).TotalSeconds / limits.TalkEvery);
        t.last = now;
        if (t.left >= 1)
        {
            t.left--;
            return 0;
        }
        double silent = Math.Min(limits.LongestSilence, limits.Silence * Math.Pow(3, t.times++));
        t.until = now.AddSeconds(silent);
        return silent;
    }

    void Say(Line line, SayData say)
    {
        var room = line.Match ?? line.Lobby;
        if (room == null || room.File.id != say.room) return;
        // Among strangers only pictures.
        say.text = room.File.open ? "" : Clean(say.text, Wire.TextLength);
        if (!Enum.IsDefined((Sign)say.sign)) say.sign = 0;
        if (say.province < 0 || say.province >= maps[room.Map].provinces.Length) say.province = -1;
        if (say.text.Length == 0 && say.sign == 0 && say.province < 0) return;
        double silent = Hush(line.Person.id);
        if (silent > 0)
        {
            Fail(line, Trouble.Quiet, silent);
            return;
        }
        var spoken = room.Speak(room.Of(line.Person.id), line.Person.name, say);
        if (spoken == null) return;
        foreach (var l in lines)
        {
            if (l.Match != room && l.Lobby != room || !Room.MayRead(spoken, l.Person)) continue;
            l.Send(Wire.Chat, spoken.line);
            // Whoever is here has seen it.
            room.Of(l.Person.id).read = spoken.line.number;
        }
    }

    /// <summary>From now on the two are strangers to each other: no lines, no name. They may still meet, or blocking would keep others out.</summary>
    void Block(Line line, BlockData wish)
    {
        var room = line.Match ?? line.Lobby;
        var person = line.Person;
        if (room?.Of(wish.id) == null || wish.id == person.id) return;
        if (!wish.on) person.blocked.Remove(wish.id);
        else if (!person.blocked.Contains(wish.id)) person.blocked.Add(wish.id);
        if (person.blocked.Count > 200) person.blocked.RemoveAt(0);
        personsDirty = true;
        if (line.Match == null) ShowLobby(room);
        else line.Send(Wire.Seats, new SeatsData { room = room.File.id, seats = SeatsOf(room, person), fresh = true, lines = room.LinesFor(person) });
    }

    /// <summary>Writes down who complains about whom, with what that person last said to the one who complains.</summary>
    void Report(Line line, ReportData wish)
    {
        var room = line.Match ?? line.Lobby;
        if (room?.Of(wish.id) == null || wish.id == line.Person.id || !Enum.IsDefined((Reason)wish.reason)) return;
        if (!complaints.TryGetValue(line.Person.id, out var mine)) complaints[line.Person.id] = mine = [];
        if (mine.Count >= 10 || !mine.Add((wish.id, wish.reason))) return;
        var said = room.File.spoken.FindAll(s => s.from == wish.id && (s.to == null || Array.IndexOf(s.to, line.Person.id) >= 0) && s.line.text?.Length > 0).ConvertAll(s => s.line.text);
        store.Report(new Complaint { zaman = DateTime.UtcNow, kim = wish.id, isim = NameOf(wish.id), neden = ((Reason)wish.reason).ToString(), oda = room.File.id, bildiren = line.Person.id, sozleri = [.. said.TakeLast(5)] });
        log.LogInformation("{by} numara {who} numarayı şikayet etti: {reason}", line.Person.id, wish.id, (Reason)wish.reason);
    }

    sealed class Complaint { public DateTime zaman; public int kim, oda, bildiren; public string isim, neden; public string[] sozleri; }

    public string Health()
    {
        lock (gate) return $"{rooms.Count} oda, {rooms.FindAll(r => r.Running).Count} savaş, {lines.Count} bağlantı";
    }
}
