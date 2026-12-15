using System;
using System.Collections.Generic;

namespace RaskladWindows {
    static class CorrectionPolicy {
        private const string Vowels = "аеёиоуыэюяaeiouy";
        private static bool Vowel(char c) { return Vowels.IndexOf(c) >= 0; }
        internal static bool OtherForm(string a, string b) {
            a = a.ToLowerInvariant(); b = b.ToLowerInvariant();
            if (a.Length == 0 || b.Length == 0) return false;
            if (a.Length == b.Length && a.Substring(0, a.Length - 1) == b.Substring(0, b.Length - 1) &&
                Vowel(a[a.Length - 1]) && Vowel(b[b.Length - 1])) return true;
            bool pluralA = a.EndsWith("ы") || a.EndsWith("и") || a.EndsWith("s");
            bool pluralB = b.EndsWith("ы") || b.EndsWith("и") || b.EndsWith("s");
            if (pluralA && !pluralB && !b.StartsWith(a, StringComparison.Ordinal)) return true;
            if (a.Length <= b.Length || !a.StartsWith(b, StringComparison.Ordinal)) return false;
            string tail = a.Substring(b.Length);
            return tail == "s" || tail == "es" || tail.Length == 1 && Vowel(tail[0]) && tail[0] != b[b.Length - 1];
        }
        private static readonly string[] Rows = { "йцукенгшщзхъ", "фывапролджэ", "ячсмитьбю", "qwertyuiop", "asdfghjkl", "zxcvbnm" };
        private static bool Neighbors(char a, char b) {
            int ar = -1, ac = -1, br = -1, bc = -1;
            for (int r = 0; r < Rows.Length; r++) {
                int c = Rows[r].IndexOf(a); if (c >= 0) { ar = r; ac = c; }
                c = Rows[r].IndexOf(b); if (c >= 0) { br = r; bc = c; }
            }
            if (ar < 0 || br < 0 || ar / 3 != br / 3) return false;
            if (ar == br) return Math.Abs(ac - bc) == 1;
            return ar < br ? br - ar == 1 && (bc == ac || bc == ac - 1) :
                ar - br == 1 && (ac == bc || ac == bc - 1);
        }
        internal static bool KeyboardRun(string value) {
            for (int i = 1; i < value.Length; i++)
                if (value[i] != value[i - 1] && !Neighbors(value[i - 1], value[i])) return false;
            return true;
        }
        internal static bool TypoLike(string a, string b) {
            a = a.ToLowerInvariant(); b = b.ToLowerInvariant();
            // Preserve the existing Windows-specific, dictionary-confirmed bound-suffix correction.
            if (a.EndsWith("-нибуть", StringComparison.Ordinal) && b == a.Substring(0, a.Length - 6) + "нибудь") return true;
            int[,] d = new int[a.Length + 1, b.Length + 1];
            for (int i = 0; i <= a.Length; i++) d[i, 0] = i;
            for (int j = 0; j <= b.Length; j++) d[0, j] = j;
            for (int i = 1; i <= a.Length; i++) for (int j = 1; j <= b.Length; j++) {
                d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
                if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1]) d[i, j] = Math.Min(d[i, j], d[i - 2, j - 2] + 1);
            }
            bool single = d[a.Length, b.Length] == 1;
            int x = a.Length, y = b.Length;
            while (x > 0 || y > 0) {
                if (x > 0 && y > 0 && a[x - 1] == b[y - 1] && d[x, y] == d[x - 1, y - 1]) { x--; y--; }
                else if (x > 1 && y > 1 && a[x - 1] == b[y - 2] && a[x - 2] == b[y - 1] && d[x, y] == d[x - 2, y - 2] + 1) { x -= 2; y -= 2; }
                else if (x > 0 && y > 0 && d[x, y] == d[x - 1, y - 1] + 1) {
                    if (!Neighbors(a[x - 1], b[y - 1]) && !(single && Vowel(a[x - 1]) && Vowel(b[y - 1]))) return false;
                    x--; y--;
                } else if (x > 0 && d[x, y] == d[x - 1, y] + 1) x--;
                else y--;
            }
            return true;
        }
        private static readonly HashSet<string> RussianPhrases = new HashSet<string>(new[] {
            "так как", "так что", "как бы", "что ли", "все же", "всё же", "а то", "и так", "как раз", "раз так",
            "так же", "то же", "что же", "как же", "да ну", "ну да", "не то", "вот так" }, StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> EnglishPhrases = new HashSet<string>(new[] {
            "in the", "of the", "to the", "on the", "at the", "by the", "for the", "and the", "is it", "it is",
            "so on", "as if", "if so", "or so", "to be", "of it", "in it", "on it", "at all", "and so" }, StringComparer.OrdinalIgnoreCase);
        internal static bool SetPhrase(string phrase, bool russian) { return (russian ? RussianPhrases : EnglishPhrases).Contains(phrase); }
    }
}
