using System;
using System.Text;

namespace Game.Rules
{
    /// <summary>Which names nobody should have to read.</summary>
    public static class Manners
    {
        /// <summary>Bad wherever they stand in a name, even written apart or with digits.</summary>
        static readonly string[] Anywhere =
        {
            "orospu", "orosbu", "siktir", "sikerim", "sikeyim", "sikiyim", "sikis", "amcik", "amkoy", "aminakoy", "aminako", "yarak", "yarrak", "gavat", "pezevenk", "kaltak", "fahise",
            "ibne", "gotveren", "kahpe", "serefsiz", "porno", "fuck", "nigger", "nigga", "faggot", "bitch", "hitler", "asshole", "whore"
        };
        /// <summary>Too short for that: only as a word of its own.</summary>
        static readonly string[] Alone = { "amk", "amq", "aq", "awk", "sik", "siki", "sikik", "sikim", "got", "gotun", "oc", "pic", "pust", "mk", "nazi", "cunt", "dick", "penis", "tecavuz", "isid", "pkk", "feto" };
        /// <summary>Names that would pass for the game itself.</summary>
        static readonly string[] Official = { "admin", "yonetici", "moderator", "sunucu", "sistem", "destek", "dunyasavasi", "apple", "bot" };

        public static bool Allows(string name)
        {
            string plain = Plain(name);
            string joined = plain.Replace(" ", ""), once = Once(joined);
            foreach (string bad in Anywhere) if (joined.Contains(bad) || once.Contains(bad)) return false;
            foreach (string official in Official) if (joined == official) return false;
            // Letters written apart: "a m k".
            foreach (string bad in Alone) if (joined == bad || once == bad) return false;
            foreach (string word in plain.Split(' ')) if (Array.IndexOf(Alone, word) >= 0) return false;
            return true;
        }

        /// <summary>Small letters without their marks, digits that stand for letters turned back, everything else a space.</summary>
        static string Plain(string name)
        {
            // By hand: the server runs without the tables of the languages.
            const string marked = "âàáäãåçéèêëğíìîïıñóòôöõøşúùûüýαаеорсухк", bare = "aaaaaaceeeegiiiiinoooooosuuuuyaaeopcyxk";
            var plain = new StringBuilder();
            foreach (char c in name ?? "")
            {
                char low = c switch { 'İ' or 'I' or '1' or '!' or '|' => 'i', '0' => 'o', '3' => 'e', '4' or '@' => 'a', '5' or '$' => 's', '7' => 't', _ => char.ToLowerInvariant(c) };
                int at = marked.IndexOf(low);
                if (at >= 0) low = bare[at];
                plain.Append(low is >= 'a' and <= 'z' ? low : ' ');
            }
            return plain.ToString().Trim();
        }

        /// <summary>Every letter in a row only once: "siiiktir".</summary>
        static string Once(string text)
        {
            var once = new StringBuilder();
            foreach (char c in text) if (once.Length == 0 || once[once.Length - 1] != c) once.Append(c);
            return once.ToString();
        }
    }
}
