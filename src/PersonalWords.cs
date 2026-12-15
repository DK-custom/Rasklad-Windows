using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace RaskladWindows {
    sealed class PersonalWords {
        private sealed class Entry {
            internal string Word;
            internal bool Russian;
            internal int Count, Days;
            internal DateTime First, Last;
        }
        private Dictionary<string, Entry> entries = new Dictionary<string, Entry>(StringComparer.Ordinal);
        private readonly string path;
        private readonly Func<DateTime> clock;
        private bool unavailable;
        private const int Limit = 2000;
        private static string Normalize(string word) { return word.ToLowerInvariant().Replace('\u2019', '\''); }
        private static string Key(string word, bool russian) { return (russian ? "ru\t" : "en\t") + Normalize(word); }
        private static bool Confirmed(Entry entry) { return entry.Count >= 3 && entry.Days >= 2; }
        internal PersonalWords(string path = null, Func<DateTime> clock = null) {
            this.path = path; this.clock = clock ?? (() => DateTime.Today);
            if (path == null || !File.Exists(path)) return;
            try {
                if (new FileInfo(path).Length > 1024 * 1024) throw new IOException("Personal vocabulary file too large");
                DateTime today = this.clock().Date;
                foreach (string line in File.ReadAllLines(path, Encoding.UTF8)) {
                    string[] parts = line.Split('\t');
                    int count, days; DateTime first, last;
                    if (parts.Length != 6 || parts[0] != "ru" && parts[0] != "en" ||
                        !Candidate(parts[1], parts[0] == "ru") ||
                        !Int32.TryParse(parts[2], out count) || count < 1 || count > 3 ||
                        !Int32.TryParse(parts[3], out days) || days < 1 || days > 2 || days > count ||
                        !DateTime.TryParseExact(parts[4], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out first) ||
                        !DateTime.TryParseExact(parts[5], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out last) ||
                        first > last || last > today || (today - last).Days > 180 ||
                        days == 2 && first == last || entries.Count >= Limit) continue;
                    var entry = new Entry { Word = Normalize(parts[1]), Russian = parts[0] == "ru", Count = count, Days = days, First = first, Last = last };
                    if (!Confirmed(entry) && (today - first).Days > 30) continue;
                    entries[Key(entry.Word, entry.Russian)] = entry;
                }
            } catch (IOException) { unavailable = true; DiagnosticLog.Write("personal.load_failed"); }
            catch (UnauthorizedAccessException) { unavailable = true; DiagnosticLog.Write("personal.load_failed"); }
        }
        internal static bool Candidate(string word, bool russian) {
            if (String.IsNullOrEmpty(word) || word.Length > 32 || word == word.ToUpperInvariant()) return false;
            string value = Normalize(word);
            int letters = 0;
            for (int i = 0; i < value.Length; i++) {
                char c = value[i];
                bool letter = russian ? c >= '\u0430' && c <= '\u044f' || c == '\u0451' : c >= 'a' && c <= 'z';
                if (letter) { letters++; continue; }
                if ((c != '-' && c != '\'') || i == 0 || i == value.Length - 1 || !Char.IsLetter(value[i - 1]) || !Char.IsLetter(value[i + 1])) return false;
            }
            return letters >= 4 && letters <= 30 && !CorrectionPolicy.KeyboardRun(value);
        }
        internal bool Knows(string word, bool russian) {
            if (String.IsNullOrEmpty(word)) return false;
            Entry entry;
            DateTime today = clock().Date;
            return entries.TryGetValue(Key(word, russian), out entry) && Confirmed(entry) && today >= entry.Last && (today - entry.Last).Days <= 180;
        }
        internal void Observe(string word, bool russian) {
            if (!Candidate(word, russian)) return;
            DateTime today = clock().Date;
            string key = Key(word, russian);
            Entry old;
            entries.TryGetValue(key, out old);
            if (old != null && today < old.Last) return;
            if (old != null && ((today - old.Last).Days > 180 || !Confirmed(old) && (today - old.First).Days > 30)) old = null;
            if (old != null && Confirmed(old) && old.Last == today) return;
            var next = new Entry { Word = Normalize(word), Russian = russian, First = old == null ? today : old.First, Last = today,
                Count = old == null ? 1 : Math.Min(3, old.Count + 1), Days = old == null ? 1 : Math.Min(2, old.Days + (old.Last == today ? 0 : 1)) };
            var proposed = new Dictionary<string, Entry>(entries, StringComparer.Ordinal);
            proposed[key] = next;
            if (proposed.Count > Limit) {
                string oldest = null;
                foreach (var item in proposed)
                    if (oldest == null || item.Value.Last < proposed[oldest].Last ||
                        item.Value.Last == proposed[oldest].Last && item.Value.Count < proposed[oldest].Count) oldest = item.Key;
                proposed.Remove(oldest);
            }
            Save(proposed);
        }
        internal void Forget(string word) {
            if (String.IsNullOrEmpty(word)) return;
            var proposed = new Dictionary<string, Entry>(entries, StringComparer.Ordinal);
            bool removed = proposed.Remove(Key(word, true));
            removed |= proposed.Remove(Key(word, false));
            if (removed) Save(proposed);
        }
        private void Save(Dictionary<string, Entry> proposed) {
            if (unavailable) throw new IOException("Personal vocabulary file unavailable");
            if (path != null) {
                var lines = new List<string>();
                foreach (Entry entry in proposed.Values) lines.Add((entry.Russian ? "ru" : "en") + "\t" + entry.Word + "\t" + entry.Count + "\t" + entry.Days + "\t" +
                    entry.First.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "\t" + entry.Last.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                lines.Sort(StringComparer.Ordinal);
                string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try {
                    File.WriteAllLines(temp, lines, Encoding.UTF8);
                    if (File.Exists(path)) File.Replace(temp, path, null); else File.Move(temp, path);
                } finally { if (File.Exists(temp)) File.Delete(temp); }
            }
            entries = proposed;
        }
    }
}
