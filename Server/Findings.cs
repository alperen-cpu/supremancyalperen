using System.Text;
using System.Text.Json;
using Game.Rules;

namespace Game.Server;

/// <summary>Reads the summaries of all matches and says who wins how often and what people do. It changes nothing by itself.</summary>
static class Findings
{
    /// <summary>With fewer matches than this a share means little.</summary>
    const int Enough = 30;

    static readonly string[] Units = ["piyade", "tank", "uçak", "topçu", "hava sav.", "gemi"], Buildings = ["sanayi", "kışla", "fabrika", "hava üssü", "kale", "tersane"],
        Generals = ["Çelik", "Kaya", "Şimşek", "Barut", "Poyraz", "Defne"], Levels = ["Kolay", "Normal", "Zor"], Sources = ["Tek kişilik", "Arkadaşlarla", "Lobi"], Scenarios = ["Serbest maç", "İki Blok", "Petrol Savaşı", "Son Direniş", "Büyük Savaş"],
        Techs = ["yelek", "mermi", "namlu", "seçkin birlik", "radar", "tank", "bomba", "yer hedefi", "çıkarma", "gövde", "gemi topu", "donanma", "sanayi", "inşaat", "tasarruf", "seri üretim"];

    public static string Tell(string path, Func<int, string[]> names)
    {
        int broken = 0;
        var last = new Dictionary<(int, int, int), MatchReport>();
        foreach (string line in Going(path).Concat(File.Exists(path) ? File.ReadLines(path) : []))
        {
            MatchReport m = null;
            try
            {
                m = JsonSerializer.Deserialize<MatchReport>(line, Json.Options);
            }
            catch (JsonException) { }
            if (m == null || !m.IsSound()) { broken++; continue; }
            // Sent twice: when the player fell and at the end.
            last[(m.source, m.id, Array.Find(m.countries, c => c.human)?.country ?? -1)] = m;
        }
        var all = last.Values.ToList();
        var text = new StringBuilder();
        if (all.Count == 0) return "Henüz maç verisi yok.\n";
        int running = all.RemoveAll(m => m.going);
        if (all.Count == 0) return $"Biten maç yok, süren {running}.\n";
        int edition = all.Max(m => m.balance);
        var now = all.FindAll(m => m.balance == edition);
        text.AppendLine($"MAÇ RAPORU · denge sürümü {edition} · {now.Count} maç" + (all.Count > now.Count ? $" (eski dengeden {all.Count - now.Count} maç sayılmadı)" : "") + (running > 0 ? $" · süren {running}" : "") + (broken > 0 ? $" · okunamayan {broken}" : ""));
        foreach (var group in now.GroupBy(m => (m.scenario, m.source, world: m.map == MatchMaps.World)).OrderBy(g => g.Key)) About(text, [.. group], names(group.Key.world ? MatchMaps.World : MatchMaps.Newest));
        return text.ToString();
    }

    /// <summary>Matches still being played, before all others so that the end of one counts.</summary>
    static IEnumerable<string> Going(string path)
    {
        string folder = Store.GoingFolder(Path.GetDirectoryName(Path.GetFullPath(path)));
        return Directory.Exists(folder) ? new DirectoryInfo(folder).GetFiles("*.json").OrderBy(f => f.LastWriteTimeUtc).Select(f => File.ReadAllText(f.FullName)) : [];
    }

