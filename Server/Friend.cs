using System.IO.Compression;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Game.Rules;

namespace Game.Server;

/// <summary>
/// A made-up friend for trying things out: speaks to the server exactly like the game does and sees
/// only what the game would see. Plays simply: barracks, soldiers, weak neighbours.
/// </summary>
sealed class Friend(MatchMaps maps, string name, Uri server)
{
    readonly Random random = new();
    readonly string token = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
    ClientWebSocket socket;
    int me, room, map;
    World world;
    int country = -1;
    double nextThought;
    LobbyData lobby;

    public string Code { get; private set; }
    /// <summary>Views received, and their size on the way.</summary>
    public int Views { get; private set; }
    public long Bytes { get; private set; }
    public int Sent { get; private set; }
    public int RefusedOrders { get; private set; }
    public int Lines { get; private set; }
    public bool Over { get; private set; }
    /// <summary>The match as far as this player may see it.</summary>
    public World World => world;
    public int Country => country;
    public LobbyData Lobby => lobby;
    public LobbiesData Open { get; private set; }
    /// <summary>Everybody in the match, as last heard.</summary>
    public SeatData[] Seats { get; private set; } = [];
    public int Me => me;
    public LineData Last { get; private set; }
    public AwayData Away { get; private set; }
    public List<int> Troubles { get; } = [];
    public List<double> Seconds { get; } = [];
    public string Welcomed { get; private set; }
    public bool Known { get; private set; }
    public string Pass;
    public bool Quiet, Idle;

    readonly SemaphoreSlim sending = new(1);

    public async Task Send(string word, object data)
    {
        await sending.WaitAsync();
        try
        {
            await socket.SendAsync(Encoding.UTF8.GetBytes(word + " " + Json.Text(data)), WebSocketMessageType.Text, true, CancellationToken.None);
        }
        finally
        {
            sending.Release();
        }
    }

    void Note(string text) { if (!Quiet) Console.WriteLine($"{name}: {text}"); }

    public async Task Connect()
    {
        socket = new ClientWebSocket();
        await socket.ConnectAsync(server, CancellationToken.None);
        await Send(Wire.Hello, new HelloData { token = token, name = name, version = Wire.Version, pass = Pass });
    }

    public Task Host(bool quick, int level = 1, int map = MatchMaps.Newest) => Send(Wire.Create, new CreateData { quick = quick, level = level, map = map });
    public Task Host(Scenario scenario) => Send(Wire.Create, new CreateData { scenario = (int)scenario, level = 1 });
    public Task Wait(Scenario scenario) => Send(Wire.Wait, new WaitData { scenario = (int)scenario });
    public Task Ready() => Send(Wire.Ready, new WaitData { ready = true });
    public Task Join(string code) => Send(Wire.Join, new JoinData { code = code });
    public Task Begin() => Send(Wire.Start, new RoomData());
    public Task Reopen(bool goOn) => Send(Wire.Open, new RoomData { room = room, goesOn = goOn });
    public void Drop() => socket.Abort();

    public async Task Listen()
    {
        var buffer = new byte[4 << 20];
        using var beat = new Timer(_ => { if (socket.State == WebSocketState.Open) Send(Wire.Beat, new RoomData()).ContinueWith(t => t.Exception); }, null, Wire.BeatEvery * 1000, Wire.BeatEvery * 1000);
        try
        {
            while (true)
            {
                int length = 0;
                WebSocketReceiveResult part;
                do
                {
                    part = await socket.ReceiveAsync(new ArraySegment<byte>(buffer, length, buffer.Length - length), CancellationToken.None);
                    length += part.Count;
                } while (!part.EndOfMessage);
                if (part.MessageType == WebSocketMessageType.Close) return;
                await Hear(Encoding.UTF8.GetString(buffer, 0, length));
            }
        }
        catch (Exception e) when (e is WebSocketException or OperationCanceledException) { }
    }

    async Task Hear(string text)
    {
        int space = text.IndexOf(' ');
        string json = text[(space + 1)..];
        T Read<T>() => JsonSerializer.Deserialize<T>(json, Json.Options);
        switch (text[..space])
        {
            case Wire.Welcome: var welcome = Read<WelcomeData>(); (me, Welcomed, Known) = (welcome.id, welcome.name, welcome.account); break;
            case Wire.Known: Known = true; break;
            case Wire.Seats: Seats = Read<SeatsData>().seats; break;
            case Wire.Lobby: await Sit(Read<LobbyData>()); break;
            case Wire.Opened: Begin(Read<OpenedData>()); break;
            case Wire.LobbyList: Open = Read<LobbiesData>(); break;
            case Wire.Run: await Run(Read<RunData>()); break;
            case Wire.Refused: RefusedOrders++; break;
            case Wire.Error: var error = Read<ErrorData>(); Troubles.Add(error.trouble); Seconds.Add(error.seconds); break;
            case Wire.Chat: await Answer(Read<LineData>()); break;
        }
    }

