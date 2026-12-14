using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RaskladWindows {
    static class FnKeyChecks {
        [DllImport("user32.dll")] private static extern IntPtr SetFocus(IntPtr window);
        internal static void Event(TrayApp app, uint vk, uint scan, bool up, bool extended = true) {
            Native.KbdData key = new Native.KbdData { vkCode = vk, scanCode = scan, flags = (extended ? 1u : 0u) | (up ? 128u : 0u) };
            IntPtr data = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(Native.KbdData)));
            try {
                Marshal.StructureToPtr(key, data, false);
                typeof(TrayApp).GetMethod("KeyboardHook", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(app,
                    new object[] { 0, (IntPtr)(up ? Native.WM_KEYUP : Native.WM_KEYDOWN), data });
            } finally { Marshal.FreeHGlobal(data); }
        }
        private static void Enable(TrayApp app, bool enabled) {
            FieldInfo field = typeof(TrayApp).GetField("fnEnabled", BindingFlags.Instance | BindingFlags.NonPublic);
            if (field != null) field.SetValue(app, enabled);
        }
        private static int Language(Form form) { return unchecked((ushort)Native.GetKeyboardLayout(Native.GetWindowThreadProcessId(form.Handle, IntPtr.Zero)).ToInt64()); }
        private static void Check(bool value, string name) { Console.WriteLine(name + ": " + value); if (!value) throw new Exception(name); }
        private static async Task CheckHookRecovery(TrayApp app, Form form) {
            FieldInfo field = typeof(TrayApp).GetField("keyboardHook", BindingFlags.Instance | BindingFlags.NonPublic);
            var hook = (IntPtr)field.GetValue(app);
            Check(hook != IntPtr.Zero && Native.UnhookWindowsHookEx(hook), "fixture simulates Windows removing its keyboard hook");
            ((ToolStripMenuItem)app.MenuForTest.Items["RestartKeyboardHook"]).PerformClick();
            Check(Native.GetForegroundWindow() == form.Handle, "hook recovery fixture has focus");
            Native.Input down = new Native.Input { type = 1 };
            down.data.key.vk = 0xA1; down.data.key.scan = 0x36;
            Native.Input up = down; up.data.key.flags = Native.KEYEVENTF_KEYUP;
            Native.Input[] sample = { down, up };
            Check(Native.SendInput((uint)sample.Length, sample, Marshal.SizeOf(typeof(Native.Input))) == sample.Length, "control key delivered to restored hook");
            await Task.Delay(150);
            HookTimingSample timing = app.KeyboardTimingForTest;
            Check(timing.Events >= 2, "restored hook receives events and records timing");
            Console.WriteLine("Restored callback fixture: events=" + timing.Events + " slow50ms=" + timing.Slow + " max_ms=" + timing.MaxMilliseconds);
        }
        private static void CheckProbePersistence() {
            string testKey = @"Software\Rasklad\FnProbeTest-" + Guid.NewGuid().ToString("N");
            try {
                string codes; uint scan;
                Check(FnProbeWindow.LoadResult(out codes, out scan, testKey) == FnProbeResult.Unknown, "new Fn profile starts untested");
                foreach (FnProbeResult result in new[] { FnProbeResult.Supported, FnProbeResult.NoSignal, FnProbeResult.DifferentSignal }) {
                    uint expected = result == FnProbeResult.Supported ? 0x6Au : 0u;
                    Check(FnProbeWindow.Save(result, "UP VK=A1 SC=36 E0=0", expected, testKey) &&
                        FnProbeWindow.LoadResult(out codes, out scan, testKey) == result && scan == expected && codes == "UP VK=A1 SC=36 E0=0",
                        "saved Fn profile and learned scan can be reopened: " + result);
                }
                const string maibenben = "DOWN VK=FF SC=78 E0=1\r\nUP VK=FF SC=78 E0=1\r\n";
                Check(FnProbeWindow.Save(FnProbeResult.DifferentSignal, maibenben, 0, testKey) &&
                    FnProbeWindow.LoadResult(out codes, out scan, testKey) == FnProbeResult.Supported && scan == 0x78 && codes == maibenben,
                    "old Maibenben report becomes compatible without a new check");
                Check(FnProbeWindow.Save(FnProbeResult.DifferentSignal, "DOWN VK=FF SC=78 E0=1\r\n", 0, testKey) &&
                    FnProbeWindow.LoadResult(out codes, out scan, testKey) == FnProbeResult.DifferentSignal && scan == 0, "incomplete report remains unsupported");
            } finally { Microsoft.Win32.Registry.CurrentUser.DeleteSubKey(testKey, false); }
        }
        private static async Task Stress(TrayApp app, Form form, TextBox box) {
            foreach (int interval in new[] { 5, 40, 120 }) {
                Queue<double> sent = new Queue<double>();
                List<double> latency = new List<double>();
                Stopwatch clock = Stopwatch.StartNew();
                double lastReceived = 0;
                int requests = interval == 5 ? 400 : 40;
                int direct = app.FnDirectForTest, fallback = app.FnFallbackForTest;
                InputLanguageChangedEventHandler changed = delegate {
                    if (sent.Count > 0) latency.Add(clock.Elapsed.TotalMilliseconds - sent.Dequeue());
                    lastReceived = clock.Elapsed.TotalMilliseconds;
                };
                form.InputLanguageChanged += changed;
                try {
                    for (int i = 0; i < requests; i++) {
                        if (Native.GetForegroundWindow() != form.Handle) {
                            uint pid; Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out pid);
                            Console.WriteLine("stress focus lost at=" + i + " direct=" + (app.FnDirectForTest - direct) +
                                " fallback=" + (app.FnFallbackForTest - fallback) + " foregroundProcess=" + Process.GetProcessById((int)pid).ProcessName);
                            throw new Exception("Stress fixture lost foreground");
                        }
                        sent.Enqueue(clock.Elapsed.TotalMilliseconds);
                        Event(app, 255, 99, false); Event(app, 255, 99, true);
                        await Task.Delay(interval);
                    }
                    double finished = clock.Elapsed.TotalMilliseconds;
                    for (int i = 0; i < 60 && sent.Count > 0; i++) await Task.Delay(50);
                    latency.Sort();
                    double p95 = latency.Count == 0 ? -1 : latency[(latency.Count - 1) * 95 / 100];
                    double tail = Math.Max(0, lastReceived - finished);
                    Console.WriteLine("Fn stress interval=" + interval + "ms requests=" + requests + " received=" + latency.Count +
                        " direct=" + (app.FnDirectForTest - direct) + " fallback=" + (app.FnFallbackForTest - fallback) +
                        " p95=" + p95.ToString("F1") + "ms tail=" + tail.ToString("F1") + "ms");
                    Check(latency.Count == requests && p95 <= 120 && tail <= 100, "Fn burst stays responsive");
                    Check(box.Text == "unchanged" && box.SelectionLength == 9, "stress text and selection unchanged");
                } finally { form.InputLanguageChanged -= changed; }
            }
        }
        internal static int Run(bool stress = false) {
            Program.TestMode = true; Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            TrayApp app = new TrayApp(); Enable(app, true); int result = 0;
            using (Form form = new Form { Text = "Rasklad Fn test", Size = new Size(500, 200) })
            using (TextBox box = new TextBox { Dock = DockStyle.Top, Text = "unchanged" })
            using (TextBox other = new TextBox { Dock = DockStyle.Bottom }) {
                form.Controls.Add(box); form.Controls.Add(other);
                form.Shown += async delegate {
                    try {
                        await Task.Delay(750); // Let the launcher/approval window finish activating.
                        uint previous = Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), IntPtr.Zero), current = Native.GetCurrentThreadId();
                        bool attached = previous != current && previous != 0 && Native.AttachThreadInput(current, previous, true);
                        Native.ShowWindow(form.Handle, 1); Native.SetForegroundWindow(form.Handle);
                        form.ActiveControl = box; box.Select(); box.Focus(); box.SelectAll();
                        if (attached) Native.AttachThreadInput(current, previous, false);
                        await Task.Delay(150); Check(box.Focused && Native.GetForegroundWindow() == form.Handle, "focus");
                        IntPtr english = (IntPtr)typeof(TrayApp).GetField("englishLayout", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(app);
                        IntPtr ignored; Native.SendMessageTimeout(form.Handle, Native.WM_INPUTLANGCHANGEREQUEST, IntPtr.Zero, english, 2, 150, out ignored);
                        await Task.Delay(100); // Let layout/font notifications settle before setting up the selection.
                        Check(box.Focused && Native.GetForegroundWindow() == form.Handle, "focus after test layout setup");
                        box.Text = "unchanged";
                        box.SelectAll(); // Select after initial language/font setup, before testing Fn.
                        Check(box.Text == "unchanged" && box.SelectionLength == 9, "initial text and selection after language setup");
                        if (stress) { await Stress(app, form, box); return; }
                        for (int tap = 0; tap < 6; tap++) {
                            Event(app, 255, 99, false); Event(app, 255, 99, false); await Task.Delay(40);
                            Check(Language(form) == (tap % 2 == 0 ? 0x409 : 0x419), "no change before release " + tap);
                            bool armed = (bool)typeof(TrayApp).GetField("fnArmed", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(app);
                            Event(app, 255, 99, true); await Task.Delay(350);
                            if (Language(form) != (tap % 2 == 0 ? 0x419 : 0x409))
                                Console.WriteLine("Fn toggle diagnostic: armed=" + armed + " foreground=" + (Native.GetForegroundWindow() == form.Handle) +
                                    " direct=" + app.FnDirectForTest + " fallback=" + app.FnFallbackForTest + " language=" + Language(form).ToString("X"));
                            Check(Language(form) == (tap % 2 == 0 ? 0x419 : 0x409), "Fn toggle " + tap);
                            Check(box.Text == "unchanged" && box.SelectionLength == 9, "text/selection unchanged " + tap);
                        }
                        int before = Language(form);
                        Event(app, 255, 99, false); Event(app, 112, 59, false, false); Event(app, 112, 59, true, false); Event(app, 255, 99, true);
                        await Task.Delay(120); Check(Language(form) == before, "Fn combination unchanged");
                        Event(app, 255, 98, false); Event(app, 255, 98, true); await Task.Delay(120);
                        Check(Language(form) == before, "other scan code ignored");
                        Event(app, 255, 0x78, false); await Task.Delay(80);
                        Check(Language(form) == before, "Maibenben Fn waits for release");
                        Event(app, 255, 0x78, true); await Task.Delay(350);
                        Check(Language(form) != before, "Maibenben Fn E0 78 switches the layout");
                        Event(app, 255, 0x78, false); Event(app, 255, 0x78, true); await Task.Delay(350);
                        Check(Language(form) == before, "second Maibenben Fn restores the layout");
                        Event(app, 255, 0x78, false); Event(app, 112, 59, false, false); Event(app, 112, 59, true, false); Event(app, 255, 0x78, true);
                        await Task.Delay(150); Check(Language(form) == before, "Maibenben Fn combination stays unchanged");
                        Enable(app, false); Event(app, 255, 99, false); Event(app, 255, 99, true); await Task.Delay(120);
                        Check(Language(form) == before, "disabled Fn unchanged");
                        Enable(app, true); Event(app, 255, 99, false);
                        form.ActiveControl = other; other.Select(); other.Focus();
                        Check(other.Focused, "fixture moved focus to second field");
                        before = Language(form);
                        Event(app, 255, 99, true); await Task.Delay(120);
                        Check(Language(form) != before, "Fn works after focus changes within window");
                        before = Language(form); form.ActiveControl = null; SetFocus(form.Handle);
                        Check(!box.Focused && !other.Focused, "no text input focused");
                        Event(app, 255, 99, false); Event(app, 255, 99, true); await Task.Delay(350);
                        Check(Language(form) != before, "Fn works without text input");
                        Check(box.Text == "unchanged" && other.Text == "", "Fn sends no text");
                        typeof(TrayApp).GetField("fnLearnedScan", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(app, 0x6Au);
                        before = Language(form);
                        Event(app, 255, 0x78, false); Event(app, 255, 0x78, true); await Task.Delay(150);
                        Check(Language(form) == before, "learned code excludes another hardware signature");
                        Event(app, 255, 0x6A, false); Event(app, 255, 0x6A, true); await Task.Delay(350);
                        Check(Language(form) != before, "newly learned Fn code switches the layout");
                        CheckProbePersistence();
                        await CheckHookRecovery(app, form);
                    } catch (Exception ex) { Console.Error.WriteLine(ex); result = 1; }
                    finally { form.Close(); app.ExitThread(); }
                };
                form.Show(); Application.Run(app);
            }
            return result;
        }
    }
}
