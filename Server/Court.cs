using System.Text;
using System.Text.Json;

namespace Game.Server;

/// <summary>For whoever runs the server: reads complaints, and keeps people out or lets them in again. Works beside the running server, which looks at the list every half minute.</summary>
static class Court
{
    sealed class Complaint { public DateTime zaman; public int kim, oda, bildiren; public string isim, neden; public string[] sozleri; }

    /// <summary>People write their names and lines themselves: nothing in them may steer the terminal.</summary>
    static string Plain(string text) => string.Concat((text ?? "").Select(c => char.IsControl(c) || char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format ? ' ' : c));

    /// <summary>Everybody somebody complained about, those with the most different complainants first.</summary>
    public static string Complaints(string folder)
    {
        string path = Store.ReportsPath(folder);
        var all = new List<Complaint>();
        int broken = 0;
        foreach (string line in File.Exists(path) ? File.ReadAllLines(path) : [])
        {
            try
            {
                all.Add(JsonSerializer.Deserialize<Complaint>(line, Json.Options) ?? throw new JsonException());
            }
            catch (JsonException) { broken++; }
        }
        var banned = Store.Banned(folder);
        var text = new StringBuilder();
        text.AppendLine(all.Count == 0 ? "Şikayet yok." : $"{all.Count} şikayet, {all.Select(c => c.kim).Distinct().Count()} oyuncu hakkında");
        foreach (var about in all.GroupBy(c => c.kim).OrderByDescending(g => g.Select(c => c.bildiren).Distinct().Count()).ThenByDescending(g => g.Max(c => c.zaman)))
        {
            var last = about.MaxBy(c => c.zaman);
            text.AppendLine().AppendLine($"{about.Key} numara · {Plain(last.isim)} · {about.Select(c => c.bildiren).Distinct().Count()} ayrı kişi şikayet etti{(banned.Contains(about.Key) ? " · YASAKLI" : "")}");
            foreach (var c in about.OrderByDescending(c => c.zaman).Take(10))
            {
                text.AppendLine($"   {c.zaman:yyyy-MM-dd HH:mm} UTC · {Plain(c.neden)} · bildiren {c.bildiren} · oda {c.oda}");
                foreach (string said in c.sozleri ?? []) text.AppendLine($"      \"{Plain(said)}\"");
            }
        }
        if (broken > 0) text.AppendLine($"{broken} satır okunamadı");
        if (banned.Count > 0) text.AppendLine().AppendLine("Yasaklılar: " + string.Join(", ", banned.Order()));
        return text.ToString();
    }

    public static string Ban(string folder, int id, string why)
    {
        var person = new Store(folder).LoadPersons().persons.Find(p => p.id == id);
        if (person == null) return $"{id} numaralı oyuncu yok, bir şey değişmedi.\n";
        if (Store.Banned(folder).Contains(id)) return $"{id} numara zaten yasaklı.\n";
        var lines = Store.BannedLines(folder);
        Store.WriteBanned(folder, [.. lines, $"{id} {DateTime.UtcNow:yyyy-MM-dd} {Plain(why)}".TrimEnd()]);
        return $"{id} numara ({Plain(person.name)}) yasaklandı. En geç yarım dakikada oyundan çıkar.{(person.account != null ? " Aynı hesabın öbür cihazları da giremez." : " Hesabı yok: yalnız bu cihaz kaydı giremez.")}\n";
    }

    public static string Forgive(string folder, int id)
    {
        if (!Store.Banned(folder).Contains(id)) return $"{id} numara yasaklı değil.\n";
        Store.WriteBanned(folder, Array.FindAll(Store.BannedLines(folder), line => Store.NumberIn(line) != id));
        return $"{id} numaranın yasağı kalktı.\n";
    }
}
