using System.Globalization;
using Game.Rules;

namespace Game
{
    /// <summary>Turkish names and number formats shown to the player.</summary>
    public static class GameText
    {
        static readonly NumberFormatInfo Numbers = new() { NumberGroupSeparator = ".", NumberDecimalSeparator = "," };
        static readonly string[] Buildings = { "Sanayi", "Kışla", "Tank fabrikası", "Hava üssü", "Tahkimat", "Tersane" };
        static readonly string[] Units = { "Piyade", "Tank", "Uçak", "Topçu", "Hava sav.", "Savaş gem." };

        /// <summary>In capitals, with the dots where Turkish has them.</summary>
        public static string Upper(string text) => text.Replace('i', 'İ').Replace('ı', 'I').ToUpperInvariant();

        public static string Of(Building b) => Buildings[(int)b];
        public static string Of(Unit u) => Units[(int)u];

        public static string Number(double value) => System.Math.Floor(value + 1e-6).ToString("#,0", Numbers);

        /// <summary>What planes can bomb in a city that gives this.</summary>
        public static string Works(Resource r) => r == Resource.Oil ? "Petrol tesisi" : "Çelik tesisi";

        /// <summary>Millions are cut short so that they fit the top bar.</summary>
        public static string Short(double value) => value < 1e6 ? Number(value) : (System.Math.Floor(value / 1e4) / 100).ToString("0.##", Numbers) + " mn";

        /// <summary>"Ankara'yı", "İzmir'i": a name as the thing something is done to.</summary>
        public static string Object(string name)
        {
            const string vowels = "aıoueiöüAIOUEİÖÜ";
            int last = name.Length - 1;
            while (last > 0 && vowels.IndexOf(name[last]) < 0) last--;
            char end = "aıAI".IndexOf(name[last]) >= 0 ? 'ı' : "ouOU".IndexOf(name[last]) >= 0 ? 'u' : "öüÖÜ".IndexOf(name[last]) >= 0 ? 'ü' : 'i';
            return name + (last == name.Length - 1 ? "'y" : "'") + end;
        }

        /// <summary>"Ankara'da", "Tebriz'de", "Rabat'ta": where something happens.</summary>
        public static string In(string name)
        {
            const string vowels = "aıoueiöüAIOUEİÖÜ";
            int last = name.Length - 1;
            while (last > 0 && vowels.IndexOf(name[last]) < 0) last--;
            return name + "'" + ("fstkçşhpFSTKÇŞHP".IndexOf(name[^1]) >= 0 ? 't' : 'd') + ("aıouAIOU".IndexOf(name[last]) >= 0 ? 'a' : 'e');
        }

        /// <summary>"Ankara'ya", "İzmir'e": where something goes.</summary>
        public static string To(string name)
        {
            const string vowels = "aıoueiöüAIOUEİÖÜ";
            int last = name.Length - 1;
            while (last > 0 && vowels.IndexOf(name[last]) < 0) last--;
            return name + (last == name.Length - 1 ? "'y" : "'") + ("aıouAIOU".IndexOf(name[last]) >= 0 ? 'a' : 'e');
        }

        public static string Duration(double seconds)
        {
            int minutes = (int)System.Math.Ceiling(seconds / 60);
            if (minutes >= 2 * 24 * 60) return $"{minutes / 1440} gün {minutes % 1440 / 60} sa";
            if (minutes < 60) return minutes + " dk";
            return minutes % 60 == 0 ? minutes / 60 + " sa" : $"{minutes / 60} sa {minutes % 60} dk";
        }
    }
}
