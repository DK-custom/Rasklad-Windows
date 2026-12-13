using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace RaskladWindows {
    enum FnProbeResult { Unknown, Supported, NoSignal, DifferentSignal }

    sealed class FnProbeWindow : Form {
        private readonly Label status, progress;
        private readonly StringBuilder report = new StringBuilder();
        private readonly Button save, copy;
        private readonly Font windowFont, counterFont;
        private bool seenKey, finished;
        private uint fnDownScan, learnedScan;
        private int eventCount, taps;
        private FnProbeResult result;

        internal FnProbeWindow(Action<FnProbeResult, string, uint> completed, bool? dark = null) {
            Text = UiText.Get("Rasklad — проверка Fn", "Rasklad — Fn check");
            Icon = AppBranding.WindowIcon;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Font;
            windowFont = new Font(SystemFonts.MessageBoxFont.FontFamily, 10F);
            counterFont = new Font(windowFont.FontFamily, 17F);
            Font = windowFont;
            ClientSize = new Size(530, 195);
            MinimumSize = new Size(480, 215);
            Padding = new Padding(20, 16, 20, 16);
            UiPalette palette = new UiPalette(dark ?? HintTheme.IsDark());
            BackColor = palette.Back;
            ForeColor = palette.Fore;
            status = new Label { Dock = DockStyle.Top, Height = 60, Text = UiText.Get(
                "Нажмите Fn три раза. Если реакции нет, нажмите правый Shift или правый Ctrl для проверки.",
                "Tap Fn three times. If nothing appears, press right Shift or right Ctrl to check input.") };
            progress = new Label { Dock = DockStyle.Fill, ForeColor = palette.Accent, Font = counterFont, TextAlign = ContentAlignment.MiddleLeft,
                AccessibleName = UiText.Get("Прогресс обучения Fn", "Fn learning progress"), Text = "0 / 3" };
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(0, 8, 0, 0) };
            save = new TrayDialogButton(UiText.Get("Сохранить Fn", "Save Fn"), palette) { Name = "SaveFnProbe", Enabled = false };
            copy = new TrayDialogButton(UiText.Get("Копировать коды", "Copy codes"), palette) { Visible = false };
            var cancel = new TrayDialogButton(UiText.Get("Отмена", "Cancel"), palette);
            buttons.Controls.Add(save);
            buttons.Controls.Add(copy);
            buttons.Controls.Add(cancel);
            Controls.Add(progress);
            Controls.Add(status);
            Controls.Add(buttons);
            CancelButton = cancel;
            cancel.Click += delegate { Close(); };
            save.Click += delegate { completed(result, report.ToString(), result == FnProbeResult.Supported ? learnedScan : 0); Close(); };
            copy.Click += delegate {
                try { Clipboard.SetText(report.ToString()); }
                catch (ExternalException) { status.Text = UiText.Get("Не удалось скопировать коды. Попробуйте ещё раз.", "Couldn't copy the codes. Try again."); }
            };
        }

        internal void Observe(Native.KbdData key, bool down) {
            if (finished) return;
            bool rightShift = key.scanCode == 0x36 && (key.vkCode == 0x10 || key.vkCode == 0xA1);
            bool rightCtrl = key.vkCode == 0xA3 && key.scanCode == 0x1D && (key.flags & 1) != 0;
            bool control = rightShift || rightCtrl;
            if (eventCount < 20 || control) {
                report.AppendFormat("{0} VK={1:X2} SC={2:X2} E0={3}\r\n", down ? "DOWN" : "UP",
                    key.vkCode, key.scanCode, (key.flags & 1) != 0 ? 1 : 0);
                eventCount++;
            }
            if (TrayApp.IsFnCandidate(key)) {
                seenKey = true;
                if (down) {
                    fnDownScan = key.scanCode;
                } else if (fnDownScan == key.scanCode) {
                    fnDownScan = 0;
                    if (learnedScan != key.scanCode) { learnedScan = key.scanCode; taps = 0; }
                    taps++;
                    progress.Text = taps + " / 3";
                    if (taps == 3) Finish(FnProbeResult.Supported);
                }
                return;
            }
            if (down && fnDownScan != 0) fnDownScan = 0;
            if (!control) { seenKey = true; return; }
            if (!down && taps == 0) Finish(seenKey ? FnProbeResult.DifferentSignal : FnProbeResult.NoSignal);
        }

        private void Finish(FnProbeResult outcome) {
            result = outcome;
            finished = true;
            status.Text = Describe(result);
            if (result != FnProbeResult.Supported) {
                progress.Text = "";
                save.Text = UiText.Get("Сохранить результат", "Save result");
                copy.Visible = true;
            }
            save.Enabled = true;
        }

        internal static string Describe(FnProbeResult result) {
            if (result == FnProbeResult.Supported) return UiText.Get("Три нажатия совпали. Сохраните Fn, чтобы включить переключение RU / EN.",
                "Three matching taps. Save Fn to enable RU / EN switching.");
            if (result == FnProbeResult.NoSignal) return UiText.Get("Контрольная клавиша дошла до Windows. Сигнал одиночной Fn не получен.",
                "Windows received the control key. No standalone Fn event was received.");
            return UiText.Get("Получен другой сигнал. Скопируйте коды для проверки совместимости.",
                "A different signal was received. Copy the codes to check compatibility.");
        }

        private static string ResultKey { get { return @"Software\Rasklad\FnProbe\" + Environment.MachineName; } }

        internal static FnProbeResult LoadResult(out string codes, out uint scan, string keyPath = null) {
            codes = "";
            scan = 0;
            try {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(keyPath ?? ResultKey)) {
                    if (key == null) return FnProbeResult.Unknown;
                    int value = (key.GetValue("Result", 0) as int?) ?? 0;
                    if (value < (int)FnProbeResult.Supported || value > (int)FnProbeResult.DifferentSignal) return FnProbeResult.Unknown;
                    string saved = key.GetValue("Codes", "") as string;
                    if (saved != null && saved.Length <= 1024) codes = saved;
                    // Older builds recorded this exact pair but classified it as unfamiliar.
                    int? savedScan = key.GetValue("Scan", null) as int?;
                    if (value == (int)FnProbeResult.Supported && savedScan >= 1 && savedScan <= 255) scan = (uint)savedScan.Value;
                    if (value == (int)FnProbeResult.DifferentSignal &&
                        codes.IndexOf("DOWN VK=FF SC=78 E0=1\r\nUP VK=FF SC=78 E0=1\r\n", StringComparison.Ordinal) >= 0) {
                        scan = 0x78;
                        return FnProbeResult.Supported;
                    }
                    if (value == (int)FnProbeResult.DifferentSignal && !savedScan.HasValue) return FnProbeResult.Unknown;
                    return (FnProbeResult)value;
                }
            } catch (System.Security.SecurityException) { return FnProbeResult.Unknown; }
            catch (UnauthorizedAccessException) { return FnProbeResult.Unknown; }
            catch (System.IO.IOException) { return FnProbeResult.Unknown; }
        }

        internal static bool Save(FnProbeResult result, string codes, uint scan, string keyPath = null) {
            try {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(keyPath ?? ResultKey)) {
                    if (key == null) return false;
                    key.SetValue("Codes", codes);
                    key.SetValue("Scan", (int)scan, RegistryValueKind.DWord);
                    key.SetValue("Result", (int)result, RegistryValueKind.DWord);
                }
                return true;
            } catch (System.Security.SecurityException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
            catch (System.IO.IOException) { return false; }
        }

        protected override void Dispose(bool disposing) {
            base.Dispose(disposing);
            if (disposing) { windowFont.Dispose(); counterFont.Dispose(); }
        }
    }
}
