using System.Text.Json;
using Game.Rules;

namespace Game.Server;

sealed class Person
{
    public int id;
    public string name;
    /// <summary>What the game says it has earned, see Medals.Badge.</summary>
    public int medals;
    /// <summary>Hash of the secret the game made up; the secret itself is not kept.</summary>
    public string key;
    /// <summary>Hash of the account behind it, or null for a guest.</summary>
    public string account;
    /// <summary>When the person was last here, and whether they ever played.</summary>
    public DateTime seen;
    public bool played;
    /// <summary>Persons this one does not want to hear of.</summary>
    public List<int> blocked = [];
    /// <summary>Open matches left to a computer.</summary>
    public List<Flight> fled = [];

    public sealed class Flight { public int room; public DateTime at; }
}

sealed class PersonsFile { public int next = 1; public List<Person> persons = []; }

/// <summary>Everything the server remembers, as files in one folder.</summary>
sealed class Store(string folder)
{
    const long MostReports = 5 << 20, MostMatches = 100 << 20;
    /// <summary>What people complain about, a line each, and the numbers of those who may not come in any more, see <see cref="Court"/>.</summary>
    public static string ReportsPath(string folder) => Path.Combine(folder, "sikayetler.txt");
    static string BannedPath(string folder) => Path.Combine(folder, "yasakli.txt");

    public void Report(object report)
    {
        if (File.Exists(ReportsPath(folder)) && new FileInfo(ReportsPath(folder)).Length > MostReports) return;
        File.AppendAllText(ReportsPath(folder), Json.Text(report) + "\n");
    }

    /// <summary>Drops complaints from before then.</summary>
    public void TidyReports(DateTime before)
    {
        if (!File.Exists(ReportsPath(folder))) return;
        var all = File.ReadAllLines(ReportsPath(folder));
        // A line nobody can read has no date either.
        bool Fresh(string line)
        {
            try
            {
                using var one = JsonDocument.Parse(line);
                return one.RootElement.GetProperty("zaman").GetDateTime() >= before;
            }
            catch (Exception) { return false; }
        }
        var kept = Array.FindAll(all, Fresh);
        if (kept.Length < all.Length) Replace(ReportsPath(folder), System.Text.Encoding.UTF8.GetBytes(string.Concat(kept.Select(l => l + "\n"))));
    }

    /// <summary>A line for every match that has been played, read by <see cref="Findings"/>.</summary>
    public static string MatchesPath(string folder) => Path.Combine(folder, "maclar.txt");

    public void Remember(MatchReport match)
    {
        string path = MatchesPath(folder);
        if (File.Exists(path) && new FileInfo(path).Length > MostMatches) return;
        File.AppendAllText(path, Json.Text(match) + "\n");
        if (match.source == (int)ReportSource.Device) File.Delete(GoingPath(match));
    }

    /// <summary>Matches still being played, a file each.</summary>
    public static string GoingFolder(string folder) => Path.Combine(folder, "suren");
    string GoingPath(MatchReport match) => Path.Combine(GoingFolder(folder), match.id + ".json");

    /// <summary>Keeps only the latest word of every match; the oldest make room when there are too many.</summary>
    public void RememberGoing(MatchReport match, int most)
    {
        Directory.CreateDirectory(GoingFolder(folder));
        string path = GoingPath(match);
        if (!File.Exists(path))
        {
            var all = new DirectoryInfo(GoingFolder(folder)).GetFiles("*.json");
            if (all.Length >= most) all.MinBy(f => f.LastWriteTimeUtc).Delete();
        }
        Replace(path, JsonSerializer.SerializeToUtf8Bytes(match, Json.Options));
    }

    public HashSet<int> LoadBanned() => Banned(folder);

    public static string[] BannedLines(string folder) => File.Exists(BannedPath(folder)) ? File.ReadAllLines(BannedPath(folder)) : [];
    /// <summary>The number a line begins with, or -1; what follows is for people.</summary>
    public static int NumberIn(string line) => int.TryParse(line.Split(' ')[0], out int id) ? id : -1;
    public static HashSet<int> Banned(string folder) => [.. BannedLines(folder).Select(NumberIn).Where(id => id >= 0)];
    public static void WriteBanned(string folder, string[] lines) => Replace(BannedPath(folder), System.Text.Encoding.UTF8.GetBytes(string.Concat(lines.Select(l => l + "\n"))));