    async Task Sit(LobbyData data)
    {
        bool first = lobby == null;
        lobby = data;
        room = data.room;
        Code = data.code;
        if (data.open)
        {
            // Among strangers only pictures go through.
            if (first && !Quiet)
            {
                await Task.Delay(1500);
                await Talk(Wire.Everybody, "", random.Next(2) == 0 ? Sign.Attack : Sign.Defend);
            }
            return;
        }
        if (Array.Find(data.seats, s => s.id == me).country >= 0) return;
        var free = new List<int>();
        var seats = maps[data.map].PlanOf((Scenario)data.scenario)?.Seats ?? maps[data.map].playable;
        for (int c = 0; c < seats.Length; c++) if (seats[c] && !Array.Exists(data.seats, s => s.country == c)) free.Add(c);
        await Task.Delay(first && !Quiet ? 1200 : 0);
        await Send(Wire.Pick, new RoomData { country = free[random.Next(free.Count)] });
        if (!Quiet && first) await Talk(Wire.Everybody, "Geldim, hazırım!");
    }

    Task Talk(int to, string text, Sign sign = Sign.None, int province = -1) => Send(Wire.Say, new SayData { room = room, to = to, text = text, sign = (int)sign, province = province });

    void Begin(OpenedData data)
    {
        (room, map) = (data.room, data.map);
        country = data.country;
        Away = data.wasAway ? data.away : null;
        Seats = data.seats;
        var view = Unpack(data.view);
        if (data.goesOn && world != null) world.Show(view);
        else world = maps[data.map].Mirror(view, (Scenario)data.scenario, (Difficulty)data.level);
        Note($"savaşta, {(data.quick ? "hızlı" : "uzun")}");
    }

    static byte[] Unpack(string packed)
    {
        using var zip = new GZipStream(new MemoryStream(Convert.FromBase64String(packed)), CompressionMode.Decompress);
        var stream = new MemoryStream();
        zip.CopyTo(stream);
        return stream.ToArray();
    }

    async Task Run(RunData run)
    {
        var view = Unpack(run.view);
        Views++;
        Bytes += run.view.Length;
        world.Follow(Game.Rules.World.MomentOf(view));
        world.Show(view);
        if (world.Winner >= 0 && !Over)
        {
            Over = true;
            Note("savaş bitti");
        }
        if (!Over && !Idle && world.Time >= nextThought)
        {
            nextThought = world.Time + Game.Rules.World.Hour;
            await Think();
        }
    }

    async Task Give(Command c)
    {
        if (world.Try(c) != CommandResult.Ok) return;
        Sent++;
        await Send(Wire.Order, new OrderData { room = room, command = c });
    }

    async Task Think()
    {
        var w = world;
        if (w.HasFallen(country)) return;
        foreach (var o in w.Offers) if (o.to == country) await Give(Command.Answer(country, o.from, true));
        var kinds = w.CandidatesFor(country);
        if (kinds.Count > 0 && w.Time >= Balance.GeneralDay(w.GeneralsOf(country).Count) * Game.Rules.World.Day) await Give(Command.Choose(country, kinds[0]));
        for (int p = 0; p < w.ProvinceCount; p++)
        {
            if (w.OwnerOf(p) != country) continue;
            if (w.LevelOf(p, Building.Barracks) == 0 && w.IsCapital(p)) await Give(Command.Build(country, p, Building.Barracks));
            else await Give(Command.Train(country, p, Unit.Infantry));
        }
        if (w.EasyTarget(country, c => !(w.Plan?.Active ?? maps[map].playable)[c] || w.AtWar(country, c), out var army, out int target, out _))
        {
            int on = w.OwnerOf(target);
            if (!w.AtWar(country, on)) await Give(Command.War(country, on));
            else await Give(Command.Move(country, army, target, null));
        }
    }

    async Task Answer(LineData line)
    {
        Lines++;
        Last = line;
        if (Quiet || line.country == country) return;
        Note($"{line.name}: {line.text} {(Sign)line.sign} {line.province}");
        if (line.name == name) return;
        await Task.Delay(1500);
        int back = line.to >= 0 ? line.country : line.to;
        if (line.sign == (int)Sign.Peace) await Talk(back, "", Sign.Peace);
        else if (line.sign != 0) await Talk(back, "Tamam, yoldayım");
        else if (line.province >= 0) await Talk(back, "Gördüm");
    }
}
