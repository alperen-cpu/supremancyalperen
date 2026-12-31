using System.Text.Json;
using Game.Rules;

namespace Game.Server;

/// <summary>Reads the map files of the game.</summary>
static class MapFile
{
    sealed class Europe { public Country[] countries; public Province[] provinces; }
    sealed class Country { public string code, name; public bool playable; public decimal income, easy; public int guard; }
    sealed class Province { public string name; public int country, resource; public bool capital; public float x, y; public int[] neighbors; }
    sealed class Sea { public Lane[] lanes; }
    sealed class Lane { public int a, b; public float[] p; }

    public static MatchMaps All(string folder) => new(number => Load(folder, number));

    public static MatchMap Load(string folder, int number = MatchMaps.Newest)
    {
        var map = Read<Europe>(Path.Combine(folder, $"europe{MatchMaps.Ending(number)}.json"));
        var sea = Read<Sea>(Path.Combine(folder, $"sea{MatchMaps.Ending(number)}.json"));
        T[] Of<T>(Func<Province, T> what) => Array.ConvertAll(map.provinces, p => what(p));
        return new MatchMap(
            Array.ConvertAll(map.countries, c => c.playable),
            Array.ConvertAll(map.countries, c => (double)c.income),
            Of(p => p.country), Of(p => p.resource), Of(p => p.capital), Of(p => p.x), Of(p => p.y), Of(p => p.neighbors ?? []),
            Array.ConvertAll(sea.lanes, l => MatchMap.Lane(l.a, l.b, l.p)),
            Array.ConvertAll(map.countries, c => c.code), Of(p => p.name),
            Array.Exists(map.countries, c => c.easy > 0) ? Array.ConvertAll(map.countries, c => (double)(c.easy > 0 ? c.easy : c.income)) : null, Array.ConvertAll(map.countries, c => c.guard));
    }

    /// <summary>Names of the countries by number.</summary>
    public static string[] NamesOf(string folder, int number) => Array.ConvertAll(Read<Europe>(Path.Combine(folder, $"europe{MatchMaps.Ending(number)}.json")).countries, c => c.name);

    static T Read<T>(string path) => JsonSerializer.Deserialize<T>(File.ReadAllBytes(path), Json.Options);
}

static class Json
{
    public static readonly JsonSerializerOptions Options = new() { IncludeFields = true, DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull };
    public static string Text(object value) => JsonSerializer.Serialize(value, value.GetType(), Options);
}