    /// <summary>The story of the matches heard of last: who declared war on whom with how many troops, and how cities of people were stormed.</summary>
    public static string Latest(string path, int count, Func<int, string[]> names)
    {
        var all = new List<(DateTime at, string line)>();
        string folder = Store.GoingFolder(Path.GetDirectoryName(Path.GetFullPath(path)));
        if (Directory.Exists(folder)) foreach (var f in new DirectoryInfo(folder).GetFiles("*.json")) all.Add((f.LastWriteTimeUtc, File.ReadAllText(f.FullName)));
        // Only the last line has a known date.
        if (File.Exists(path)) foreach (string line in File.ReadLines(path).TakeLast(count)) all.Add((File.GetLastWriteTimeUtc(path), line));
        var text = new StringBuilder();
        foreach (var (at, line) in all.OrderBy(x => x.at).TakeLast(count))
        {
            MatchReport m = null;
            try
            {
                m = JsonSerializer.Deserialize<MatchReport>(line, Json.Options);
            }
            catch (JsonException) { }
            if (m == null || !m.IsSound()) continue;
            var who = names(m.map == MatchMaps.World ? MatchMaps.World : MatchMaps.Newest);
            static string When(int hour) => $"{hour / 24 + 1}. gün {hour % 24:00}. saat";
            bool Person(int c) => Array.Exists(m.countries, x => x.country == c && x.human);
            string Called(int c) => Name(who, c) + (Person(c) ? " (oyuncu)" : "");
            text.AppendLine().AppendLine($"== Maç {m.id} · sürüm {m.app} · {Name(Levels, m.level)} · {(m.going ? "sürüyor" : m.over ? "bitti, kazanan " + Called(m.winner) : "bırakıldı ya da elendi")} · {When(m.hours)} · son haber {at:yyyy-MM-dd HH:mm} UTC");
            foreach (var c in m.countries.OrderByDescending(c => c.human))
                text.AppendLine($"  {Called(c.country),-28} şehir {string.Join("/", c.cities)} · asker {string.Join("/", c.troops)} · üretim {string.Join(", ", c.made.Select((n, i) => (n, i)).Where(x => x.n > 0).Select(x => $"{x.n} {Name(Units, x.i)}"))} · bina {string.Join(", ", c.built.Select((n, i) => (n, i)).Where(x => x.n > 0).Select(x => $"{x.n} {Name(Buildings, x.i)}"))}");
            foreach (var n in m.wars ?? [])
                text.AppendLine($"  {(Person(n.on) || Person(n.by) ? ">>" : "  ")} {When(n.hour)}: {Called(n.by)} → {Called(n.on)} savaş açtı · asker {n.troops}/{n.foeTroops} · şehir {n.cities}/{n.foeCities} · savunanın sanayisi {n.foeIndustry}");
            foreach (var n in m.storms ?? [])
                text.AppendLine($"  >> {When(n.hour)}: {Called(n.by)}, {Called(n.on)} toprağına (bölge {n.province}) {n.troops} askerle saldırdı, karşısında {n.foeTroops} · {(n.winner < 0 ? "sürüyor" : "kazanan " + Called(n.winner))}");
        }
        return text.Length == 0 ? "Henüz maç verisi yok.\n" : text.ToString();
    }

    static string Share(int part, int whole) => whole == 0 ? "-" : $"%{100.0 * part / whole:0}";

    static string Name(string[] some, int i) => i >= 0 && i < some.Length ? some[i] : "?" + i;

