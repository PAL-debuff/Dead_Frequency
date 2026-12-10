using System.Text;

namespace DeadFrequency.Core
{
    /// <summary>
    /// Basic nickname filter, applied by the server when a player connects (so a modified client can't skip
    /// it). A name containing a blocked word is replaced, not censored with asterisks. Deliberately small:
    /// common English, Malay and Chinese profanity and slurs, matched after removing spaces, punctuation and
    /// simple letter swaps (0→o, 1→i, 3→e, 4→a, 5→s, @→a, $→s).
    /// </summary>
    public static class NameFilter
    {
        public const string Replacement = "Survivor";

        // Matched anywhere in the normalised name.
        static readonly string[] s_Anywhere =
        {
            "fuck", "shit", "bitch", "cunt", "nigger", "nigga", "faggot", "whore", "slut", "pussy",
            "asshole", "bastard", "retard", "motherf", "penis", "vagina",
            "pukimak", "puki", "babi", "kimak", "lancau", "pantat", "sundal", "celaka", "bangsat", "keparat", "kontol",
            "傻逼", "煞笔", "操你", "草你", "肏", "他妈", "你妈", "妈的", "鸡巴", "婊子", "草泥马", "贱人", "去死",
        };

        // Short words only blocked as the whole name or with digits (avoids "glass", "classic", "assassin").
        static readonly string[] s_WholeWord = { "ass", "rape", "dick", "fag", "cum", "tit", "kkk", "nazi", "sial", "bodoh" };

        public static bool IsAllowed(string name)
        {
            string n = Normalize(name);
            foreach (var word in s_Anywhere)
                if (n.Contains(word)) return false;
            string lettersOnly = StripDigits(n);
            foreach (var word in s_WholeWord)
                if (lettersOnly == word) return false;
            return true;
        }

        public static string Clean(string name) => IsAllowed(name) ? name : Replacement;

        static string Normalize(string name)
        {
            var sb = new StringBuilder(name.Length);
            foreach (char raw in name.ToLowerInvariant())
            {
                char c = raw switch
                {
                    '0' => 'o', '1' => 'i', '!' => 'i', '3' => 'e', '4' => 'a', '@' => 'a', '5' => 's', '$' => 's', '7' => 't',
                    _ => raw,
                };
                if (char.IsLetterOrDigit(c)) sb.Append(c);
            }
            return sb.ToString();
        }

        static string StripDigits(string s)
        {
            var sb = new StringBuilder(s.Length);
            foreach (char c in s) if (!char.IsDigit(c)) sb.Append(c);
            return sb.ToString();
        }
    }
}
