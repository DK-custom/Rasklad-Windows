using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace RaskladWindows {
    enum FnProbeResult { Unknown, Supported, NoSignal, DifferentSignal }

    sealed class FnProbeWindow : Form {
        private readonly Label status;
        private readonly TextBox report;
        private readonly Button save, copy;
        private bool fnDown, fnReleased, seenKey, finished;
        private int eventCount;
        private FnProbeResult result;

        internal FnProbeWindow(Action<FnProbeResult, string> completed) {
            Text = UiText.Get("Rasklad — проверка Fn", "Rasklad — Fn check");
            Icon = AppBranding.WindowIcon;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(540, 270);
            MinimumSize = new Size(450, 250);
            Padding = new Padding(16);
            UiPalette palette = new UiPalette(HintTheme.IsDark());
            BackColor = palette.Back;
            ForeColor = palette.Fore;
            status = new Label { Dock = DockStyle.Top, Height = 56, Text = UiText.Get(
                "Трижды нажмите и отпустите Fn отдельно, затем нажмите правый Shift для проверки.",
                "Press and release Fn three times, then press right Shift as a control.") };
            report = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical,
                BackColor = palette.Back, ForeColor = palette.Fore, AccessibleName = UiText.Get("Коды нажатий", "Key codes") };
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(0, 8, 0, 0) };
            save = new Button { Name = "SaveFnProbe", Text = UiText.Get("Сохранить результат", "Save result"), AutoSize = true, Enabled = false };
            copy = new Button { Text = UiText.Get("Копировать коды", "Copy codes"), AutoSize = true, Enabled = false };
            var cancel = new Button { Text = UiText.Get("Отмена", "Cancel"), AutoSize = true };
            buttons.Controls.Add(save);
            buttons.Controls.Add(copy);
            buttons.Controls.Add(cancel);
            Controls.Add(report);
            Controls.Add(status);
            Controls.Add(buttons);
            CancelButton = cancel;
            cancel.Click += delegate { Close(); };
            save.Click += delegate { completed(result, report.Text); Close(); };
            copy.Click += delegate {
                try { Clipboard.SetText(report.Text); }
                catch (ExternalException) { status.Text = UiText.Get("Не удалось скопировать коды. Попробуйте ещё раз.", "Couldn't copy the codes. Try again."); }
            };
        }

        internal void Observe(Native.KbdData key, bool down) {
            if (finished) return;
            bool rightShift = key.scanCode == 0x36 && (key.vkCode == 0x10 || key.vkCode == 0xA1);
            if (!rightShift) {
                seenKey = true;
                if (TrayApp.IsKnownFnSignal(key)) {
                    if (down) fnDown = true;
                    else if (fnDown) { fnReleased = true; fnDown = false; }
                } else fnDown = false;
            }
            if (eventCount < 20 || rightShift) {
                report.AppendText(String.Format("{0} VK={1:X2} SC={2:X2} E0={3}\r\n", down ? "DOWN" : "UP",
                    key.vkCode, key.scanCode, (key.flags & 1) != 0 ? 1 : 0));
                eventCount++;
            }
            if (!rightShift || down) return;
            result = fnReleased ? FnProbeResult.Supported : seenKey ? FnProbeResult.DifferentSignal : FnProbeResult.NoSignal;
            finished = true;
            status.Text = Describe(result);
            save.Enabled = copy.Enabled = true;
        }

        internal static string Describe(FnProbeResult result) {
            if (result == FnProbeResult.Supported) return UiText.Get("Fn распознана. После сохранения будет переключать RU / EN.",
                "Fn recognized. Save to enable RU / EN switching.");
            if (result == FnProbeResult.NoSignal) return UiText.Get("Правый Shift дошёл до Windows. Сигнал одиночной Fn не получен.",
                "Windows received right Shift. No standalone Fn event was received.");
            return UiText.Get("Получен другой сигнал. Скопируйте коды для проверки совместимости.",
                "A different signal was received. Copy the codes to check compatibility.");
        }

        private static string ResultKey { get { return @"Software\Rasklad\FnProbe\" + Environment.MachineName; } }

        internal static FnProbeResult LoadResult(out string codes, string keyPath = null) {
            codes = "";
            try {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(keyPath ?? ResultKey)) {
                    if (key == null) return FnProbeResult.Unknown;
                    int value = (key.GetValue("Result", 0) as int?) ?? 0;
                    if (value < (int)FnProbeResult.Supported || value > (int)FnProbeResult.DifferentSignal) return FnProbeResult.Unknown;
                    string saved = key.GetValue("Codes", "") as string;
                    if (saved != null && saved.Length <= 1024) codes = saved;
                    return (FnProbeResult)value;
                }
            } catch (System.Security.SecurityException) { return FnProbeResult.Unknown; }
            catch (UnauthorizedAccessException) { return FnProbeResult.Unknown; }
            catch (System.IO.IOException) { return FnProbeResult.Unknown; }
        }

        internal static bool Save(FnProbeResult result, string codes, string keyPath = null) {
            try {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(keyPath ?? ResultKey)) {
                    if (key == null) return false;
                    key.SetValue("Codes", codes);
                    key.SetValue("Result", (int)result, RegistryValueKind.DWord);
                }
                return true;
            } catch (System.Security.SecurityException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
            catch (System.IO.IOException) { return false; }
        }
    }
}
