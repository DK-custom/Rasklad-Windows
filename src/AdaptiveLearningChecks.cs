using System;
using System.Collections.Generic;
using System.Text;

namespace RaskladWindows {
    static class AdaptiveLearningChecks {
        private static void Require(bool ok, string message) { if (!ok) throw new Exception(message); }
        internal static void Run() {
            var memory = new ManualLearning();
            string target; bool russian;
            Require(memory.Observe("zxqv", false, "ячйм", "first", "", true) == 2 &&
                memory.TryGet("zxqv", false, out target, out russian) && target == "ячйм" && russian, "Unknown whole words must learn from the first verified correction");
            Require(memory.Revoke("zxqv", false, "ячйм", "first") && !memory.TryGet("zxqv", false, out target, out russian), "Undo must revoke an immediately learned correction");
            Require(memory.Observe("hello", false, "руддщ", "known") == 1 && !memory.TryGet("hello", false, out target, out russian), "Known words must still need two independent corrections");
            Require(memory.Observe("b", false, "и", "short", "how is", true) == 1 && !memory.TryGet("b", false, out target, out russian, "how is"), "Fast learning must preserve short-word phrase confirmation");
            Require(EarlyCorrection.Allowed("цршызук", true, false, false, false) &&
                !EarlyCorrection.Allowed("пше", true, false, true, false) &&
                !EarlyCorrection.Allowed("прив", true, false, true, false) &&
                !EarlyCorrection.Allowed("цршызук", true, false, null, false) &&
                !EarlyCorrection.Allowed("цршызук", true, false, false, true) &&
                !EarlyCorrection.Allowed("hello", true, true, false, false) &&
                !EarlyCorrection.Allowed("cvjnhb", false, false, false, false) &&
                !EarlyCorrection.Allowed("1ю2", true, false, false, false), "Early correction must require learned vocabulary and a negative prefix check");
            var frame = new LearningFrame { Field = "fixture", Text = "zxqv", Start = 4 };
            Require(EarlyCorrection.SameWord(frame, frame.Copy(), "zxqv"), "Unchanged whole-word caret fixture must match");
            LearningFrame moved = frame.Copy(); moved.Field = "password";
            Require(!EarlyCorrection.SameWord(frame, moved, "zxqv"), "A different input field must invalidate early correction");
            moved = frame.Copy(); moved.Text += "suffix";
            Require(!EarlyCorrection.SameWord(frame, moved, "zxqv") && !EarlyCorrection.SameWord(moved, moved.Copy(), "zxqv"), "Changed text and partial words must invalidate early correction");
            var keys = new[] { new KeyStroke { vk = 90, character = 'z', language = 0x0409 }, new KeyStroke { vk = 88, character = 'x', language = 0x0409 } };
            var record = new UndoRecord { earlyKeys = keys };
            var buffer = new List<KeyStroke>();
            var recent = new StringBuilder("prefix zx");
            EarlyCorrection.RestoreWord(buffer, recent, record, "яч", "zx", (IntPtr)0x0419);
            Require(buffer.Count == 2 && buffer[0].character == 'я' && buffer[0].language == 0x0419 && recent.ToString() == "prefix яч" && keys[0].character == 'z', "Early conversion must update the buffer while preserving the original key snapshot");
            EarlyCorrection.RestoreWord(buffer, recent, record, "zx", "яч", (IntPtr)0x0409);
            Require(buffer.Count == 2 && buffer[1].character == 'x' && buffer[1].language == 0x0409 && recent.ToString() == "prefix zx", "Early undo must restore the unfinished word without inserting a space");
            Console.WriteLine("Adaptive learning: immediate rules, undo, short-word context and early correction guards PASS");
        }
        internal static int Completions() {
            try {
                string[] words = { "пше", "прив", "цршызук", "hel", "cvjnhb" };
                bool[] expected = { true, true, false, true, false };
                for (int i = 0; i < words.Length; i++) {
                    bool? found = WordCompletions.HasPrefix(words[i], i < 3).GetAwaiter().GetResult();
                    if (!found.HasValue) found = WordCompletions.HasPrefix(words[i], i < 3).GetAwaiter().GetResult();
                    Require(found == expected[i], "System completion fixture " + i + " returned " + found);
                }
                Console.WriteLine("Windows RU/EN prefix completion fixtures PASS"); return 0;
            } catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        }
    }
}
