using System;
using System.Collections.Generic;
using System.Text;

namespace Game.Rules
{
    /// <summary>Which names nobody should have to read.</summary>
    public static class Manners
    {
        /// <summary>Bad wherever they stand in a name, even written apart or with digits.</summary>
        static readonly string[] Anywhere =
        {
            "orospu", "orosbu", "siktir", "sikerim", "sikeyim", "sikiyim", "aminakoy", "aminako", "yarrak", "pezevenk", "kaltak", "fahise",
            "ibne", "gotveren", "kahpe", "serefsiz", "yavsak", "surtuk", "gotlek", "orospi", "oruspu", "porno", "fuck", "nigger", "nigga", "faggot", "bitch", "hitler", "asshole", "whore"
        };
        /// <summary>Too short for that: only as a word of its own.</summary>
        static readonly string[] Alone = { "amk", "amq", "aq", "awk", "sik", "siki", "sikik", "sikim", "sikis", "amkoy", "yarak", "gavat", "amcik", "amkk", "aqq", "got", "gotun", "oc", "pic", "pust", "mk", "nazi", "cunt", "dick", "penis", "tecavuz", "isid", "pkk", "feto" };
        /// <summary>Names that would pass for the game itself.</summary>
        static readonly string[] Official = { "admin", "yonetici", "moderator", "sunucu", "sistem", "destek", "dunyasavasi", "apple", "bot" };

        /// <summary>A longer list, which only the server has; words of their own like <see cref="Alone"/>.</summary>
        static readonly HashSet<string> learned = new HashSet<string>();

        /// <summary>Takes in a list with one word or saying a line. What follows a # is for people.</summary>
        public static void Learn(IEnumerable<string> lines)
        {
            foreach (string line in lines)
            {
                string word = Plain(line.Split('#')[0]).Replace(" ", "");
                if (word.Length > 1) learned.Add(word);
            }
        }

        static bool Bad(string word) => Array.IndexOf(Alone, word) >= 0 || learned.Contains(word);

        /// <summary>"Sık", "şık" and what is made from them only look bad without their marks.</summary>
        static bool Dressed(string raw)
        {
            foreach (string start in new[] { "sık", "şık", "Sık", "Şık", "ŞIK", "şik", "Şik", "ŞİK" }) if (raw.StartsWith(start, StringComparison.Ordinal)) return true;
            return false;
        }

        public static bool Allows(string name)
        {
            string plain = Plain(name);
            string joined = plain.Replace(" ", ""), once = Once(joined);
            foreach (string bad in Anywhere) if (joined.Contains(bad) || once.Contains(bad)) return false;
            foreach (string official in Official) if (joined == official) return false;
            // Letters written apart: "a m k".
            string[] words = plain.Split(' '), raw = (name ?? "").Trim().Split(' ');
            if (raw.Length == 1 && Dressed(raw[0])) return true;
            if (Bad(joined) || Bad(Calm(joined))) return false;
            // The same words in both as long as only spaces stand between them.
            for (int i = 0; i < words.Length; i++)
                if (words[i].Length > 0 && (Bad(words[i]) || Bad(Calm(words[i]))) && !(raw.Length == words.Length && Dressed(raw[i]))) return false;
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

        /// <summary>The same only for words drawn out on purpose: "sikke" is a coin.</summary>
        static string Calm(string word)
        {
            for (int i = 2; i < word.Length; i++) if (word[i] == word[i - 1] && word[i] == word[i - 2]) return Once(word);
            return word;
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
