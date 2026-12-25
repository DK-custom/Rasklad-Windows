using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading.Tasks;

namespace RaskladWindows {
    static class RuntimeChecks {
        private static async Task CheckFirstContextQuery() {
            var query = new InputContextQuery();
            var stalled = new TaskCompletionSource<InputContext>();
            var elapsed = Stopwatch.StartNew();
            InputContext coldTimeout = await query.Wait(stalled.Task, false);
            if (!coldTimeout.Protected || coldTimeout.SkipReason != "skip.context_timeout" || elapsed.ElapsedMilliseconds > 3000)
                throw new Exception("A stalled first context must time out without permitting correction");
            var first = new InputContext { Protected = false };
            Task<InputContext> cold = Task.Run(async delegate { await Task.Delay(450); return first; });
            if (!Object.ReferenceEquals(await query.Wait(cold, false), first))
                throw new Exception("The first input context must survive a cold UI Automation start beyond 250 ms");
            var blocked = new TaskCompletionSource<InputContext>();
            elapsed.Restart();
            InputContext timeout = await query.Wait(blocked.Task, false);
            if (!timeout.Protected || timeout.SkipReason != "skip.context_timeout" || elapsed.ElapsedMilliseconds > 1000)
                throw new Exception("Later input context timeouts must remain protected");
            Task<InputContext> selection = Task.Run(async delegate { await Task.Delay(450); return first; });
            if (!Object.ReferenceEquals(await query.Wait(selection, true), first))
                throw new Exception("Manual selection queries must retain their longer timeout");
            var password = new InputContext { SkipReason = "skip.password" };
            if (!Object.ReferenceEquals(await query.Wait(Task.FromResult(password), false), password) || !password.Protected)
                throw new Exception("Password protection must survive context initialization");
            Console.WriteLine("Cold-start context, bounded timeout and password guard PASS");
        }
        internal static void Run(bool checkUiAutomation) {
            if (!TrayApp.StartsMidWord("xghbdtn", "ghbdtn") || !TrayApp.StartsMidWord("регулировки", "егулировки") ||
                !TrayApp.StartsMidWord("xghbdt", "ghbdtn") || TrayApp.StartsMidWord("x ghbdtn", "ghbdtn") ||
                TrayApp.StartsMidWord("ghbdtn", "ghbdtn") || TrayApp.StartsMidWord("рghbdtn", "ghbdtn") ||
                TrayApp.StartsMidWord("unrelated", "ghbdtn") || TrayApp.StartsMidWord(null, "ghbdtn"))
                throw new Exception("Automatic word fragment boundary regression");
            CheckFirstContextQuery().GetAwaiter().GetResult();
            ManualLearning.Check();
            PersonalWordsChecks.Run();
            AdaptiveLearningChecks.Run();
            var timing = new HookTiming();
            timing.Record(Stopwatch.Frequency / 100);
            timing.Record(Stopwatch.Frequency / 10);
            HookTimingSample sample = timing.Take();
            if (sample.Events != 2 || sample.Slow != 1 || sample.MaxMilliseconds < 99 || sample.MaxMilliseconds > 101 || timing.Take().Events != 0)
                throw new Exception("Keyboard callback timing must aggregate and reset without carrying older samples");
            string[] protectedForms = { "кейсы", "пайплайны", "tokens", "boxes", "коммиты", "промпты", "эмбединги" };
            string[] unsafeSuggestions = { "кексы", "пайплайна", "token", "box", "кометы", "промыты", "эмбеддинг" };
            for (int i = 0; i < protectedForms.Length; i++)
                if (TrayApp.TypoCorrection(protectedForms[i], unsafeSuggestions[i]) != null)
                    throw new Exception("Unfamiliar word/form must be preserved: " + protectedForms[i]);
            if (TrayApp.SelectTypoCorrection("промпты", true, delegate(string word) { return word == "промыты" || word == "пропиты"; },
                new[] { "промыты", "пропиты" }) != null) throw new Exception("Unsafe primary suggestion must stop fallback guessing");
            string[] typoFrom = { "превет", "првиет", "прмвет", "приве", "helo", "becuase", "нормлаьно", "helloo", "Првиет", "becaus", "кто-нибуть" };
            string[] typoTo = { "привет", "привет", "привет", "привет", "help", "because", "нормально", "hello", "Привет", "because", "кто-нибудь" };
            for (int i = 0; i < typoFrom.Length; i++)
                if (TrayApp.TypoCorrection(typoFrom[i], typoTo[i]) != typoTo[i]) throw new Exception("Real typo stopped correcting: " + typoFrom[i]);
            if (!CorrectionPolicy.SetPhrase("Так как", true) || !CorrectionPolicy.SetPhrase("in the", false) ||
                CorrectionPolicy.SetPhrase("так как", false) || CorrectionPolicy.SetPhrase("word salad", false))
                throw new Exception("Set phrase language boundary regression");
            PendingWord currentChain = new PendingWord { converted = "наши", delimiterVk = Native.VK_SPACE, focus = (IntPtr)1, foreground = (IntPtr)2 };
            PendingWord[] chain = new PendingWord[6];
            for (int i = 0; i < chain.Length; i++) chain[i] = new PendingWord { converted = "как", delimiterVk = Native.VK_SPACE, focus = (IntPtr)1, foreground = (IntPtr)2 };
            if (TrayApp.PhraseChainLength(chain, currentChain) != 4) throw new Exception("Phrase chain must be bounded");
            chain[5].afterNumber = true;
            if (TrayApp.PhraseChainLength(chain, currentChain) != 0) throw new Exception("Numeric abbreviation must break chain");
            chain[5].afterNumber = false; chain[5].focus = (IntPtr)3;
            if (TrayApp.PhraseChainLength(chain, currentChain) != 0) throw new Exception("Different input field must break chain");
            chain[5].focus = (IntPtr)1; chain[5].suffix = ",";
            if (TrayApp.PhraseChainLength(chain, currentChain) != 0) throw new Exception("Punctuation must break chain");
            if (!TrayApp.ShortWordSwitchAllowed("b", false, false) ||
                !TrayApp.ShortWordSwitchAllowed("lkz", false, false) || TrayApp.ShortWordSwitchAllowed("B", false, false))
                throw new Exception("Russian short word inside English phrase regression");
            if (TrayApp.ShortDictionaryConversionAllowed("рф", "ha", true) ||
                TrayApp.ShortDictionaryConversionAllowed("мвд", "vdl", true) ||
                TrayApp.ShortDictionaryConversionAllowed("пгт", "gun", true) ||
                !TrayApp.ShortDictionaryConversionAllowed("фшк", "air", true) ||
                !TrayApp.ShortDictionaryConversionAllowed("руддщ", "hello", true))
                throw new Exception("Unlisted short acronym conversion regression");
            if (!TrayApp.ModelCode("ь6", "m6", true, null) || !TrayApp.ModelCode("ф4", "a4", true, null) ||
                !TrayApp.ModelCode("з4", "p4", true, false) || TrayApp.ModelCode("з4", "p4", true, null) ||
                TrayApp.ModelCode("в5", "d5", true, false) || TrayApp.ModelCode("x5", "ч5", false, true) ||
                TrayApp.ModelCode("ь6", "m7", true, false) || TrayApp.ModelCode("ь6", "6m", true, false) ||
                TrayApp.ModelCode("ь6!", "m6!", true, false) || TrayApp.ModelCode("ь", "m", true, false))
                throw new Exception("Model designation guards regression");
            foreach (string value in new[] { "шт", "ШТ", "рук", "ру", "руб", "упак", "компл", "табл", "разд", "кг", "мл", "мВт", "чел", "экз", "тз" })
                if (!TrayApp.IsTableAbbreviation(value) || !TrayApp.PreserveTableAbbreviation(value, null, false, true) ||
                    !TrayApp.PreserveTableAbbreviation(value, false, true, true) ||
                    !TrayApp.PreserveTableAbbreviation(value, false, false, false) ||
                    TrayApp.PreserveTableAbbreviation(value, false, false, true))
                    throw new Exception("Tabular abbreviation protection regression: " + value);
            if (TrayApp.IsTableAbbreviation("привет") || TrayApp.IsTableAbbreviation("цу") || TrayApp.IsTableAbbreviation("helllo"))
                throw new Exception("Abbreviation rules must not swallow ordinary words");
            if (!TrayApp.NumberBeforeWord("5 шт ", 2) || !TrayApp.NumberBeforeWord("5шт ", 2) ||
                !TrayApp.NumberBeforeWord("12,5\u00a0кг ", 2) || !TrayApp.NumberBeforeWord("1\u202f000 руб ", 3) ||
                TrayApp.NumberBeforeWord("hello шт ", 2) || TrayApp.NumberBeforeWord("шт ", 2) ||
                TrayApp.NumberBeforeWord("5\nшт ", 2) || TrayApp.NumberBeforeWord("5\tшт ", 2))
                throw new Exception("Abbreviation numeric context boundary regression");
            if (TrayApp.ShortWordSwitchAllowed("шт", true, null) ||
                TrayApp.ShortWordSwitchAllowed("рук", true, null) ||
                TrayApp.ShortWordSwitchAllowed("цу", true, true) ||
                !TrayApp.ShortWordSwitchAllowed("шт", true, false) ||
                !TrayApp.ShortWordSwitchAllowed("цу", true, null) ||
                !TrayApp.ShortWordSwitchAllowed("e", false, true) ||
                TrayApp.PhraseLanguageAfter(true, true).HasValue ||
                TrayApp.PhraseLanguageAfter(false, false) != false)
                throw new Exception("Short-word phrase context regression");
            string[] compoundInput = { "кто-нибуть", "well-knwon", "don'tt", "don’tt", "'helllo'", "(well-knwon)!", "helllo-", "WELL-KNWON", "hello—wrld", "foo/bar", "foo--bar", "abc123" };
            string[] compoundSuggestion = { "кто-нибудь", "well-known", "don't", "don't", "hello", "well-known", "hello", "well-known", "hello-world", "foo-bar", "foo-bar", "abc" };
            string[] compoundExpected = { "кто-нибудь", "well-known", "don't", "don’t", "'hello'", "(well-known)!", "hello-", null, null, null, null, null };
            for (int i = 0; i < compoundInput.Length; i++)
                if (TrayApp.TypoCorrection(compoundInput[i], compoundSuggestion[i]) != compoundExpected[i])
                    throw new Exception("Compound spelling/punctuation regression " + i);
            if (checkUiAutomation) CodeCaret.CheckInterop();
            if (!CodeCaret.CodeRoleForTest("code") || CodeCaret.CodeRoleForTest("textbox") || CodeCaret.CodeRoleForTest("code-editor"))
                throw new Exception("Code semantic role recognition failed");
            if (TrayApp.InsideMarkdownCodeForTest("`ghbdtn rfr ltkf ghbdtn", "`ghbdtn rfr ltkf` ghbdtn "))
                throw new Exception("Closed inline code must release ordinary text");
            if (!TrayApp.ClosedInlineCodeForTest("`ghbdtn rfr ltkf` ghbdtn ") ||
                TrayApp.ClosedInlineCodeForTest("`ghbdtn") || TrayApp.ClosedInlineCodeForTest("ghbdtn") ||
                TrayApp.ClosedInlineCodeForTest("``` `ghbdtn` ") ||
                !TrayApp.InsideMarkdownCodeForTest("``` block", "`ghbdtn` text"))
                throw new Exception("Inline closing must preserve real fenced blocks");
            if (!TrayApp.InsideMarkdownCodeForTest("code", "``` code") ||
                TrayApp.InsideMarkdownCodeForTest("", "``` old") ||
                TrayApp.InsideMarkdownCodeForTest("new message", "``` old") ||
                !TrayApp.InsideMarkdownCodeForTest(null, "``` code") ||
                !TrayApp.InsideMarkdownCodeForTest("```\ncode", "") ||
                TrayApp.InsideMarkdownCodeForTest("```\ncode\n```\ntext", "") ||
                !TrayApp.InsideMarkdownCodeForTest("let x = 1", "```\nlet x = 1 ") ||
                TrayApp.InsideMarkdownCodeForTest("new text", "```\nlet x = 1 ") ||
                !TrayApp.CodeMarkerForTest("monaco-editor", true) || TrayApp.CodeMarkerForTest("code-block", true) ||
                !TrayApp.CodeMarkerForTest("code-block", false) || TrayApp.CodeMarkerForTest("editor", false))
                throw new Exception("Rich code block protection failed");
            AppBranding.Check();
            using (Bitmap normal = AppBranding.TrayIcon.ToBitmap())
            using (Bitmap available = AppBranding.UpdateTrayIcon.ToBitmap()) {
                int changed = 0;
                if (normal.Size != available.Size) throw new Exception("Update indicator resized tray icon");
                for (int y = 0; y < normal.Height; y++) for (int x = 0; x < normal.Width; x++)
                    if (normal.GetPixel(x, y) != available.GetPixel(x, y)) changed++;
                if (changed < 4) throw new Exception("Update tray indicator is missing");
                available.Save(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "update-tray-preview.png"));
            }
            UndoLearning memory = new UndoLearning();
            if (memory.Observe("en:helllo", "hello") ||
                memory.Observe("ru:helllo", "hello") ||
                memory.Observe("en:helllo", "help") ||
                !memory.Observe("en:HELLLO", "HELLO"))
                throw new Exception("Learning must require two identical corrections, independently per language.");
            if (!InputAccess.LevelsAllow(0x2000, 0x2000) ||
                !InputAccess.LevelsAllow(0x3000, 0x2000) ||
                InputAccess.LevelsAllow(0x2000, 0x3000) ||
                InputAccess.LevelsAllow(-1, 0x2000) || InputAccess.LevelsAllow(0x2000, -1))
                throw new Exception("Integrity boundary failed.");
            int level = InputAccess.ReadLevel((uint)Process.GetCurrentProcess().Id);
            if (level < 0 || !InputAccess.LevelsAllow(level, level) || InputAccess.ReadLevel(0) >= 0)
                throw new Exception("Native token query failed.");
            if (HintPosition.Visible(new Rectangle(0, 0, 10, 0)))
                throw new Exception("Empty caret rectangles must be ignored.");
            Console.WriteLine("runtime checks: learning and integrity PASS; self integrity=" + level);
        }
    }
}
