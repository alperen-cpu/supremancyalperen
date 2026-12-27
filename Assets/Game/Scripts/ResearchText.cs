using Game.Rules;
using UnityEngine;

namespace Game
{
    /// <summary>Names, colours, pictures and numbers of the research tree. The numbers come from the balance.</summary>
    public static class ResearchText
    {
        static readonly string[] Branches = { "Kara", "Hava", "Deniz", "Ekonomi" };
        static readonly Color[] Colors = { GeneralText.Hex(0x9db44f), GeneralText.Hex(0x7fc4e8), GeneralText.Hex(0x5d8fe0), GeneralText.Hex(0xf0bd4a) };

        static readonly (string name, string what, Icon unit)[] Steps =
        {
            ("Çelik yelek", "piyade canı", Icon.Infantry),
            ("Delici mermi", "tank vuruşu", Icon.Tank),
            ("Uzun namlu", "topçu menzili", Icon.Artillery),
            ("Elit ordu", "tüm kara vuruşu", Icon.Tank),
            ("Radar", "uçak düşürme", Icon.AirDefence),
            ("Ek yakıt", "uçuş menzili", Icon.Plane),
            ("Ağır bomba", "bomba gücü", Icon.Raid),
            ("Hızlı ikmal", "sorti sayısı", Icon.Airbase),
            ("Hızlı çıkarma", "gemiye biniş", Icon.Ship),
            ("Zırhlı gövde", "gemi canı", Icon.Warship),
            ("Uzun top", "gemi menzili", Icon.Warship),
            ("Donanma", "gemi vuruşu", Icon.Warship),
            ("Verimli sanayi", "gelir", Icon.Industry),
            ("Hızlı inşaat", "inşaat süresi", Icon.Hammer),
            ("Ucuz bakım", "asker bakımı", Icon.Manpower),
            ("Seri üretim", "yetişme süresi", Icon.Factory)
        };

        public static string Name(Branch b) => Branches[(int)b];
        public static Color Color(Branch b) => Colors[(int)b];

        public static string Name(Tech t) => Steps[(int)t].name;
        public static string What(Tech t) => Steps[(int)t].what;
        /// <summary>The unit or building it makes better.</summary>
        public static Icon Unit(Tech t) => Steps[(int)t].unit;
        /// <summary>On its card.</summary>
        public static Icon Picture(Tech t) => t == Tech.Elite ? Icon.Crown : t == Tech.Navy ? Icon.WarshipBack : Unit(t);

        public static string Value(Tech t)
        {
            if (t == Tech.Ground) return $"{Balance.RearmHours / Balance.QuickRearmHours:0} kat";
            if (t == Tech.Landing) return $"{Balance.QuickBoardingHours:0} saat";
            if (t is Tech.Barrels or Tech.Tanks or Tech.SeaGuns) return $"{Reach(t).now:0} km";
            bool less = t is Tech.Builders or Tech.Thrift or Tech.Series;
            return (less ? "−%" : "+%") + Mathf.RoundToInt((float)Balance.Gain(t) * 100);
        }

        /// <summary>Kilometres before and after.</summary>
        public static (double old, double now) Reach(Tech t) =>
            t == Tech.Barrels ? (Balance.ShellRange, Balance.LongShellRange) : t == Tech.Tanks ? (Balance.AirRange, Balance.LongAirRange) : (Balance.FleetRange, Balance.LongFleetRange);

        /// <summary>What it is now and what it will be, in this unit.</summary>
        public static (double now, double then, string unit) Compare(Tech t)
        {
            double more = 1 + Balance.Gain(t), less = 1 - Balance.Gain(t);
            (double, double, string) From(double value, double by, string unit) => (value, value * by, unit);
            switch (t)
            {
                case Tech.Barrels or Tech.Tanks or Tech.SeaGuns:
                    var (old, now) = Reach(t);
                    return (old, now, "km");
                case Tech.Vests: return From(Balance.HitPoints(Rules.Unit.Infantry), more, "can");
                case Tech.Hulls: return From(Balance.HitPoints(Rules.Unit.Warship), more, "can");
                case Tech.Shells: return From(Balance.Fire(Rules.Unit.Tank, Rules.Unit.Infantry, true), more, "hasar");
                case Tech.Radar: return From(Balance.FlakFire, more, "hasar");
                case Tech.Bombs: return From(Balance.Fire(Rules.Unit.Plane, Rules.Unit.Tank, true), more, "hasar");
                case Tech.Navy: return From(Balance.ShipToShip, more, "hasar");
                case Tech.Ground: return (1, Balance.RearmHours / Balance.QuickRearmHours, "sorti");
                case Tech.Landing: return (Balance.BoardingHours, Balance.QuickBoardingHours, "saat");
                case Tech.Industry: return From(Balance.CountryIncome(Rules.Resource.Money), more, "para");
                case Tech.Builders: return From(Balance.Of(Building.Industry, 1).hours, less, "saat");
                case Tech.Thrift: return From(Balance.Upkeep, less, "para");
                case Tech.Series: return From(Balance.Of(Rules.Unit.Tank, 1).hours, less, "saat");
                default: return From(100, more, "güç");
            }
        }

        public static string Number(double value) => value.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',');

        public static string Short(double hours) => hours < 1 ? $"{hours * 60:0} dk" : Number(hours) + " sa";
    }
}