    string PersonsPath => Path.Combine(folder, "kisiler.json");
    string RoomPath(int id, string ending) => Path.Combine(folder, "odalar", $"{id}.{ending}");

    readonly Dictionary<int, StreamWriter> journals = [];

    public PersonsFile LoadPersons()
    {
        Directory.CreateDirectory(Path.Combine(folder, "odalar"));
        return File.Exists(PersonsPath) ? JsonSerializer.Deserialize<PersonsFile>(File.ReadAllBytes(PersonsPath), Json.Options) : new PersonsFile();
    }

    public void Save(PersonsFile persons) => Replace(PersonsPath, JsonSerializer.SerializeToUtf8Bytes(persons, Json.Options));

    // Written next to the old one first, so that a crash never leaves half a file.
    static void Replace(string path, byte[] data)
    {
        File.WriteAllBytes(path + ".yeni", data);
        File.Move(path + ".yeni", path, true);
    }

    public IEnumerable<Room> LoadRooms(MatchMaps maps, Limits limits, ILogger log)
    {
        foreach (string path in Directory.GetFiles(Path.Combine(folder, "odalar"), "*.json"))
        {
            Room room = null;
            try
            {
                var file = JsonSerializer.Deserialize<RoomFile>(File.ReadAllBytes(path), Json.Options);
                room = new Room(file, limits) { Dirty = false };
                // Nobody is connected to a server that has just started.
                foreach (var s in file.seats) s.left ??= DateTime.UtcNow;
                if (file.state != RoomState.Waiting && !LoadMatch(room, maps))
                {
                    log.LogError("Oda {id}: maç dosyası okunamadı, oda atlandı", file.id);
                    room = null;
                }
            }
            catch (Exception e)
            {
                log.LogError(e, "Oda dosyası okunamadı: {path}", path);
                room = null;
            }
            if (room != null) yield return room;
        }
    }

    bool LoadMatch(Room room, MatchMaps maps)
    {
        int id = room.File.id;
        var save = File.ReadAllBytes(RoomPath(id, "mac"));
        int map = Snapshot.Check(save, out _, out _) ? maps.Of(save, room.Scenario) : 0;
        if (map == 0) return false;
        var match = Match.Load(maps[map], save, room.File.quick, room.Scenario);
        // What was ordered after the last save.
        if (File.Exists(RoomPath(id, "emir")))
            foreach (string line in File.ReadAllLines(RoomPath(id, "emir")))
            {
                DueData due;
                try
                {
                    due = JsonSerializer.Deserialize<DueData>(line, Json.Options);
                }
                catch (JsonException)
                {
                    break; // The last line may have been cut off.
                }
                if (due.tick < match.Tick) continue;
                while (match.Tick < due.tick && match.World.Winner < 0) match.Run();
                match.Do(due.command);
            }
        room.Take(match, map);
        room.MatchDirty = true;
        return true;
    }

    public void Note(Room room, DueData due)
    {
        int id = room.File.id;
        if (!journals.TryGetValue(id, out var writer)) journals[id] = writer = new StreamWriter(RoomPath(id, "emir"), true) { AutoFlush = true };
        writer.WriteLine(Json.Text(due));
    }

    public void SaveMatch(Room room)
    {
        int id = room.File.id;
        Replace(RoomPath(id, "mac"), room.Match.Save());
        // The orders before this moment are in the match now.
        CloseJournal(id);
        File.Delete(RoomPath(id, "emir"));
        room.MatchDirty = false;
    }

    public void SaveRoom(Room room)
    {
        Replace(RoomPath(room.File.id, "json"), JsonSerializer.SerializeToUtf8Bytes(room.File, Json.Options));
        room.Dirty = false;
    }

    public void Delete(Room room)
    {
        CloseJournal(room.File.id);
        foreach (string ending in new[] { "json", "mac", "emir" }) File.Delete(RoomPath(room.File.id, ending));
    }

    void CloseJournal(int id)
    {
        if (journals.Remove(id, out var writer)) writer.Dispose();
    }
}
