namespace Sector.Ops
{
    // Korean particles that depend on whether the word before them ends in a consonant (받침), so dynamic text never
    // needs '을(를)'. Closing quotes and brackets are skipped; digits are read as Sino-Korean numbers.
    public static class Josa
    {
        public static bool Batchim(string word)
        {
            char c = Last(word);
            if (c >= '가' && c <= '힣') return (c - '가') % 28 != 0;
            if (c >= '0' && c <= '9') return "013678".IndexOf(c) >= 0;
            return false;
        }

        // ㄹ 받침 takes '로' like a vowel
        static bool RieulOrVowel(string word)
        {
            char c = Last(word);
            if (c >= '가' && c <= '힣') { int t = (c - '가') % 28; return t == 0 || t == 8; }
            if (c >= '0' && c <= '9') return "1278".IndexOf(c) >= 0 || "2459".IndexOf(c) >= 0;
            return true;
        }

        static char Last(string word)
        {
            if (string.IsNullOrEmpty(word)) return ' ';
            for (int i = word.Length - 1; i >= 0; i--)
                if ("'\")]』」 ".IndexOf(word[i]) < 0) return word[i];
            return ' ';
        }

        public static string Eul(string word) => Batchim(word) ? "을" : "를";
        public static string Eun(string word) => Batchim(word) ? "은" : "는";
        public static string IGa(string word) => Batchim(word) ? "이" : "가";
        public static string Gwa(string word) => Batchim(word) ? "과" : "와";
        public static string Ro(string word) => RieulOrVowel(word) ? "로" : "으로";
    }
}