    static void About(StringBuilder text, List<MatchReport> matches, string[] names)
    {
        var over = matches.FindAll(m => m.over);
        text.AppendLine().AppendLine($"== {Name(Scenarios, matches[0].scenario)} · {Name(Sources, matches[0].source)}{(matches[0].map == MatchMaps.World ? " · Dünya" : "")}: {matches.Count} maç, biten {over.Count}" + (over.Count < Enough ? "  (az veri, oranlara güvenme)" : ""));
        if (over.Count > 0) text.AppendLine($"Süre (ortanca): {Middle(over.ConvertAll(m => m.hours / 24.0)):0.0} oyun günü");

        text.AppendLine($"{"Ülke",-18}{"kazanma",9}{"insanla",14}{"botla",9}{"elenme",9}{"son şehir",11}");
        var seen = matches.SelectMany(m => m.countries.Select(c => (match: m, own: c))).ToList();
        foreach (var country in seen.GroupBy(x => x.own.country).OrderByDescending(g => g.Count(x => Won(x.match, x.own))))
        {
            var ended = country.Where(x => x.match.over).ToList();
            var people = ended.FindAll(x => x.own.human);
            var bots = ended.FindAll(x => !x.own.human);
            int Wins(List<(MatchReport match, CountryReport own)> some) => some.Count(x => Won(x.match, x.own));
            string byPeople = people.Count == 0 ? "-" : $"{Wins(people)}/{people.Count} {Share(Wins(people), people.Count)}";
            text.AppendLine($"{Name(names, country.Key),-18}{Share(Wins(ended), ended.Count),9}{byPeople,14}{Share(Wins(bots), bots.Count),9}{Share(country.Count(x => x.own.fell >= 0), country.Count()),9}{country.Average(x => x.own.cities.Length > 0 ? x.own.cities[^1] : 0),11:0.0}");
        }

        foreach (var level in matches.GroupBy(m => m.level).OrderBy(g => g.Key))
        {
            var seats = level.SelectMany(m => m.countries.Where(c => c.human).Select(c => (match: m, own: c))).ToList();
            if (seats.Count == 0) continue;
            int won = seats.Count(x => Won(x.match, x.own)), fell = seats.Count(x => !Won(x.match, x.own) && x.own.fell >= 0), left = seats.Count(x => Quit(x.match, x.own));
            text.Append($"Oyuncular, {Name(Levels, level.Key)}: {seats.Count} maç · kazandı {Share(won, seats.Count)} · elendi {Share(fell, seats.Count)} · yarıda bıraktı {Share(left, seats.Count)}");
            var quits = seats.FindAll(x => Quit(x.match, x.own) && !x.match.over).ConvertAll(x => x.match.hours / 24.0);
            if (quits.Count > 0) text.Append($" (ortanca {Middle(quits):0.0}. günde)");
            text.AppendLine();
        }

        var winners = over.SelectMany(m => m.countries.Where(c => Won(m, c))).ToList();
        var others = over.SelectMany(m => m.countries.Where(c => !Won(m, c))).ToList();
        if (winners.Count > 0)
        {
            text.AppendLine("Kazananlar / ötekiler, ülke başına ortalama:");
            text.AppendLine("  üretim: " + Compare(Units, winners, others, c => c.made));
            text.AppendLine("  bina:   " + Compare(Buildings, winners, others, c => c.built));
            text.AppendLine("  sık araştırma: " + Often(Techs, winners, c => c.research));
            text.AppendLine("  sık general:   " + Often(Generals, winners, c => c.generals));
        }
        var storms = matches.ConvertAll(m => m.countries.Max(c => c.storm));
        text.AppendLine($"En büyük saldırı (ortanca) {Middle(storms.ConvertAll(s => (double)s)):0} · 30+ {Share(storms.Count(s => s >= 30), storms.Count)} · 50+ {Share(storms.Count(s => s >= 50), storms.Count)} · 100+ {Share(storms.Count(s => s >= 100), storms.Count)}");
    }

    static bool Won(MatchReport m, CountryReport c) => c.victor;

    static bool Quit(MatchReport m, CountryReport c) => c.human && !c.victor && c.fell < 0 && (c.left || !m.over);

    static string Compare(string[] names, List<CountryReport> a, List<CountryReport> b, Func<CountryReport, int[]> what)
    {
        double Mean(List<CountryReport> some, int i)
        {
            var known = some.FindAll(c => what(c).Length > i);
            return known.Count == 0 ? 0 : known.Average(c => what(c)[i]);
        }
        return string.Join(", ", names.Select((n, i) => $"{n} {Mean(a, i):0.#}/{Mean(b, i):0.#}"));
    }

    static string Often(string[] names, List<CountryReport> some, Func<CountryReport, int[]> what) =>
        string.Join(", ", some.SelectMany(what).GroupBy(x => x).OrderByDescending(g => g.Count()).Take(5).Select(g => $"{Name(names, g.Key)} {Share(g.Count(), some.Count)}"));

    static double Middle(List<double> some)
    {
        some.Sort();
        return some[some.Count / 2];
    }
}
