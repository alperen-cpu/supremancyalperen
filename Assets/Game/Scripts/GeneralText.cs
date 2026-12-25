using Game.Rules;
using UnityEngine;

namespace Game
{
    /// <summary>Names, ranks and colours of the generals, and what they do in a few words.</summary>
    public static class GeneralText
    {
        static readonly string[] Names = { "Çelik", "Kaya", "Şimşek", "Barut", "Poyraz", "Defne" };
        static readonly string[] Ranks = { "Tuğgeneral", "Tümgeneral", "Orgeneral" };
        static readonly string[] Effects = { "tankların vuruşu", "savunurken alınan hasar", "yürüyüş hızı", "topçunun vuruşu", "denizde alınan ek hasar", "kendi toprağında iyileşme" };
        static readonly Color[] Tops = { Hex(0x7a5a34), Hex(0x56663f), Hex(0x7c3430), Hex(0x7d6a35), Hex(0x35607c), Hex(0x3f7566) };
        static readonly Color[] Bottoms = { Hex(0x2b2118), Hex(0x1e2618), Hex(0x2a1517), Hex(0x2b2517), Hex(0x152530), Hex(0x162a26) };

        public static readonly Color Gold = Hex(0xffd668), Own = Hex(0xe3a92f), Foe = Hex(0xd8301f), Hurt = Hex(0x6b7072), Dark = Hex(0x101314);

        public static Color Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        public static string Name(GeneralKind kind) => Names[(int)kind];
        public static string RankName(int rank) => Ranks[rank];
        /// <summary>Behind the head and behind the shoulders.</summary>
        public static Color Top(GeneralKind kind) => Tops[(int)kind];
        public static Color Bottom(GeneralKind kind) => Bottoms[(int)kind];

        /// <summary>"+%20" and "tankların vuruşu".</summary>
        public static (string value, string what) Effect(GeneralKind kind, int rank)
        {
            double talent = Balance.Talent(kind, rank);
            string percent = Mathf.RoundToInt((float)talent * 100).ToString();
            string value = kind switch
            {
                GeneralKind.Defne => "×" + (1 + talent).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ','),
                GeneralKind.Kaya or GeneralKind.Poyraz => "−%" + percent,
                _ => "+%" + percent
            };
            return (value, Effects[(int)kind]);
        }
    }
}
