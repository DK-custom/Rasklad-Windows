using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RaskladWindows {
    static class CorrectionKeyChecks {
        private static void Set(TrayApp app, string name, object value) {
            typeof(TrayApp).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(app, value);
        }
        private static void Send(params int[] codes) {
            Native.Input[] keys = new Native.Input[codes.Length];
            for (int i = 0; i < codes.Length; i++) {
                keys[i].type = 1; keys[i].data.key.vk = (ushort)Math.Abs(codes[i]);
                if (Math.Abs(codes[i]) == 163 || Math.Abs(codes[i]) == 165) keys[i].data.key.flags = 1;
                if (codes[i] < 0) keys[i].data.key.flags |= Native.KEYEVENTF_KEYUP;
            }
            if (Native.SendInput((uint)keys.Length, keys, Marshal.SizeOf(typeof(Native.Input))) != keys.Length)
                throw new Exception("Input injection failed");
        }
        private static void Check(bool value, string label) {
            Console.WriteLine(label + ": " + value); if (!value) throw new Exception(label);
        }
        private static async Task Focus(Form form, TextBox box) {
            uint previous = Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), IntPtr.Zero), current = Native.GetCurrentThreadId();
            bool attached = previous != current && previous != 0 && Native.AttachThreadInput(current, previous, true);
            Native.ShowWindow(form.Handle, 9); form.Activate(); Native.SetForegroundWindow(form.Handle); form.ActiveControl = box; box.Select(); box.Focus();
            if (attached) Native.AttachThreadInput(current, previous, false);
            await Task.Delay(150); Check(box.Focused && Native.GetForegroundWindow() == form.Handle, "fixture focus");
        }
        private static async Task TypeCodeFixture(Form form, string text, bool russian = false) {
            IntPtr layout = Native.LoadKeyboardLayout(russian ? "00000419" : "00000409", 0), ignored;
            Native.SendMessageTimeout(form.Handle, Native.WM_INPUTLANGCHANGEREQUEST, IntPtr.Zero, layout, 2, 150, out ignored);
            foreach (char c in text) {
                if (Native.GetForegroundWindow() != form.Handle || !form.ContainsFocus)
                    throw new Exception("Fixture lost focus during typing");
                short mapped = Native.VkKeyScanEx(c, layout);
                if (mapped == -1 || (mapped & 0x600) != 0) throw new Exception("Unmappable fixture character");
                int vk = mapped & 0xff;
                if ((mapped & 0x100) != 0) Send(160);
                Send(vk, -vk); await Task.Delay(30);
                if ((mapped & 0x100) != 0) Send(-160);
            }
            await Task.Delay(600);
        }
        private static void ClickRevision(TrayApp app) {
            typeof(TrayApp).GetMethod("MouseHook", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(app,
                new object[] { 0, (IntPtr)Native.WM_LBUTTONDOWN, IntPtr.Zero });
        }

        private static async Task CheckDelayedInput(TrayApp app, Form form, TextBox box, TextBox other) {
            Set(app, "autoEnabled", true); Set(app, "typoEnabled", true);
            foreach (string scenario in new[] { "same", "other", "changed", "punctuation" }) {
                await Focus(form, box); box.Clear(); other.Text = "fresh"; app.ResetContextForTest();
                bool punctuation = scenario == "punctuation";
                await TypeCodeFixture(form, punctuation ? "word " : "ghbdtn");
                var gate = new TaskCompletionSource<bool>();
                app.DelayedInputGateForTest = gate.Task;
                try {
                    Send(punctuation ? 188 : 32, punctuation ? -188 : -32);
                    await Task.Delay(120);
                    Check(Native.GetForegroundWindow() == form.Handle && box.Focused, "fixture owns delayed key");
                    if (scenario == "same" || scenario == "other") { Send(88, -88); await Task.Delay(40); }
                    ClickRevision(app);
                    if (scenario == "other") {
                        await Focus(form, other); other.SelectionStart = other.TextLength;
                        Send(89, -89); await Task.Delay(120);
                        Check(other.Text == "freshy", "typing after focus moves bypasses the old queue");
                    } else if (scenario == "changed") {
                        box.Text = "changed"; box.SelectionStart = 2;
                    } else box.SelectionStart = 0;
                } finally {
                    app.DelayedInputGateForTest = null;
                    gate.TrySetResult(true);
                }
                await Task.Delay(400);
                if (scenario == "same") Check(box.Text == "ghbdtn " && box.SelectionStart == 0,
                    "recover space at the original position and preserve relocated caret");
                if (scenario == "other") Check(box.Text == "ghbdtn" && other.Text == "freshy", "old queue never reaches the new field");
                if (scenario == "changed") Check(box.Text == "changed" && box.SelectionStart == 2, "do not restore into changed text");
                if (punctuation) Check(box.Text == "word ," && box.SelectionStart == 0,
                    "recover the original punctuation without autocorrecting at the relocated caret");
            }
            HookTimingSample timing = app.KeyboardTimingForTest;
            Check(timing.Events > 0, "typing scenarios recorded keyboard timings");
            Console.WriteLine("Typing fixture timing: events=" + timing.Events + " slow50ms=" + timing.Slow + " max_ms=" + timing.MaxMilliseconds);
        }

        private static async Task CheckWordFragments(TrayApp app, Form form, TextBox box) {
            Set(app, "autoEnabled", true);
            await TypeCodeFixture(form, "ghbdtn ");
            Check(box.Text == "привет ", "complete word still converts");
            bool allPreserved = true;
            foreach (string action in new[] { "click", "arrow", "escape" }) {
                box.Clear(); app.ResetContextForTest();
                await TypeCodeFixture(form, action == "escape" ? "x" : "xz");
                if (action == "click") { ClickRevision(app); box.Select(1, 0); }
                else if (action == "arrow") Send(37, -37);
                else Send(27, -27);
                await Task.Delay(60);
                Check(box.SelectionStart == 1, "caret after " + action);
                await TypeCodeFixture(form, "ghbdtn ");
                bool unchanged = box.Text == (action == "escape" ? "xghbdtn " : "xghbdtn z");
                Console.WriteLine("fragment after " + action + ": " + (unchanged ? "preserved" : box.Text));
                allPreserved &= unchanged;
            }
            Check(allPreserved, "automatic correction must preserve word fragments");
            Set(app, "typoEnabled", true);
            box.Clear(); app.ResetContextForTest();
            await TypeCodeFixture(form, "helllo ");
            Check(box.Text == "hello ", "complete typo still corrects");
            box.Clear(); app.ResetContextForTest();
            await TypeCodeFixture(form, "x");
            Send(27, -27); await Task.Delay(60);
            await TypeCodeFixture(form, "helllo ");
            Check(box.Text == "xhelllo ", "spelling must preserve word fragments");
        }

        internal static int Run(bool typoOnly = false, bool compoundOnly = false, bool shortOnly = false, bool abbreviationOnly = false, bool parityOnly = false, bool decemberOnly = false, bool learningOnly = false, bool inputQueueOnly = false, bool fragmentsOnly = false) {
            Program.TestMode = true; Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            TrayApp app = new TrayApp(); Set(app, "autoEnabled", false); Set(app, "typoEnabled", false);
            int result = 0;
            using (Form form = new Form { Text = "Rasklad correction key test", Size = new Size(500, 160) })
            using (TextBox box = new TextBox { Dock = DockStyle.Top })
            using (TextBox password = new TextBox { Dock = DockStyle.Bottom, UseSystemPasswordChar = true }) {
                if (learningOnly || inputQueueOnly || fragmentsOnly) form.TopMost = true;
                form.Controls.Add(box); form.Controls.Add(password);
                form.Shown += async delegate {
                    try {
                        uint previous = Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), IntPtr.Zero), current = Native.GetCurrentThreadId();
                        bool attached = previous != current && previous != 0 && Native.AttachThreadInput(current, previous, true);
                        Native.SetForegroundWindow(form.Handle); box.Focus();
                        if (attached) Native.AttachThreadInput(current, previous, false);
                        await Task.Delay(150);
                        if (!box.Focused) await Focus(form, box);
                        Check(box.Focused, "fixture focus");
                        if (fragmentsOnly) { await CheckWordFragments(app, form, box); return; }
                        if (inputQueueOnly) {
                            using (var other = new TextBox { Dock = DockStyle.Fill }) {
                                form.Controls.Add(other); other.BringToFront();
                                await CheckDelayedInput(app, form, box, other);
                            }
                            return;
                        }
                        if (typoOnly) {
                            InputContext typoReady = await TrayApp.GetInputContextAsync();
                            if (typoReady.Protected && typoReady.SkipReason == "skip.context_timeout") {
                                await Task.Delay(500); typoReady = await TrayApp.GetInputContextAsync();
                            }
                            Check(!typoReady.Protected, "typo fixture context ready");
                        }
                        if (shortOnly || abbreviationOnly || parityOnly || decemberOnly || learningOnly) {
                            Set(app, "autoEnabled", true);
                            await Focus(form, box);
                            MethodInfo query = typeof(TrayApp).GetMethod("GetInputContextAsync", BindingFlags.Static | BindingFlags.NonPublic);
                            InputContext context = await (Task<InputContext>)query.Invoke(null, new object[] { false });
                            if (context.Protected && context.SkipReason == "skip.context_timeout") {
                                await Task.Delay(500); context = await (Task<InputContext>)query.Invoke(null, new object[] { false });
                            }
                            Check(!context.Protected, "short phrase context ready");
                            if (learningOnly) {
                                Set(app, "autoEnabled", false); Set(app, "typoEnabled", false);
                                ManualLearning learning = (ManualLearning)typeof(TrayApp).GetField("manualLearning", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(app);
                                await Focus(form, box); box.Clear(); app.ResetContextForTest();
                                await TypeCodeFixture(form, "zxqv "); Send(19, -19); await Task.Delay(650);
                                Check(box.Text == "ячйм " && learning.CountForTest("zxqv", false) == 2, "manual first unknown word creates a rule");
                                Send(19, -19); await Task.Delay(600);
                                Check(box.Text == "zxqv " && learning.CountForTest("zxqv", false) == 0, "manual undo revokes observation");
                                Send(19, -19); await Task.Delay(600);
                                Check(learning.CountForTest("zxqv", false) == 0, "manual redo does not teach");
                                for (int n = 1; n <= 2; n++) {
                                    await Focus(form, box); box.Clear(); app.ResetContextForTest(); await TypeCodeFixture(form, "zxqv ");
                                    Send(19, -19); await Task.Delay(650);
                                    Check(box.Text == "ячйм " && learning.CountForTest("zxqv", false) == 2, "independent manual replacement " + n);
                                }
                                for (int j = 0; j < 5; j++) { Send(8, -8); await Task.Delay(35); }
                                await Task.Delay(700); await TypeCodeFixture(form, "zzvq ");
                                Check(learning.CountForTest("ячйм", true) == 2 && learning.CountForTest("zxqv", false) == 2,
                                    "typing after manual conversion learns actual whole source word");
                                Set(app, "autoEnabled", true); await Focus(form, box); box.Clear(); app.ResetContextForTest();
                                await TypeCodeFixture(form, "zxqv "); Check(box.Text == "ячйм ", "learned layout rule applied automatically");
                                Set(app, "autoEnabled", false);
                                for (int n = 1; n <= 2; n++) {
                                    await Focus(form, box); box.Clear(); app.ResetContextForTest(); await TypeCodeFixture(form, "left pqzz right ");
                                    box.Select(5, 4); Send(19, -19); await Task.Delay(650);
                                    Check(box.Text == "left зйяя right " && learning.CountForTest("pqzz", false) == 2, "whole selection learning " + n);
                                }
                                await Focus(form, box); box.Clear(); app.ResetContextForTest(); await TypeCodeFixture(form, "zxqvzzz ");
                                box.Select(1, 2); Send(19, -19); await Task.Delay(650);
                                Check(learning.CountForTest("xq", false, "z") == 0, "partial selection ignored");
                                for (int n = 1; n <= 2; n++) {
                                    await Focus(form, box); box.Clear(); app.ResetContextForTest(); await TypeCodeFixture(form, "alpha qz ");
                                    Send(19, -19); await Task.Delay(650);
                                    Check(learning.CountForTest("qz", false, "alpha") == n && learning.CountForTest("qz", false) == 0, "short word learns only in phrase " + n);
                                }
                                Set(app, "autoEnabled", true);
                                await Focus(form, box); box.Clear(); app.ResetContextForTest(); await TypeCodeFixture(form, "alpha qz ");
                                Check(box.Text == "alpha йя ", "short rule matching phrase applied");
                                await Focus(form, box); box.Clear(); app.ResetContextForTest(); await TypeCodeFixture(form, "beta qz ");
                                Check(box.Text == "beta qz ", "short rule different phrase preserved");
                                await Focus(form, box); box.Clear(); app.ResetContextForTest(); await TypeCodeFixture(form, "qz ");
                                Check(box.Text == "qz ", "isolated short word preserved");
                                await Focus(form, box); box.Clear(); app.ResetContextForTest(); await TypeCodeFixture(form, "alpha QZ ");
                                Check(box.Text == "alpha QZ ", "lowercase short rule does not change capital abbreviation");
                                Set(app, "autoEnabled", false);
                                for (int n = 1; n <= 2; n++) {
                                    await Focus(form, box); box.Text = "book"; box.Select(0, 0); app.ResetContextForTest();
                                    await TypeCodeFixture(form, "an ");
                                    for (int j = 0; j < 3; j++) { Send(8, -8); await Task.Delay(35); }
                                    await Task.Delay(200);
                                    await TypeCodeFixture(form, "a ");
                                    Check(box.Text == "a book" && learning.CountForTest("an", false, "|book") == n, "article retyping learns following word " + n);
                                }
                                Set(app, "typoEnabled", true);
                                await Focus(form, box); box.Clear(); app.ResetContextForTest(); await TypeCodeFixture(form, "an ");
                                Check(box.Text == "an ", "article waits for following word");
                                await TypeCodeFixture(form, "book ");
                                Check(box.Text == "a book ", "sentence-initial article fixed after following word");
                                learning.Observe("an", false, "a", "other-phrase-1", "|desk");
                                learning.Observe("an", false, "a", "other-phrase-2", "|desk");
                                Send(19, -19); await Task.Delay(600);
                                Check(box.Text == "an book " && learning.CountForTest("an", false, "|book") == 1 &&
                                    learning.CountForTest("an", false, "|desk") == 2, "article undo weakens just the matched phrase");
                                Send(19, -19); await Task.Delay(600);
                                Check(box.Text == "a book " && learning.CountForTest("an", false, "|book") == 1, "redo does not change learning");
                                await Focus(form, box); box.Clear(); app.ResetContextForTest(); await TypeCodeFixture(form, "an book ");
                                Check(box.Text == "an book ", "weakened article rule no longer applies");
                                await Focus(form, box); box.Clear(); app.ResetContextForTest(); await TypeCodeFixture(form, "an apple ");
                                Check(box.Text == "an apple ", "other following word leaves article untouched");
                                await Focus(form, box); box.Clear(); app.ResetContextForTest(); await TypeCodeFixture(form, "an. book ");
                                Check(box.Text == "an. book ", "article rule does not cross punctuation");
                                Set(app, "typoEnabled", false);
                                await Focus(form, box); box.Clear(); app.ResetContextForTest(); await TypeCodeFixture(form, "gvzz ");
                                box.Select(0, 4); Send(19, -19); await Task.Delay(650);
                                Check(learning.CountForTest("gvzz", false) == 2, "selected complete unknown word creates a rule");
                                await TypeCodeFixture(form, "x ");
                                Check(learning.CountForTest("gvzz", false) == 0, "continuing selected word revokes unfinished observation");
                                await Focus(form, box); box.Clear(); app.ResetContextForTest(); await TypeCodeFixture(form, "lmqv");
                                Send(19, -19); await Task.Delay(650);
                                Check(learning.CountForTest("lmqv", false) == 0, "unfinished manual word waits for delimiter");
                                await TypeCodeFixture(form, "x ");
                                Check(learning.CountForTest("lmqv", false) == 0, "unfinished word continuation cannot teach fragment");
                                for (int n = 1; n <= 2; n++) {
                                    await Focus(form, box); box.Clear(); app.ResetContextForTest(); await TypeCodeFixture(form, "lmqv");
                                    Send(19, -19); await Task.Delay(650); await TypeCodeFixture(form, " ");
                                    Check(learning.CountForTest("lmqv", false) == 2, "manual word completion confirms rule " + n + " actual=" + box.Text);
                                }
                                Send(19, -19); await Task.Delay(600);
                                Check(box.Text == "lmqv " && learning.CountForTest("lmqv", false) == 2, "undo of duplicate correction preserves the earlier rule");
                                for (int n = 1; n <= 2; n++) {
                                    await Focus(form, box); box.Clear(); app.ResetContextForTest(); await TypeCodeFixture(form, "zzqx ");
                                    TypedWordEdit tracker = (TypedWordEdit)typeof(TrayApp).GetField("typedWordEdit", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(app);
                                    Check(tracker.Active, "typed source baseline ready");
                                    for (int j = 0; j < 5; j++) { Send(8, -8); await Task.Delay(35); }
                                    await Task.Delay(700); Check(box.Text == "", "whole source word deleted");
                                    Check(tracker.DeletedForTest, "whole deletion verified by field snapshot");
                                    await TypeCodeFixture(form, "zzqz ");
                                    Check(learning.CountForTest("zzqx", false) == 2, "whole word retyping creates a rule " + n);
                                }
                                Send(162, 90, -90, -162); await Task.Delay(500);
                                Check(learning.CountForTest("zzqx", false) == 2, "native undo preserves the earlier confirmed rule");
                                await Focus(form, box); box.Clear(); app.ResetContextForTest(); await TypeCodeFixture(form, "zzqx ");
                                for (int j = 0; j < 5; j++) { Send(8, -8); await Task.Delay(35); }
                                await Task.Delay(700); await TypeCodeFixture(form, "zzqz ");
                                Check(learning.CountForTest("zzqx", false) == 2, "fresh typed observation restores rule");
                                Set(app, "typoEnabled", true); await Focus(form, box); box.Clear(); app.ResetContextForTest();
                                await TypeCodeFixture(form, "zzqx "); Check(box.Text == "zzqz ", "learned spelling rule applied automatically");
                                Set(app, "typoEnabled", false);
                                await Focus(form, box); box.Clear(); app.ResetContextForTest(); await TypeCodeFixture(form, "kqzz ");
                                for (int j = 0; j < 3; j++) { Send(8, -8); await Task.Delay(35); }
                                await Task.Delay(700); await TypeCodeFixture(form, "wx ");
                                Check(learning.CountForTest("kqzz", false) == 0 && learning.CountForTest("wx", false) == 0, "partial deletion and suffix edit ignored");
                                Set(app, "autoEnabled", true); await Focus(form, box); app.ResetContextForTest(); box.Text = "prefix"; box.SelectionStart = box.TextLength;
                                await TypeCodeFixture(form, "zxqv "); Check(box.Text == "prefixzxqv ", "learned rule cannot replace token suffix");
                                await Focus(form, box); box.Clear(); app.ResetContextForTest(); await TypeCodeFixture(form, "`zxqv` ");
                                Check(box.Text == "`zxqv` ", "learned rule code guard");
                                await Focus(form, password); password.Clear(); app.ResetContextForTest(); await TypeCodeFixture(form, "zxqv ");
                                Check(password.Text == "zxqv ", "learned rule password guard");
                                return;
                            }
                            if (decemberOnly) {
                                Set(app, "typoEnabled", true);
                                await Focus(form, box); app.ResetContextForTest(); box.Text = "ghbdtn"; box.SelectionStart = 0;
                                int currentRevision = (int)typeof(TrayApp).GetField("editingRevision", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(app);
                                Set(app, "pending", new PendingWord { original = "ghbdtn", sourceCheck = "ghbdtn", converted = "привет", targetCheck = "привет", suffix = "",
                                    foreground = form.Handle, focus = box.Handle, delimiterVk = Native.VK_SPACE, delimiter = ' ', revision = currentRevision - 1 });
                                typeof(TrayApp).GetMethod("ProcessPending", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(app, null);
                                await Task.Delay(600);
                                Check(box.Text == "ghbdtn", "stale caret revision does not replace text or insert delimiter");
                                string[] decemberInput = { "apple b google", "plan B", "vitamin D", "hello lkz", "hello yt", "nfr rfr yfib", "nfr rfr", "шт еру", "кейсы", "пайплайны", "коммиты", "промпты", "првиет", "helllo" };
                                string[] decemberExpected = { "apple и google", "plan B", "vitamin D", "hello для", "hello не", "так как наши", "так как", "in the", "кейсы", "пайплайны", "коммиты", "промпты", "привет", "hello" };
                                for (int i = 0; i < decemberInput.Length; i++) {
                                    await Focus(form, box); box.Clear(); app.ResetContextForTest();
                                    await TypeCodeFixture(form, decemberInput[i] + " ", i >= 7 && i <= 12);
                                    Check(box.Text == decemberExpected[i] + " ", "December real decemberInput " + i + " actual=" + box.Text);
                                }
                                await Focus(form, box); app.ResetContextForTest(); box.Text = "nfr rfr "; box.SelectionStart = box.TextLength;
                                var stored = (System.Collections.Generic.List<PendingWord>)typeof(TrayApp).GetField("ambiguousPrevious", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(app);
                                foreach (string pair in new[] { "nfr:так", "rfr:как" }) {
                                    string[] p = pair.Split(':');
                                    stored.Add(new PendingWord { original = p[0], sourceCheck = p[0], converted = p[1], suffix = "",
                                        foreground = form.Handle, focus = box.Handle, delimiterVk = Native.VK_SPACE });
                                }
                                await TypeCodeFixture(form, "yfib ");
                                Check(box.Text == "так как наши ", "whole ambiguous chain conversion");
                                Send(19, -19); await Task.Delay(600);
                                Check(box.Text == "nfr rfr yfib ", "whole ambiguous chain undo");
                                await Focus(form, password); password.Clear(); app.ResetContextForTest();
                                await TypeCodeFixture(form, "nfr rfr yfib ");
                                Check(password.Text == "nfr rfr yfib ", "December password guard");
                                return;
                            }
                            if (parityOnly) {
                                Set(app, "typoEnabled", true);
                                string[] parityInput = { "ь6", "ф4", "в5", "x5", "i7", "фшк", "фшк ь6", "cegth,", "ghbdtn.", "uhb,", "j,", "yt,", "hello,", "hi,", "руддщ,", "руддщ.", "cegth!", "ghbdtn?", "gjlrk.xbk", "hello-world", "well-knwon", "рф", "мвд", "пгт" };
                                string[] parityExpected = { "m6", "a4", "в5", "x5", "i7", "air", "air m6", "супер,", "привет.", "гриб", "об", "не,", "hello,", "hi,", "hello,", "hello.", "супер!", "привет?", "подключил", "hello-world", "well-known", "рф", "мвд", "пгт" };
                                for (int i = 0; i < parityInput.Length; i++) {
                                    await Focus(form, box); box.Clear(); app.ResetContextForTest();
                                    await TypeCodeFixture(form, parityInput[i] + " ", i < 3 || i == 5 || i == 6 || i == 14 || i == 15 || i >= 21);
                                    Check(box.Text == parityExpected[i] + " ", "macOS parity input " + i + " actual=" + box.Text);
                                    if (i == 0 || i == 7) {
                                        Send(19, -19); await Task.Delay(600);
                                        Check(box.Text == parityInput[i] + " ", "model/punctuation undo " + i);
                                    }
                                }
                                await Focus(form, box); box.Clear(); app.ResetContextForTest();
                                await TypeCodeFixture(form, "hello "); await TypeCodeFixture(form, "з4 ", true);
                                Check(box.Text == "hello p4 ", "model English phrase context");
                                await Focus(form, box); box.Clear(); app.ResetContextForTest();
                                await TypeCodeFixture(form, "`"); await TypeCodeFixture(form, "фшк ь6", true); await TypeCodeFixture(form, "` ");
                                Check(box.Text == "`фшк ь6` ", "model code protection");
                                await Focus(form, password); password.Clear(); app.ResetContextForTest();
                                await TypeCodeFixture(form, "фшк ь6 ", true);
                                Check(password.Text == "фшк ь6 ", "model password protection");
                                return;
                            }
                            if (abbreviationOnly) {
                                Set(app, "typoEnabled", true);
                                string[] abbreviations = { "шт", "рук", "ру", "руб", "упак", "компл", "табл", "разд", "гр", "дм", "ящ", "пп", "уч", "кг", "чел", "экз", "мВт", "табл.", "руб.", "упак.", "ШТ", "5 шт", "12,5 кг", "5шт" };
                                for (int i = 0; i < abbreviations.Length; i++) {
                                    await Focus(form, box); box.Clear(); app.ResetContextForTest();
                                    await TypeCodeFixture(form, abbreviations[i] + " ", true);
                                    Check(box.Text == abbreviations[i] + " ", "abbreviation real input " + i + " actual=" + box.Text);
                                }
                                string[] englishInput = { "шт", "рук", "ру", "упак", "5 шт" };
                                string[] englishExpected = { "in", "her", "he", "упак", "5 шт" };
                                for (int i = 0; i < englishInput.Length; i++) {
                                    await Focus(form, box); box.Clear(); app.ResetContextForTest();
                                    await TypeCodeFixture(form, "hello ");
                                    await TypeCodeFixture(form, englishInput[i] + " ", true);
                                    Check(box.Text == "hello " + englishExpected[i] + " ", "abbreviation English context " + i + " actual=" + box.Text);
                                }
                                await Focus(form, box); box.Clear(); app.ResetContextForTest();
                                await TypeCodeFixture(form, "5 шт ерут ", true);
                                Check(box.Text == "5 шт then ", "number prevents retroactive pair conversion");
                                await Focus(form, box); box.Clear(); app.ResetContextForTest();
                                await TypeCodeFixture(form, "шт ", true);
                                Send(19, -19); await Task.Delay(600);
                                Check(box.Text == "in ", "protected abbreviation manual correction");
                                Send(19, -19); await Task.Delay(600);
                                Check(box.Text == "шт ", "protected abbreviation manual reversal");
                                await Focus(form, box); box.Clear(); app.ResetContextForTest();
                                Set(app, "autoEnabled", false);
                                await TypeCodeFixture(form, "упак ", true);
                                Check(box.Text == "упак ", "abbreviation protected with only typo correction enabled");
                                Set(app, "autoEnabled", true);
                                ReplacementRules rules = (ReplacementRules)typeof(TrayApp).GetField("replacementRules", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(app);
                                rules.Set("упак", true, "упаковка");
                                await Focus(form, box); box.Clear(); app.ResetContextForTest();
                                await TypeCodeFixture(form, "упак ", true);
                                Check(box.Text == "упаковка ", "explicit replacement rule takes priority");
                                rules.Remove("упак", true);
                                await Focus(form, box); box.Clear(); app.ResetContextForTest();
                                await TypeCodeFixture(form, "`");
                                await TypeCodeFixture(form, "шт ерут", true);
                                await TypeCodeFixture(form, "` ");
                                Check(box.Text == "`шт ерут` ", "abbreviation code guard");
                                await Focus(form, password); password.Clear(); app.ResetContextForTest();
                                await TypeCodeFixture(form, "шт ерут ", true);
                                Check(password.Text == "шт ерут ", "abbreviation password guard");
                                return;
                            }
                            string[] input = { "шт ", "рук ", "5 шт ", "купил шт ", "шт купил ", "шт ерут ", "шт еру ", "руку цу пщ ", "руку дай ", "цу ", "how is b " };
                            string[] phraseExpected = { "шт ", "рук ", "5 шт ", "купил шт ", "шт купил ", "in then ", "in the ", "here we go ", "руку дай ", "we ", "how is и " };
                            for (int i = 0; i < input.Length; i++) {
                                await Focus(form, box); box.Clear(); app.ResetContextForTest();
                                await TypeCodeFixture(form, input[i], i != input.Length - 1);
                                Check(box.Text == phraseExpected[i], "short phrase " + i + " actual=" + box.Text);
                                if (i == 5) {
                                    Send(19, -19); await Task.Delay(600);
                                    Check(box.Text == input[i], "contextual pair undo");
                                }
                                if (i == 10) {
                                    Send(19, -19); await Task.Delay(600);
                                    Check(box.Text == "how is b ", "immediate short word manual undo");
                                }
                            }
                            return;
                        }
                        if (compoundOnly) {
                            Set(app, "typoEnabled", true);
                            await Focus(form, box);
                            MethodInfo readContext = typeof(TrayApp).GetMethod("GetInputContextAsync", BindingFlags.Static | BindingFlags.NonPublic);
                            InputContext ready = await (Task<InputContext>)readContext.Invoke(null, new object[] { false });
                            if (ready.Protected && ready.SkipReason == "skip.context_timeout") {
                                await Task.Delay(500); // Cold UIA providers can initialize after the first bounded query.
                                ready = await (Task<InputContext>)readContext.Invoke(null, new object[] { false });
                            }
                            Check(!ready.Protected && Native.GetForegroundWindow() == form.Handle, "compound fixture context ready");
                            string[] input = { "кто-нибуть", "well-knwon", "don'tt", "'don'tt'", "helo-world", "hello-world", "can't", "кто-нибудь" };
                            string[] output = { "кто-нибудь", "well-known", "don't", "'don't'", "hello-world", "hello-world", "can't", "кто-нибудь" };
                            for (int i = 0; i < input.Length; i++) {
                                await Focus(form, box); app.ResetContextForTest(); box.Clear();
                                await TypeCodeFixture(form, input[i] + " ", i == 0 || i == 7);
                                Check(box.Text == output[i] + " ", "compound real input " + i);
                                if (i == 0) {
                                    Send(19, -19); await Task.Delay(500);
                                    Check(box.Text == input[i] + " ", "compound typo undo");
                                }
                            }
                            app.AddCustomWordForTest("helo-world", false);
                            await Focus(form, box); app.ResetContextForTest(); box.Clear();
                            await TypeCodeFixture(form, "helo-world ");
                            Check(box.Text == "helo-world ", "compound accepted spelling");
                            app.RemoveCustomWordForTest("helo-world", false);
                            await Focus(form, box); app.ResetContextForTest(); box.Text = "`"; box.SelectionStart = box.TextLength;
                            await TypeCodeFixture(form, "don'tt ");
                            Check(box.Text == "`don'tt ", "compound code protection");
                            await Focus(form, box); app.ResetContextForTest(); box.Text = "`code` "; box.SelectionStart = box.TextLength;
                            await TypeCodeFixture(form, "don'tt ");
                            Check(box.Text == "`code` don't ", "compound outside closed code");
                            Set(app, "typoEnabled", false);
                            await Focus(form, box); app.ResetContextForTest(); box.Clear();
                            await TypeCodeFixture(form, "well-knwon ");
                            Check(box.Text == "well-knwon ", "compound disabled typos");
                            Set(app, "typoEnabled", true);
                            await Focus(form, password); app.ResetContextForTest(); password.Clear();
                            await TypeCodeFixture(form, "don'tt ");
                            Check(password.Text == "don'tt ", "compound password protection");
                            Set(app, "autoEnabled", true);
                            await Focus(form, box); app.ResetContextForTest(); box.Clear();
                            await TypeCodeFixture(form, "ghbdtn-vbh ");
                            Check(box.Text == "привет-мир ", "compound layout conversion");
                            return;
                        }
                        if (typoOnly) {
                            Set(app, "typoEnabled", true);
                            string[] input = { "лючек", "крючек", "значек", "пучек", "скачек", "замочек", "мячек" };
                            string[] output = { "лючок", "крючок", "значок", "пучок", "скачек", "замочек", "мячик" };
                            for (int i = 0; i < input.Length; i++) {
                                await Focus(form, box); app.ResetContextForTest(); box.Clear();
                                await TypeCodeFixture(form, input[i] + " ", true);
                                Console.WriteLine("Russian fixture actual=" + box.Text);
                                Check(box.Text == output[i] + " ", "Russian typo input " + i);
                                if (i == 0) {
                                    Send(19, -19); await Task.Delay(500);
                                    Check(box.Text == input[i] + " ", "Russian typo undo");
                                }
                            }
                            app.AddCustomWordForTest("лючек", true);
                            await Focus(form, box); app.ResetContextForTest(); box.Clear();
                            await TypeCodeFixture(form, "лючек ", true);
                            Check(box.Text == "лючек ", "accepted spelling preserved");
                            app.RemoveCustomWordForTest("лючек", true);
                            Set(app, "typoEnabled", false);
                            await Focus(form, box); app.ResetContextForTest(); box.Clear();
                            await TypeCodeFixture(form, "лючек ", true);
                            Check(box.Text == "лючек ", "disabled typos preserved");
                            Set(app, "typoEnabled", true);
                            await Focus(form, password); app.ResetContextForTest(); password.Clear();
                            await TypeCodeFixture(form, "лючек ", true);
                            Check(password.Text == "лючек ", "Russian typo password protection");
                            return;
                        }
                        foreach (string suffix in new[] { "", " " }) {
                            await Focus(form, box); app.ResetContextForTest(); box.Clear();
                            await TypeCodeFixture(form, "gjlrk.xbk" + suffix);
                            Send(19, -19); await Task.Delay(500);
                            Check(box.Text == "подключил" + suffix, "internal dot manual whole word " + suffix.Length);
                            Send(19, -19); await Task.Delay(500);
                            Check(box.Text == "gjlrk.xbk" + suffix, "internal dot manual reverse " + suffix.Length);
                        }
                        Set(app, "autoEnabled", true);
                        string[] physical = { "gjlrk.xbk ", "k.,k. ", "ghbdtn. ", "hello. ", "example.com ", "12.34 " };
                        string[] expected = { "подключил ", "люблю ", "привет. ", "hello. ", "example.com ", "12.34 " };
                        for (int dotCase = 0; dotCase < physical.Length; dotCase++) {
                            await Focus(form, box); app.ResetContextForTest(); box.Clear();
                            await TypeCodeFixture(form, physical[dotCase]);
                            Check(box.Text == expected[dotCase], "internal dot auto/punctuation " + dotCase);
                        }
                        Set(app, "autoEnabled", false);
                        foreach (int vk in new[] { 19, 164, 165, 162, 163 }) {
                            await Focus(form, box); Set(app, "correctionKey", vk); app.ResetContextForTest(); box.Text = "ghbdtn"; box.SelectAll();
                            Send(vk, -vk); await Task.Delay(400); Check(box.Text == "привет", "selectable key " + vk);
                        }
                        Check(!TrayApp.ValidCorrectionKey(0) && TrayApp.ValidCorrectionKey(19) && TrayApp.ValidCorrectionKey(163) &&
                            !TrayApp.ValidCorrectionKey(17) && !TrayApp.ValidCorrectionKey(65) && !TrayApp.ValidCorrectionKey(-1), "settings key validation");
                        string settings = Path.Combine(Path.GetTempPath(), "Rasklad-keys-" + Guid.NewGuid().ToString("N") + ".txt");
                        FieldInfo pathField = typeof(TrayApp).GetField("settingsPath", BindingFlags.Instance | BindingFlags.NonPublic);
                        string originalPath = (string)pathField.GetValue(app);
                        try {
                            pathField.SetValue(app, settings); Set(app, "correctionKey", 163);
                            Program.TestMode = false;
                            typeof(TrayApp).GetMethod("SaveSettings", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(app, null);
                            Program.TestMode = true; Set(app, "correctionKey", 19);
                            typeof(TrayApp).GetMethod("LoadSettings", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(app, null);
                            Check((int)typeof(TrayApp).GetField("correctionKey", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(app) == 163, "settings round trip");
                            File.WriteAllText(settings, "correctionKey=65\ncorrectionKey=garbage\n");
                            typeof(TrayApp).GetMethod("LoadSettings", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(app, null);
                            Check((int)typeof(TrayApp).GetField("correctionKey", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(app) == 163, "invalid settings ignored");
                        } finally { Program.TestMode = true; pathField.SetValue(app, originalPath); if (File.Exists(settings)) File.Delete(settings); }
                        Set(app, "correctionKey", 163); // Right Ctrl
                        app.ResetContextForTest(); box.Text = "ghbdtn"; box.SelectAll();
                        Send(19, -19); await Task.Delay(200);
                        Check(box.Text == "ghbdtn", "unselected Pause does not correct");
                        Send(163, 118, -118, -163); await Task.Delay(200);
                        Check(box.Text == "ghbdtn", "Ctrl Right Ctrl retains application shortcut");
                        Send(160, 163, -163, -160); await Task.Delay(200);
                        Check(box.Text == "ghbdtn", "Shift Right Ctrl retains application shortcut");
                        for (int tap = 0; tap < 4; tap++) {
                            Send(163, -163); await Task.Delay(500);
                            Check(box.Text == (tap % 2 == 0 ? "привет" : "ghbdtn"), "selection repeat " + tap);
                        }
                        Send(163); await Task.Delay(500); Send(163); await Task.Delay(250);
                        Check(box.Text == "ghbdtn", "held Ctrl waits for release"); Send(-163); await Task.Delay(500); Check(box.Text == "привет", "released Ctrl corrects once");
                        for (int spaces = 0; spaces <= 1; spaces++) {
                            app.ResetContextForTest(); box.Clear();
                            IntPtr english = Native.LoadKeyboardLayout("00000409", 0), ignored;
                            Native.SendMessageTimeout(form.Handle, Native.WM_INPUTLANGCHANGEREQUEST, IntPtr.Zero, english, 2, 150, out ignored);
                            foreach (char c in "ghbdtn" + (spaces == 1 ? " " : "")) { int vk = c == ' ' ? 32 : Char.ToUpperInvariant(c); Send(vk, -vk); await Task.Delay(35); }
                            for (int tap = 0; tap < 4; tap++) {
                                Send(163, -163); await Task.Delay(500);
                                Check(box.Text == (tap % 2 == 0 ? "привет" : "ghbdtn") + (spaces == 1 ? " " : ""), "word/spaces " + spaces + "/" + tap);
                            }
                        }
                        app.ResetContextForTest(); await Focus(form, password); password.Text = "ghbdtn"; password.SelectAll();
                        Send(163, -163); await Task.Delay(250); Check(password.Text == "ghbdtn", "password untouched");
                        await Focus(form, box); app.ResetContextForTest(); box.Text = "ghbdtn"; box.SelectAll();
                        Set(app, "correctionKey", 19); Send(163, -163); await Task.Delay(250); Check(box.Text == "ghbdtn", "unselected Ctrl unchanged");
                        Set(app, "copilotEnabled", true); box.SelectAll(); Send(91, 160, 134, -134, -160, -91); await Task.Delay(600);
                        Check(box.Text == "привет", "Copilot remains available");
                        Set(app, "autoEnabled", true); Set(app, "codeProtectionEnabled", true);
                        app.ResetContextForTest(); box.Text = "``` "; box.SelectionStart = box.TextLength;
                        await TypeCodeFixture(form, "ghbdtn ");
                        Check(box.Text == "``` ghbdtn ", "existing code fence survives typing reset");
                        app.ResetContextForTest(); box.Clear(); await TypeCodeFixture(form, "``` ");
                        box.Clear(); // Rich editors consume the fence when they create a code block.
                        await TypeCodeFixture(form, "ghbdtn ");
                        Check(box.Text == "ghbdtn ", "converted rich code block protected");
                        box.Clear(); // Submitted/cleared message: the old typed suffix no longer matches.
                        await TypeCodeFixture(form, "ghbdtn ");
                        Check(box.Text == "привет ", "new message not stuck in old code block");
                        app.ResetContextForTest(); box.Clear();
                        await TypeCodeFixture(form, "`ghbdtn rfr ltkf` ghbdtn ");
                        Check(box.Text == "`ghbdtn rfr ltkf` привет ", "closing inline word unchanged; outside word corrected");

                    } catch (Exception ex) { Console.Error.WriteLine(ex); result = 1; }
                    finally { Send(-163, -134, -160, -91); form.Close(); app.ExitThread(); }
                };
                form.Show(); Application.Run(app);
            }
            return result;
        }
    }
}
