using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace RaskladWindows {
    sealed class LearningFrame {
        internal string Field, Text;
        internal int Start, Length;
        internal LearningFrame Copy() { return (LearningFrame)MemberwiseClone(); }
        internal bool WordAt(int start, string word) {
            return Text != null && start >= 0 && start + word.Length <= Text.Length &&
                Text.Substring(start, word.Length) == word &&
                (start == 0 || !WordChar(Text[start - 1])) &&
                (start + word.Length == Text.Length || !WordChar(Text[start + word.Length])) &&
                !(start >= 2 && (Text[start - 1] == '.' || Text[start - 1] == ':') && Char.IsLetterOrDigit(Text[start - 2])) &&
                !(start + word.Length + 1 < Text.Length && (Text[start + word.Length] == '.' || Text[start + word.Length] == ':') && Char.IsLetterOrDigit(Text[start + word.Length + 1]));
        }
        private static bool WordChar(char c) {
            var kind = Char.GetUnicodeCategory(c);
            return Char.IsLetterOrDigit(c) || c == '_' || c == '-' || c == '\'' || c == '\u2019' ||
                c == '@' || c == '/' || c == '\\' || c == '\u200c' || c == '\u200d' ||
                kind == System.Globalization.UnicodeCategory.NonSpacingMark || kind == System.Globalization.UnicodeCategory.SpacingCombiningMark;
        }
    }
    sealed class ManualLearning {
        internal sealed class Entry {
            internal string Source, Target, Token, Context;
            internal bool Russian;
            internal int Count;
            internal Entry Previous;
            internal Entry Copy() { return new Entry { Source = Source, Target = Target, Token = Token, Russian = Russian, Count = Count, Context = Context }; }
            public override string ToString() {
                string pair = Source + " → " + Target;
                int separator = Context.IndexOf('|');
                string left = separator < 0 ? Context : Context.Substring(0, separator);
                string right = separator < 0 ? "" : Context.Substring(separator + 1);
                if (Context.Length > 0) pair = (left + " [" + pair + "] " + right).Trim();
                return (Russian ? "RU  " : "EN  ") + pair;
            }
        }
        private readonly Dictionary<string, Entry> entries = new Dictionary<string, Entry>(StringComparer.Ordinal);
        private readonly HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
        private readonly string path;
        private bool unavailable;
        internal ManualLearning(string path = null) {
            this.path = path;
            if (path == null || !File.Exists(path)) return;
            try {
                if (new FileInfo(path).Length > 1024 * 1024) throw new IOException("Learning file too large");
                foreach (string line in File.ReadAllLines(path, Encoding.UTF8)) {
                    string[] p = line.Split('\t'); bool language, targetLanguage;
                    if (p.Length != 4 && p.Length != 5 || p[0] != "ru" && p[0] != "en" || p[3] != "1" && p[3] != "2" ||
                        !Language(p[1], out language) || language != (p[0] == "ru") || !Language(p[2], out targetLanguage) ||
                        p[1].Equals(p[2], StringComparison.OrdinalIgnoreCase) || entries.Count >= 1024) continue;
                    string context = p.Length == 5 ? NormalizeContext(p[4]) : "";
                    if (ShortWord(p[1]) && context.Length == 0) continue;
                    entries[Key(p[1], language, context)] = new Entry { Source = ShortWord(p[1]) ? p[1] : p[1].ToLowerInvariant(), Target = p[2], Russian = language, Context = ShortWord(p[1]) ? context : "", Count = p[3] == "2" ? 2 : 1 };
                }
            } catch (IOException) { unavailable = true; DiagnosticLog.Write("learning.load_failed"); }
            catch (UnauthorizedAccessException) { unavailable = true; DiagnosticLog.Write("learning.load_failed"); }
        }
        internal static bool ShortWord(string word) {
            int letters = 0; foreach (char c in word) if (Char.IsLetter(c)) letters++;
            return letters > 0 && letters <= 3;
        }
        private static string Key(string word, bool russian, string context = "") { return (russian ? "ru\t" : "en\t") + (ShortWord(word) ? word : word.ToLowerInvariant()) + "\t" + (ShortWord(word) ? NormalizeContext(context) : ""); }
        private static string NormalizeContext(string value) {
            if (String.IsNullOrEmpty(value)) return "";
            int separator = value.IndexOf('|');
            if (separator < 0) return NormalizeLeft(value);
            string left = NormalizeLeft(value.Substring(0, separator));
            string right = value.Substring(separator + 1);
            bool russian;
            if ((separator > 0 && left.Length == 0) || !Language(right, out russian)) return "";
            return left + "|" + right.ToLowerInvariant();
        }
        private static string NormalizeLeft(string value) {
            if (String.IsNullOrEmpty(value) || value.Length > 129) return "";
            string[] words = value.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length < 1 || words.Length > 2) return "";
            bool language;
            foreach (string word in words) if (!Language(word, out language)) return "";
            return String.Join(" ", words).ToLowerInvariant();
        }
        internal static string ContextBefore(LearningFrame frame, int start) {
            if (frame == null || frame.Text == null || start < 0 || start > frame.Text.Length) return "";
            int end = start; var words = new List<string>();
            while (words.Count < 2) {
                while (end > 0 && InlineSpace(frame.Text[end - 1])) end--;
                int begin = end;
                while (begin > 0 && !Char.IsWhiteSpace(frame.Text[begin - 1])) begin--;
                if (begin == end) break;
                string word = frame.Text.Substring(begin, end - begin); bool russian;
                if (!Language(word, out russian)) break;
                words.Insert(0, word); end = begin;
                if (end > 0 && (frame.Text[end - 1] == '\n' || frame.Text[end - 1] == '\r' || frame.Text[end - 1] == '\t')) break;
            }
            return NormalizeLeft(String.Join(" ", words.ToArray()));
        }
        private static bool InlineSpace(char c) { return c == ' ' || c == '\u00a0' || c == '\u202f'; }
        internal static string PhraseContext(LearningFrame frame, int start, string word) {
            string left = ContextBefore(frame, start);
            int end = start + word.Length, next = end;
            while (next < frame.Text.Length && InlineSpace(frame.Text[next])) next++;
            if (next == end) return left;
            end = next;
            while (end < frame.Text.Length && !Char.IsWhiteSpace(frame.Text[end])) end++;
            while (end > next && ".,!?;:".IndexOf(frame.Text[end - 1]) >= 0) end--;
            string right = frame.Text.Substring(next, end - next);
            bool russian;
            return Language(right, out russian) && frame.WordAt(next, right) ? left + "|" + right.ToLowerInvariant() : left;
        }
        internal static int PreviousWordStart(LearningFrame frame, int start, out string previous) {
            previous = null;
            int end = start;
            while (end > 0 && InlineSpace(frame.Text[end - 1])) end--;
            if (end == start || end == 0) return -1;
            int begin = end;
            while (begin > 0 && !Char.IsWhiteSpace(frame.Text[begin - 1])) begin--;
            previous = frame.Text.Substring(begin, end - begin);
            return frame.WordAt(begin, previous) ? begin : -1;
        }
        private static bool ProtectedCapital(string source, string target, string context) {
            return source.Length == 1 && Char.IsUpper(source[0]) &&
                !(source == "A" && target == "An" && context.IndexOf('|') >= 0);
        }
        internal static bool Language(string word, out bool russian) {
            russian = false; if (String.IsNullOrEmpty(word) || word.Length > 64) return false;
            bool ru = false, en = false;
            for (int i = 0; i < word.Length; i++) {
                char c = Char.ToLowerInvariant(word[i]);
                if (c >= 'а' && c <= 'я' || c == 'ё') ru = true;
                else if (c >= 'a' && c <= 'z') en = true;
                else if ((c == '-' || c == '\'' || c == '\u2019') && i > 0 && i < word.Length - 1 && Char.IsLetter(word[i - 1]) && Char.IsLetter(word[i + 1])) { }
                else return false;
            }
            russian = ru; return ru != en;
        }
        internal int Observe(string source, bool russian, string target, string token, string context = "", bool immediate = false) {
            bool sourceLanguage, targetLanguage;
            if (!Language(source, out sourceLanguage) || sourceLanguage != russian || !Language(target, out targetLanguage) ||
                source.Equals(target, StringComparison.OrdinalIgnoreCase) || String.IsNullOrEmpty(token)) return 0;
            context = NormalizeContext(context);
            if (ShortWord(source) && context.Length == 0 || ProtectedCapital(source, target, context)) return 0;
            string key = Key(source, russian, context), occurrence = key + "\t" + token;
            Entry reverse;
            if (entries.TryGetValue(Key(target, targetLanguage, context), out reverse) && reverse.Token == token && reverse.Target.Equals(source, StringComparison.OrdinalIgnoreCase)) {
                Revoke(target, targetLanguage, source, token, context); return 0;
            }
            if (seen.Contains(occurrence)) return 0;
            Entry old; entries.TryGetValue(key, out old);
            if (old != null && old.Count == 2 && old.Target.Equals(target, StringComparison.OrdinalIgnoreCase)) {
                if (seen.Count >= 4096) seen.Clear();
                seen.Add(occurrence); seen.Add(Key(target, targetLanguage, context) + "\t" + token); return 0;
            }
            if (old == null && entries.Count >= 1024) return 0;
            Entry next = new Entry { Source = ShortWord(source) ? source : source.ToLowerInvariant(), Target = target, Russian = russian,
                Count = immediate && !ShortWord(source) || old != null && old.Target.Equals(target, StringComparison.OrdinalIgnoreCase) ? 2 : 1,
                Token = token, Previous = old == null ? null : old.Copy(), Context = ShortWord(source) ? context : "" };
            Save(key, next); entries[key] = next;
            if (seen.Count >= 4096) seen.Clear();
            seen.Add(occurrence); seen.Add(Key(target, targetLanguage, context) + "\t" + token); return next.Count;
        }
        internal bool TryGet(string source, bool russian, out string target, out bool targetRussian, string context = "") {
            Entry entry;
            return TryGet(source, russian, out target, out targetRussian, out entry, context);
        }
        internal bool TryGet(string source, bool russian, out string target, out bool targetRussian, out Entry matched, string context) {
            target = null; targetRussian = false; matched = null; Entry entry;
            if (ShortWord(source) && NormalizeContext(context).Length == 0 || !entries.TryGetValue(Key(source, russian, context), out entry) || entry.Count < 2 || ProtectedCapital(source, entry.Target, context)) return false;
            target = entry.Target;
            if (!Language(target, out targetRussian)) return false;
            matched = entry;
            return true;
        }
        internal bool Weaken(Entry matched) {
            string key = Key(matched.Source, matched.Russian, matched.Context);
            Entry current;
            if (!entries.TryGetValue(key, out current) || !Object.ReferenceEquals(current, matched) || current.Count != 2) return false;
            Entry observation = current.Copy();
            observation.Count = 1;
            observation.Token = null;
            Save(key, observation);
            entries[key] = observation;
            return true;
        }
        internal bool HasFollowingRule(string source = null, bool russian = false, string left = null) {
            foreach (Entry entry in entries.Values) {
                if (entry.Count == 2 && entry.Context.IndexOf('|') >= 0 && (source == null ||
                    entry.Source == source && entry.Russian == russian && entry.Context.StartsWith(left + "|", StringComparison.Ordinal))) return true;
            }
            return false;
        }
        internal int CountForTest(string source, bool russian, string context = "") { Entry e; return entries.TryGetValue(Key(source, russian, context), out e) ? e.Count : 0; }
        internal IEnumerable<Entry> Entries(int count) {
            foreach (Entry entry in entries.Values)
                if (entry.Count == count) yield return entry.Copy();
        }
        internal bool RemoveEntry(Entry rule) {
            string key = Key(rule.Source, rule.Russian, rule.Context);
            Entry current;
            if (!entries.TryGetValue(key, out current) || current.Count != rule.Count || current.Target != rule.Target) return false;
            Save(key, null);
            return entries.Remove(key);
        }
        internal bool Revoke(string source, bool russian, string target, string token, string context = "") {
            if (String.IsNullOrEmpty(token)) return false;
            string key = Key(source, russian, context); Entry entry;
            if (!entries.TryGetValue(key, out entry) || entry.Token != token || !entry.Target.Equals(target, StringComparison.OrdinalIgnoreCase)) return false;
            Save(key, entry.Previous);
            if (entry.Previous == null) entries.Remove(key); else entries[key] = entry.Previous;
            return true;
        }
        private void Save(string key, Entry proposed) {
            if (unavailable) throw new IOException("Learning file unavailable");
            if (path == null) return;
            List<string> lines = new List<string>();
            foreach (var pair in entries) if (pair.Key != key) lines.Add(Row(pair.Value));
            if (proposed != null) lines.Add(Row(proposed));
            lines.Sort(StringComparer.Ordinal);
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try {
                File.WriteAllLines(temp, lines, Encoding.UTF8);
                if (File.Exists(path)) File.Replace(temp, path, null); else File.Move(temp, path);
            } finally { if (File.Exists(temp)) File.Delete(temp); }
        }
        private static string Row(Entry e) { return (e.Russian ? "ru" : "en") + "\t" + e.Source + "\t" + e.Target + "\t" + e.Count + "\t" + e.Context; }
        internal static void Check() {
            ManualLearning memory = new ManualLearning();
            if (memory.Observe("zxqv", false, "ячйм", "field:1") != 1) throw new Exception("First manual correction must be observation only");
            string target; bool ru;
            if (memory.TryGet("zxqv", false, out target, out ru) || memory.Observe("zxqv", false, "ячйм", "field:1") != 0)
                throw new Exception("Same occurrence must not train repeatedly");
            if (memory.Observe("zxqv", false, "ячйм", "field:2") != 2 || !memory.TryGet("zxqv", false, out target, out ru) || target != "ячйм" || !ru)
                throw new Exception("Second independent correction must create rule");
            if (!memory.Revoke("zxqv", false, "ячйм", "field:2") || memory.TryGet("zxqv", false, out target, out ru))
                throw new Exception("Undo must revoke promotion");
            var shortWords = new ManualLearning();
            if (shortWords.Observe("an", false, "a", "article1", "|book") != 1 ||
                shortWords.Observe("an", false, "a", "article2", "|book") != 2 ||
                !shortWords.TryGet("an", false, out target, out ru, "|book") || target != "a" ||
                shortWords.TryGet("an", false, out target, out ru, "|apple") ||
                shortWords.TryGet("an", false, out target, out ru, "read|book"))
                throw new Exception("Sentence-initial article rules must match the following word");
            if (PhraseContext(new LearningFrame { Text = "an book." }, 0, "an") != "|book" ||
                PhraseContext(new LearningFrame { Text = "read an book" }, 5, "an") != "read|book" ||
                PhraseContext(new LearningFrame { Text = "an\nbook" }, 0, "an") != "" ||
                PhraseContext(new LearningFrame { Text = "an book.com" }, 0, "an") != "" ||
                shortWords.Observe("A", false, "An", "initial1", "|apple") != 1 ||
                shortWords.Observe("A", false, "An", "initial2", "|apple") != 2 ||
                !shortWords.TryGet("A", false, out target, out ru, "|apple") || target != "An" ||
                shortWords.TryGet("a", false, out target, out ru, "|apple") ||
                shortWords.Observe("B", false, "Be", "name", "|apple") != 0)
                throw new Exception("Following-word bounds and capital article protection");
            if (!ShortWord("а-то") || shortWords.Observe("а-то", true, "a-to", "hyphen-isolated") != 0)
                throw new Exception("Short-word protection must count letters, not punctuation");
            if (shortWords.Observe("b", false, "и", "isolated") != 0 ||
                shortWords.Observe("b", false, "и", "apple1", "apple") != 1 ||
                shortWords.Observe("b", false, "и", "google1", "google") != 1 ||
                shortWords.Observe("b", false, "и", "apple2", "apple") != 2 ||
                !shortWords.TryGet("b", false, out target, out ru, "apple") || target != "и" || !ru ||
                shortWords.TryGet("b", false, out target, out ru, "google") || shortWords.TryGet("b", false, out target, out ru) ||
                shortWords.TryGet("b", false, out target, out ru, "new apple") || shortWords.TryGet("B", false, out target, out ru, "apple"))
                throw new Exception("Short words must learn only within the same phrase context");
            if (ContextBefore(new LearningFrame { Text = "first apple b" }, 12) != "first apple" ||
                ContextBefore(new LearningFrame { Text = "old\napple b" }, 10) != "apple" ||
                ContextBefore(new LearningFrame { Text = "buy 5 b" }, 6) != "") throw new Exception("Phrase context must not cross numbers or fields");
            LearningFrame frame = new LearningFrame { Field = "field", Text = "prefix zxqv suffix", Start = 7, Length = 4 };
            if (!frame.WordAt(7, "zxqv") || frame.WordAt(8, "xq") || frame.WordAt(7, "zx")) throw new Exception("Partial-word selections must not train");
            frame.Text = "zxqv123"; if (frame.WordAt(0, "zxqv")) throw new Exception("Numeric token boundary must be preserved");
            frame.Text = "zxqv_tail"; if (frame.WordAt(0, "zxqv")) throw new Exception("Identifier boundary must be preserved");
            frame.Text = "www.zxqv.com"; if (frame.WordAt(4, "zxqv")) throw new Exception("Domain fragment must not teach");
            frame.Text = "zxqv."; if (!frame.WordAt(0, "zxqv")) throw new Exception("Sentence punctuation must remain a boundary");
            var reverse = new ManualLearning();
            reverse.Observe("zxxq", false, "zxxv", "same-occurrence");
            if (reverse.Observe("zxxv", false, "zxxq", "same-occurrence") != 0 || reverse.CountForTest("zxxq", false) != 0 ||
                reverse.Observe("zxxq", false, "zxxv", "same-occurrence") != 0)
                throw new Exception("Reversal/redo must not train either direction");
            bool language;
            foreach (string invalid in new[] { "two words", "foo\tbar", "foo123", "ruс", "-word", "a--b", "http://foo" })
                if (Language(invalid, out language)) throw new Exception("Unsafe learned word accepted");
            string path = Path.Combine(Path.GetTempPath(), "Rasklad-learning-test-" + Guid.NewGuid().ToString("N") + ".txt");
            try {
                var first = new ManualLearning(path); first.Observe("helllo", false, "hello", "first");
                var restarted = new ManualLearning(path);
                if (restarted.Observe("helllo", false, "hello", "second") != 2 ||
                    !new ManualLearning(path).TryGet("helllo", false, out target, out ru) || target != "hello" || ru)
                    throw new Exception("Learning must survive restart");
                if (!restarted.Revoke("helllo", false, "hello", "second") || new ManualLearning(path).TryGet("helllo", false, out target, out ru))
                    throw new Exception("Undo must persistently revoke a rule");
                restarted.Observe("b", false, "и", "a1", "apple"); restarted.Observe("b", false, "и", "a2", "apple");
                restarted.Observe("an", false, "a", "b1", "|book"); restarted.Observe("an", false, "a", "b2", "|book");
                var contextualRestart = new ManualLearning(path);
                if (!contextualRestart.TryGet("b", false, out target, out ru, "apple") || contextualRestart.TryGet("b", false, out target, out ru, "google") ||
                    !contextualRestart.TryGet("an", false, out target, out ru, "|book") || target != "a")
                    throw new Exception("Short-word context must survive restart");
                var rules = new List<Entry>(contextualRestart.Entries(2));
                Entry article = rules.Find(rule => rule.Source == "an");
                if (rules.Count != 2 || article == null || article.ToString() != "EN  [an → a] book" ||
                    !contextualRestart.RemoveEntry(article) || contextualRestart.RemoveEntry(article) ||
                    contextualRestart.TryGet("an", false, out target, out ru, "|book") ||
                    new ManualLearning(path).TryGet("an", false, out target, out ru, "|book") ||
                    !new ManualLearning(path).TryGet("b", false, out target, out ru, "apple"))
                    throw new Exception("Rule list and deletion must persist independently");
                Entry applied;
                if (!contextualRestart.TryGet("b", false, out target, out ru, out applied, "apple") ||
                    !contextualRestart.Weaken(applied) || contextualRestart.Weaken(applied) ||
                    new ManualLearning(path).CountForTest("b", false, "apple") != 1 ||
                    contextualRestart.Observe("b", false, "и", "fresh-correction", "apple") != 2 ||
                    contextualRestart.Weaken(applied) || new ManualLearning(path).CountForTest("b", false, "apple") != 2)
                    throw new Exception("Only the exact applied rule can be weakened; the observation must persist");
            } finally { if (File.Exists(path)) File.Delete(path); }
            var edit = new TypedWordEdit();
            edit.Remember(new LearningFrame { Field = "f", Text = "a zxxq end", Start = 7 });
            edit.Deleted(new LearningFrame { Field = "f", Text = "a zx end", Start = 4 });
            string original, final;
            if (edit.Complete(new LearningFrame { Field = "f", Text = "a zxxv end", Start = 7 }, out original, out final))
                throw new Exception("Partial deletion must not teach");
            edit.Remember(new LearningFrame { Field = "f", Text = "a zxxq end", Start = 7 });
            edit.Deleted(new LearningFrame { Field = "f", Text = "a end", Start = 2 });
            if (!edit.Complete(new LearningFrame { Field = "f", Text = "a zxxv end", Start = 7 }, out original, out final) || original != "zxxq" || final != "zxxv")
                throw new Exception("Verified full deletion and retyping must teach full words");
            Console.WriteLine("manual learning: independent occurrences, undo and whole-word boundaries PASS");
        }
    }
    sealed class TypedWordEdit {
        internal bool Active { get { return baseline != null; } }
        internal bool DeletedForTest { get { return confirmed; } }
        internal bool Editing { get; private set; }
        internal void BeforeDelete(LearningFrame frame) {
            if (baseline == null || frame == null || frame.Field != baseline.Field || frame.Text != baseline.Text || frame.Start != baseline.Start || frame.Length != 0) { Clear(); return; }
            Editing = true;
        }
        private LearningFrame baseline;
        private int wordStart;
        private string original, deletedText;
        private bool confirmed;
        internal void Clear() { baseline = null; confirmed = false; Editing = false; }
        internal bool Precedes(LearningFrame frame, int previousStart, int nextStart) {
            if (baseline == null || Editing || baseline.Field != frame.Field || previousStart != wordStart || nextStart < baseline.Start) return false;
            return frame.Text.Remove(baseline.Start, frame.Start - baseline.Start) == baseline.Text;
        }
        internal void Remember(LearningFrame frame) {
            Clear(); if (frame == null || frame.Text == null || frame.Length != 0 || frame.Start < 2 || frame.Start > frame.Text.Length || frame.Text[frame.Start - 1] != ' ') return;
            int end = frame.Start - 1, start = end;
            while (start > 0 && !Char.IsWhiteSpace(frame.Text[start - 1])) start--;
            string word = frame.Text.Substring(start, end - start); bool russian;
            if (!ManualLearning.Language(word, out russian) || !frame.WordAt(start, word)) return;
            baseline = frame.Copy(); wordStart = start; original = word;
            deletedText = frame.Text.Remove(start, frame.Start - start);
        }
        internal void Deleted(LearningFrame frame) {
            if (baseline == null || frame == null || frame.Field != baseline.Field || frame.Length != 0) { Clear(); return; }
            confirmed = frame.Text == deletedText && frame.Start == wordStart;
        }
        internal bool Complete(LearningFrame frame, out string source, out string target) {
            source = target = null;
            if (!confirmed || baseline == null || frame == null || frame.Field != baseline.Field || frame.Length != 0 || frame.Start <= wordStart + 1 ||
                frame.Start > frame.Text.Length || frame.Text[frame.Start - 1] != ' ') return false;
            target = frame.Text.Substring(wordStart, frame.Start - wordStart - 1);
            bool ru;
            bool valid = ManualLearning.Language(target, out ru) && frame.WordAt(wordStart, target) &&
                frame.Text == deletedText.Insert(wordStart, target + " ");
            source = original; confirmed = false; return valid;
        }
    }
}
