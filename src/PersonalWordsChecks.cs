using System;
using System.IO;

namespace RaskladWindows {
    static class PersonalWordsChecks {
        private static void Require(bool value, string message) { if (!value) throw new Exception(message); }
        internal static void Run() {
            DateTime day = new DateTime(2026, 1, 1);
            string path = Path.Combine(Path.GetTempPath(), "Rasklad-personal-" + Guid.NewGuid().ToString("N") + ".txt");
            try {
                var words = new PersonalWords(path, () => day);
                Require(!words.Knows("zorvex", false), "New vocabulary must start empty");
                words.Observe("zorvex", false); words.Observe("zorvex", false); words.Observe("Zorvex", false);
                Require(!words.Knows("zorvex", false), "Three uses on one day must not teach a word");
                words = new PersonalWords(path, () => day);
                Require(!words.Knows("zorvex", false), "Restart must not promote an observation");
                day = day.AddDays(1); words.Observe("zorvex", false);
                Require(words.Knows("ZORVEX", false) && !words.Knows("зорвекс", true), "Vocabulary must be case insensitive and language specific");
                words = new PersonalWords(path, () => day);
                Require(words.Knows("zorvex", false), "Confirmed vocabulary must survive restart");
                using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read)) {
                    bool failed = false;
                    try { words.Forget("zorvex"); } catch (IOException) { failed = true; }
                    Require(failed && words.Knows("zorvex", false), "A failed save must preserve confirmed vocabulary in memory");
                }
                words.Forget("Zorvex");
                Require(!words.Knows("zorvex", false) && !new PersonalWords(path, () => day).Knows("zorvex", false), "Undo must forget vocabulary on disk");
                foreach (string rejected in new[] { "git", "asdf", "qwer", "aaaa", "фыва", "word123", "ab cd", "foo--bar", "-word", "word-", "can''tt", "abc/def", "hello@there" }) {
                    words.Observe(rejected, false); words.Observe(rejected, false); day = day.AddDays(1); words.Observe(rejected, false);
                    Require(!words.Knows(rejected, false), "Unsafe vocabulary accepted: " + rejected);
                }
                Require(PersonalWords.Candidate("зорвекс", true) && PersonalWords.Candidate("zor-vex", false) &&
                    PersonalWords.Candidate("zor'vex", false) && !PersonalWords.Candidate("зорвекс", false), "Vocabulary alphabet and joiner checks failed");
                words.Observe("zorvex", false); words.Observe("zorvex", false);
                day = day.AddDays(31); words.Observe("zorvex", false);
                Require(!words.Knows("zorvex", false), "Sparse observations must expire after thirty days");
                day = day.AddDays(1); words.Observe("zorvex", false); words.Observe("zorvex", false);
                Require(words.Knows("zorvex", false), "Three recent uses over two days must teach vocabulary");
                day = day.AddDays(181);
                Require(!words.Knows("zorvex", false) && !new PersonalWords(path, () => day).Knows("zorvex", false), "Inactive vocabulary must expire in memory and after restart");
                File.WriteAllText(path, "en\tgit\t3\t2\t2026-01-01\t2026-01-02\nen\tzorvex\t3\t2\tnot-a-date\t2026-01-02\n");
                words = new PersonalWords(path, () => day);
                Require(!words.Knows("git", false) && !words.Knows("zorvex", false), "Malformed records must not become vocabulary");
                var limited = new PersonalWords(null, () => day);
                DateTime quotaDay = day;
                for (int i = 0; i < 2000; i++) {
                    string value = "vex" + (char)('a' + i / 676) + (char)('a' + i / 26 % 26) + (char)('a' + i % 26) + "zor";
                    day = quotaDay; limited.Observe(value, false); limited.Observe(value, false);
                    day = quotaDay.AddDays(1); limited.Observe(value, false);
                }
                Require(limited.Knows("vexaaazor", false), "Quota fixture must contain confirmed vocabulary before eviction");
                day = quotaDay.AddDays(2); limited.Observe("vexcyyzor", false); limited.Observe("vexcyyzor", false);
                day = quotaDay.AddDays(3); limited.Observe("vexcyyzor", false);
                Require(!limited.Knows("vexaaazor", false) && limited.Knows("vexcyyzor", false), "Vocabulary limit must evict older words");
                Console.WriteLine("Personal vocabulary: distinct days, persistence, expiry, undo and candidate guards PASS");
            } finally { if (File.Exists(path)) File.Delete(path); }
        }
    }
}
