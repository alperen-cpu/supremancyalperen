using Game.Rules;
using UnityEngine;

namespace Game
{
    /// <summary>Which little play shows what a step does.</summary>
    public enum Showing { Health, Hits, Reach, Speed, Income, Upkeep }

    /// <summary>Names, colours, pictures and numbers of the research tree. The numbers come from the balance.</summary>
    public static class ResearchText
    {
        static readonly string[] Branches = { "Kara", "Hava", "Deniz", "Ekonomi" };
        static readonly Icon[] BranchIcons = { Icon.Tank, Icon.Plane, Icon.Warship, Icon.Money };
        static readonly Color[] Colors = { GeneralText.Hex(0x9db44f), GeneralText.Hex(0x7fc4e8), GeneralText.Hex(0x5d8fe0), GeneralText.Hex(0xf0bd4a) };

        static readonly (string name, string what, Icon unit, Showing show)[] Steps =
        {
            ("Çelik yelek", "piyade canı", Icon.Infantry, Showing.Health),
            ("Delici mermi", "tank vuruşu", Icon.Tank, Showing.Hits),
            ("Uzun namlu", "topçu menzili", Icon.Artillery, Showing.Reach),
            ("Elit ordu", "tüm kara vuruşu", Icon.Tank, Showing.Hits),
            ("Radar", "uçak düşürme", Icon.AirDefence, Showing.Hits),
            ("Ek yakıt", "uçuş menzili", Icon.Plane, Showing.Reach),
            ("Ağır bomba", "bomba gücü", Icon.Raid, Showing.Hits),
            ("Hızlı ikmal", "sorti sayısı", Icon.Airbase, Showing.Speed),
            ("Hızlı çıkarma", "gemiye biniş", Icon.Ship, Showing.Speed),
            ("Zırhlı gövde", "gemi canı", Icon.Warship, Showing.Health),
            ("Uzun top", "gemi menzili", Icon.Warship, Showing.Reach),
            ("Donanma", "gemi vuruşu", Icon.Warship, Showing.Hits),
            ("Verimli sanayi", "gelir", Icon.Industry, Showing.Income),
            ("Hızlı inşaat", "inşaat süresi", Icon.Hammer, Showing.Speed),
            ("Ucuz bakım", "asker bakımı", Icon.Manpower, Showing.Upkeep),
            ("Seri üretim", "yetişme süresi", Icon.Factory, Showing.Speed)
        };

        public static string Name(Branch b) => Branches[(int)b];
        public static Icon Of(Branch b) => BranchIcons[(int)b];
        public static Color Color(Branch b) => Colors[(int)b];

        public static string Name(Tech t) => Steps[(int)t].name;
        public static string What(Tech t) => Steps[(int)t].what;
        public static Showing Show(Tech t) => Steps[(int)t].show;
        /// <summary>The unit or building it makes better.</summary>
        public static Icon Unit(Tech t) => Steps[(int)t].unit;
        /// <summary>On its card.</summary>
        public static Icon Picture(Tech t) => t == Tech.Elite ? Icon.Crown : t == Tech.Navy ? Icon.WarshipBack : Unit(t);

        public static string Value(Tech t)
        {
            if (t == Tech.Ground) return $"{Balance.RearmHours / Balance.QuickRearmHours:0} kat";
            if (t == Tech.Landing) return $"{Balance.QuickBoardingHours:0} saat";
            if (Show(t) == Showing.Reach) return $"{Reach(t).now:0} km";
            bool less = t is Tech.Builders or Tech.Thrift or Tech.Series;
            return (less ? "−%" : "+%") + Mathf.RoundToInt((float)Balance.Gain(t) * 100);
        }

        /// <summary>Kilometres before and after.</summary>
        public static (double old, double now) Reach(Tech t) =>
            t == Tech.Barrels ? (Balance.ShellRange, Balance.LongShellRange) : t == Tech.Tanks ? (Balance.AirRange, Balance.LongAirRange) : (Balance.FleetRange, Balance.LongFleetRange);

        /// <summary>Hours before and after, and what they are spent on.</summary>
        public static (double old, double now, Icon on) Hours(Tech t)
        {
            double Less(double hours) => hours * (1 - Balance.Gain(t));
            double build = Balance.Of(Building.Industry, 1).hours, train = Balance.Of(Rules.Unit.Tank, 1).hours;
            return t switch
            {
                Tech.Ground => (Balance.RearmHours, Balance.QuickRearmHours, Icon.Plane),
                Tech.Landing => (Balance.BoardingHours, Balance.QuickBoardingHours, Icon.Infantry),
                Tech.Builders => (build, Less(build), Icon.Industry),
                _ => (train, Less(train), Icon.Tank)
            };
        }

        public static string Short(double hours) => hours < 1 ? $"{hours * 60:0} dk" : hours.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',') + " sa";
    }
}
