using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RaskladWindows {
    sealed class TrayMenu : ContextMenuStrip {
        private readonly Font menuFont, headerFont;
        /// Метка заголовка раздела (неактивная строка мелким шрифтом).
        internal static readonly object HeaderTag = new object();
        internal bool? ForceDarkForTest;
        internal bool DarkForTest { get; private set; }
        internal TrayMenu() {
            menuFont = new Font(SystemFonts.MenuFont.FontFamily, 10F, SystemFonts.MenuFont.Style, GraphicsUnit.Point);
            headerFont = new Font(SystemFonts.MenuFont.FontFamily, 8.5F, SystemFonts.MenuFont.Style, GraphicsUnit.Point);
            Font = menuFont;
            ShowImageMargin = false; ShowCheckMargin = true;
        }
        internal void AddHeader(string text) {
            if (Items.Count != 0) Items.Add(new ToolStripSeparator());
            ToolStripMenuItem item = new ToolStripMenuItem(text);
            item.Enabled = false; item.Tag = HeaderTag;
            Items.Add(item);
        }
        protected override void OnOpening(CancelEventArgs e) {
            DarkForTest = (Program.TestMode && ForceDarkForTest.HasValue ? ForceDarkForTest.Value : HintTheme.IsDark()) && !SystemInformation.HighContrast;
            UiPalette palette = new UiPalette(DarkForTest);
            BackColor = palette.Back; ForeColor = palette.Fore;
            Renderer = new TrayMenuRenderer(palette);
            foreach (ToolStripItem item in Items) {
                item.Font = item.Tag == HeaderTag ? headerFont : menuFont;
                item.Margin = Padding.Empty;
                if (item is ToolStripMenuItem) item.Padding = Padding.Empty;
                ToolStripMenuItem parent = item as ToolStripMenuItem;
                if (parent != null && parent.HasDropDownItems) {
                    parent.DropDown.Renderer = Renderer; parent.DropDown.Font = menuFont;
                    parent.DropDown.BackColor = palette.Back; parent.DropDown.ForeColor = palette.Fore;
                    foreach (ToolStripItem child in parent.DropDownItems) { child.Font = menuFont; child.ForeColor = palette.Fore; child.BackColor = palette.Back; }
                }
            }
            base.OnOpening(e);
            PerformLayout();
            UpdateShape();
        }
        protected override void OnSizeChanged(EventArgs e) { base.OnSizeChanged(e); UpdateShape(); }
        private void UpdateShape() {
            if (Width < 2 || Height < 2) return;
            Region old = Region;
            using (GraphicsPath path = HintSurfaceRenderer.Shape(new RectangleF(0, 0, Width, Height), SystemInformation.HighContrast ? 0 : 10))
                Region = new Region(path);
            if (old != null) old.Dispose();
        }
        protected override void Dispose(bool disposing) {
            base.Dispose(disposing);
            if (disposing) { menuFont.Dispose(); headerFont.Dispose(); }
        }
    }

    sealed class TrayMenuRenderer : ToolStripProfessionalRenderer {
        private readonly UiPalette colors;
        internal TrayMenuRenderer(UiPalette colors) { this.colors = colors; RoundedEdges = false; }
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = HintSurfaceRenderer.Shape(new RectangleF(0.5F, 0.5F, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1),
                SystemInformation.HighContrast ? 0 : 10))
            using (Brush fill = new SolidBrush(colors.Back))
            using (Pen outline = new Pen(colors.Border)) { e.Graphics.FillPath(fill, path); e.Graphics.DrawPath(outline, path); }
        }
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) { }
        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e) {
            if (!e.Item.Selected || !e.Item.Enabled) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = HintSurfaceRenderer.Shape(new RectangleF(1, 0, e.Item.Width - 2, e.Item.Height),
                SystemInformation.HighContrast ? 0 : 4))
            using (Brush fill = new SolidBrush(colors.Hover)) e.Graphics.FillPath(fill, path);
        }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) {
            e.TextColor = !e.Item.Enabled ? colors.Muted : e.Item.Selected && SystemInformation.HighContrast ? SystemColors.HighlightText : colors.Fore;
            base.OnRenderItemText(e);
        }
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e) {
            Rectangle bounds = e.ImageRectangle;
            float x = bounds.Left + bounds.Width / 2F, y = bounds.Top + bounds.Height / 2F;
            Color color = !e.Item.Enabled ? colors.Muted : SystemInformation.HighContrast && e.Item.Selected ? SystemColors.HighlightText : colors.Accent;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (Pen pen = new Pen(color, 2F)) {
                pen.StartCap = pen.EndCap = LineCap.Round;
                e.Graphics.DrawLines(pen, new[] { new PointF(x - 5, y), new PointF(x - 1, y + 4), new PointF(x + 6, y - 4) });
            }
        }
        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e) {
            using (Pen pen = new Pen(colors.Border)) e.Graphics.DrawLine(pen, 8, e.Item.Height / 2, e.Item.Width - 8, e.Item.Height / 2);
        }
        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e) {
            e.ArrowColor = e.Item.Enabled ? colors.Fore : colors.Muted;
            base.OnRenderArrow(e);
        }
    }

    sealed class TrayDialogButton : Button {
        private readonly UiPalette palette;
        private bool hover;

        internal TrayDialogButton(string text, UiPalette palette) {
            this.palette = palette;
            Text = text;
            AutoSize = true;
            FlatStyle = FlatStyle.Flat;
            BackColor = palette.Back;
            ForeColor = palette.Fore;
            Padding = new Padding(12, 5, 12, 5);
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e) {
            if (SystemInformation.HighContrast) { base.OnPaint(e); return; }
            e.Graphics.Clear(palette.Back);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle bounds = ClientRectangle;
            bounds.Inflate(-1, -1);
            using (GraphicsPath shape = HintSurfaceRenderer.Shape(bounds, 8))
            using (Brush fill = new SolidBrush(Enabled && hover ? palette.Border : palette.Hover))
                e.Graphics.FillPath(fill, shape);
            TextRenderer.DrawText(e.Graphics, Text, Font, bounds, Enabled ? palette.Fore : palette.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            if (Focused && ShowFocusCues) {
                bounds.Inflate(-5, -4);
                ControlPaint.DrawFocusRectangle(e.Graphics, bounds, palette.Fore, palette.Hover);
            }
        }
    }

    sealed class LearnedRulesWindow : Form {
        private readonly ManualLearning learning;
        private readonly ListBox rules;
        private readonly Label status;
        private readonly Button remove;
        private readonly RadioButton confirmed, observations;
        private readonly UiPalette palette;
        private readonly Font listFont;

        internal LearnedRulesWindow(ManualLearning learning, bool? dark = null) {
            this.learning = learning;
            Text = UiText.Get("Rasklad — обучение", "Rasklad — learning");
            Icon = AppBranding.WindowIcon;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Font;
            listFont = new Font(SystemFonts.MessageBoxFont.FontFamily, 10F);
            Font = listFont;
            ClientSize = new Size(570, 355);
            MinimumSize = new Size(430, 270);
            Padding = new Padding(20, 16, 20, 16);
            palette = new UiPalette(dark ?? HintTheme.IsDark());
            BackColor = palette.Back;
            ForeColor = palette.Fore;

            confirmed = MakeTab("Confirmed");
            observations = MakeTab("Observations");
            confirmed.Checked = true;
            FlowLayoutPanel tabs = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 0, 0, 10), WrapContents = false };
            tabs.Controls.Add(confirmed);
            tabs.Controls.Add(observations);
            rules = new ListBox { Name = "Rules", Dock = DockStyle.Fill, Sorted = true, HorizontalScrollbar = true, IntegralHeight = false,
                DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = Font.Height + 15, BorderStyle = BorderStyle.None,
                BackColor = palette.Back, ForeColor = palette.Fore };
            rules.DrawItem += DrawRule;
            status = new Label { Dock = DockStyle.Fill, Padding = new Padding(12), ForeColor = palette.Muted, TextAlign = ContentAlignment.MiddleCenter };
            Panel content = new Panel { Dock = DockStyle.Fill };
            content.Controls.Add(rules);
            content.Controls.Add(status);
            status.BringToFront();
            remove = new TrayDialogButton(UiText.Get("Удалить выбранное", "Remove selected"), palette);
            remove.Name = "RemoveRule";
            remove.Enabled = false;
            Button close = new TrayDialogButton(UiText.Get("Закрыть", "Close"), palette);
            FlowLayoutPanel buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(0, 12, 0, 0), FlowDirection = FlowDirection.RightToLeft };
            buttons.Controls.Add(close);
            buttons.Controls.Add(remove);
            Controls.Add(content);
            Controls.Add(tabs);
            Controls.Add(buttons);
            CancelButton = close;
            close.Click += delegate { Close(); };
            confirmed.CheckedChanged += delegate { if (confirmed.Checked) RefreshRules(); };
            observations.CheckedChanged += delegate { if (observations.Checked) RefreshRules(); };
            rules.SelectedIndexChanged += delegate { remove.Enabled = rules.SelectedIndex >= 0; };
            remove.Click += delegate {
                ManualLearning.Entry selected = rules.SelectedItem as ManualLearning.Entry;
                if (selected == null) return;
                try {
                    learning.RemoveEntry(selected);
                    RefreshRules();
                } catch (IOException) { ShowSaveError(); }
                catch (UnauthorizedAccessException) { ShowSaveError(); }
            };
            Activated += delegate { RefreshRules(); };
        }

        private RadioButton MakeTab(string name) {
            var tab = new RadioButton { Name = name, Appearance = Appearance.Button, AutoSize = true, FlatStyle = FlatStyle.Flat,
                Margin = new Padding(0, 0, 8, 0), Padding = new Padding(12, 5, 12, 5), TextAlign = ContentAlignment.MiddleCenter };
            tab.FlatAppearance.BorderSize = 0;
            tab.FlatAppearance.MouseOverBackColor = palette.Hover;
            tab.FlatAppearance.CheckedBackColor = palette.Hover;
            RoundControl(tab);
            return tab;
        }

        private static void RoundControl(Control control) {
            if (SystemInformation.HighContrast) return;
            Action update = delegate {
                if (control.Width < 2 || control.Height < 2) return;
                Region old = control.Region;
                using (GraphicsPath shape = HintSurfaceRenderer.Shape(control.ClientRectangle, 8)) control.Region = new Region(shape);
                if (old != null) old.Dispose();
            };
            control.SizeChanged += delegate { update(); };
            update();
        }

        private void DrawRule(object sender, DrawItemEventArgs e) {
            if (e.Index < 0) return;
            bool selected = (e.State & DrawItemState.Selected) != 0;
            using (Brush fill = new SolidBrush(palette.Back)) e.Graphics.FillRectangle(fill, e.Bounds);
            if (selected) {
                SmoothingMode previous = e.Graphics.SmoothingMode;
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (Brush fill = new SolidBrush(palette.Hover))
                using (GraphicsPath shape = HintSurfaceRenderer.Shape(Rectangle.Inflate(e.Bounds, 0, -1), SystemInformation.HighContrast ? 0 : 8))
                    e.Graphics.FillPath(fill, shape);
                e.Graphics.SmoothingMode = previous;
            }
            string text = rules.Items[e.Index].ToString();
            Rectangle bounds = Rectangle.Inflate(e.Bounds, -10, 0);
            TextRenderer.DrawText(e.Graphics, text, Font, bounds,
                selected && SystemInformation.HighContrast ? SystemColors.HighlightText : palette.Fore,
                TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.PreserveGraphicsClipping);
            e.DrawFocusRectangle();
        }

        internal void RefreshRules() {
            var ready = new System.Collections.Generic.List<ManualLearning.Entry>(learning.Entries(2));
            var pending = new System.Collections.Generic.List<ManualLearning.Entry>(learning.Entries(1));
            confirmed.Text = UiText.Get("Правила", "Rules") + "  ·  " + ready.Count;
            observations.Text = UiText.Get("Наблюдения 1/2", "Observations 1/2") + "  ·  " + pending.Count;
            confirmed.ForeColor = confirmed.Checked ? palette.Accent : palette.Fore;
            observations.ForeColor = observations.Checked ? palette.Accent : palette.Fore;
            rules.AccessibleName = confirmed.Checked ? confirmed.Text : observations.Text;
            int width = 0;
            rules.BeginUpdate();
            try {
                rules.Items.Clear();
                foreach (ManualLearning.Entry rule in confirmed.Checked ? ready : pending) {
                    rules.Items.Add(rule);
                    width = Math.Max(width, TextRenderer.MeasureText(rule.ToString(), Font).Width + 20);
                }
            } finally { rules.EndUpdate(); }
            rules.HorizontalExtent = width;
            remove.Enabled = false;
            status.Text = confirmed.Checked ? UiText.Get("Пока нет выученных правил", "No learned rules yet") :
                UiText.Get("Пока нет наблюдений", "No observations yet");
            status.Visible = rules.Items.Count == 0;
        }

        private void ShowSaveError() {
            DiagnosticLog.Write("learning.save_failed");
            MessageBox.Show(this, UiText.Get("Не удалось сохранить изменения.", "Could not save changes."), Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        protected override void Dispose(bool disposing) {
            base.Dispose(disposing);
            if (disposing) listFont.Dispose();
        }
    }

    static class TrayMenuTests {
        private static void Require(bool value, string message) { if (!value) throw new Exception(message); }
        internal static int Run() {
            Program.TestMode = true;
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            TrayApp app = new TrayApp();
            Form form = new Form { Text = "Проверка меню", Width = 600, Height = 200 };
            int result = 0;
            form.Shown += async delegate {
                try {
                    await Task.Delay(200);
                    Native.ShowWindow(form.Handle, 1);
                    TrayMenu menu = app.MenuForTest;
                    Require(app.BrandingForTest, "tray name/icon mismatch");
                    app.SetUpdateAvailableForTest(true);
                    Require(app.UpdateIndicatorForTest, "available update must show a tray badge and a tooltip without a version");
                    app.SetUpdateAvailableForTest(false);
                    Require(app.BrandingForTest, "normal tray icon must return when no update is available");
                    Require(!(menu.Items[0] is ToolStripSeparator), "leading separator must be absent");
                    Require(menu.Items["RestartKeyboardHook"] != null, "keyboard hook recovery command missing");
                    Require(menu.Items.Count == 26 && menu.Items[25].Text == UiText.Get("Выход", "Exit"), "menu commands changed");
                    Require(menu.Items[14].Text == UiText.Get("Выученные правила…", "Learned rules…"), "learned rules command missing");
                    Require(menu.Items[1].Text == UiText.Get("Автопереключение раскладки", "Automatic layout switching"), "wrong UI language");
                    if (!UiText.Russian)
                        foreach (ToolStripItem item in menu.Items)
                            Require(!System.Text.RegularExpressions.Regex.IsMatch(item.Text, "[А-Яа-яЁё]"), "Russian label in English UI: " + item.Text);
                    using (ITDictionaryWindow dictionary = new ITDictionaryWindow(ITDictionary.Load())) {
                        Require(dictionary.Text == UiText.Get("Rasklad — IT-словарь", "Rasklad — IT dictionary"), "dictionary title language");
                        dictionary.SearchFor("raskladfixturemissingterm");
                        Require(dictionary.StatusForTest == UiText.Get("Термин не найден. Попробуйте другое написание или начало слова.", "Term not found. Try a different spelling or a word prefix."), "dictionary status language");
                    }
                    ManualLearning learning = (ManualLearning)typeof(TrayApp).GetField("manualLearning", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(app);
                    learning.Observe("an", false, "a", "one", "|book");
                    learning.Observe("an", false, "a", "two", "|book");
                    learning.Observe("teh", false, "the", "only-observation", "|door");
                    ((ToolStripMenuItem)menu.Items[14]).PerformClick();
                    LearnedRulesWindow rulesWindow = null;
                    foreach (Form open in Application.OpenForms)
                        if (open is LearnedRulesWindow) rulesWindow = (LearnedRulesWindow)open;
                    Require(rulesWindow != null && rulesWindow.Visible, "learned rules window did not open");
                    var rules = (ListBox)rulesWindow.Controls.Find("Rules", true)[0];
                    var remove = (Button)rulesWindow.Controls.Find("RemoveRule", true)[0];
                    var pendingTab = (RadioButton)rulesWindow.Controls.Find("Observations", true)[0];
                    var confirmedTab = (RadioButton)rulesWindow.Controls.Find("Confirmed", true)[0];
                    Require(rules.Items.Count == 1 && rules.Items[0].ToString() == "EN  [an → a] book", "confirmed rule with context missing");
                    pendingTab.Checked = true;
                    Require(rules.Items.Count == 1 && rules.Items[0].ToString() == "EN  [teh → the] door", "observation is missing from its section");
                    confirmedTab.Checked = true;
                    rules.SelectedIndex = 0;
                    remove.PerformClick();
                    Require(rules.Items.Count == 0 && !remove.Enabled && learning.CountForTest("an", false, "|book") == 0 &&
                        learning.CountForTest("teh", false, "|door") == 1, "remove must delete only the selected confirmed rule");
                    rulesWindow.Close();
                    learning.Observe("teh", false, "the", "independent-correction", "|door");
                    learning.Observe("b", false, "и", "initial-observation", "how is|here");
                    foreach (bool dark in new[] { false, true }) {
                        using (var preview = new LearnedRulesWindow(learning, dark)) {
                            preview.RefreshRules(); preview.Show(form);
                            var list = (ListBox)preview.Controls.Find("Rules", true)[0];
                            Require(list.Items.Count == 1 && list.Items[0].ToString() == "EN  [teh → the] door", "promotion must move the observation into rules");
                            ((RadioButton)preview.Controls.Find("Observations", true)[0]).Checked = true;
                            Require(list.Items.Count == 1 && list.Items[0].ToString() == "EN  how is [b → и] here", "observations must exclude promoted rules");
                            list.SelectedIndex = 0;
                            using (var screenshot = new Bitmap(preview.Width, preview.Height)) {
                                preview.DrawToBitmap(screenshot, new Rectangle(Point.Empty, screenshot.Size));
                                screenshot.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "learning-" + (dark ? "dark" : "light") + ".png"));
                            }
                        }
                    }
                    Console.WriteLine("learning sections, promotion and selected deletion PASS");
                    Console.WriteLine("UI culture=" + System.Globalization.CultureInfo.CurrentUICulture.Name + " menu and dictionary PASS");
                    foreach (int header in new[] { 0, 7, 12 }) {
                        Require(menu.Items[header].Tag == TrayMenu.HeaderTag && !menu.Items[header].Enabled, "section header missing at " + header);
                        Require(header == 0 || menu.Items[header - 1] is ToolStripSeparator, "section separator missing at " + header);
                    }
                    Require(menu.Items[24].Text == AppBranding.Name + " " + AppBranding.Version && !menu.Items[24].Enabled, "version row missing");
                    Require(menu.Items[21].Tag == TrayMenu.HeaderTag && menu.Items[20] is ToolStripSeparator, "update section missing");
                    ToolStripMenuItem updates = (ToolStripMenuItem)menu.Items[23];
                    Require(updates.Checked, "automatic update default");
                    updates.PerformClick(); Require(!updates.Checked, "automatic update disabled");
                    updates.PerformClick(); Require(updates.Checked, "automatic update enabled");
                    ToolStripMenuItem copilot = (ToolStripMenuItem)menu.Items[8];
                    Require(!copilot.Checked, "Copilot must be opt-in");
                    copilot.PerformClick(); Require(copilot.Checked, "Copilot toggle failed");
                    copilot.PerformClick(); Require(!copilot.Checked, "Copilot toggle restore failed");
                    ToolStripMenuItem fn = (ToolStripMenuItem)menu.Items[9];
                    Require(!fn.Checked, "Fn must be opt-in");
                    fn.PerformClick();
                    FnProbeWindow probe = null;
                    foreach (Form open in Application.OpenForms) if (open is FnProbeWindow) probe = (FnProbeWindow)open;
                    Require(probe != null && probe.Visible && !fn.Checked, "first Fn activation must open the check before enabling");
                    Native.SetForegroundWindow(probe.Handle);
                    await Task.Delay(90);
                    Require(Native.GetForegroundWindow() == probe.Handle, "Fn probe must be focused");
                    var saveFn = (Button)probe.Controls.Find("SaveFnProbe", true)[0];
                    Require(!saveFn.Enabled, "incomplete Fn check must not be saved");
                    FnKeyChecks.Event(app, 255, 0x78, false);
                    FnKeyChecks.Event(app, 255, 0x78, true);
                    for (int i = 1; i <= 3; i++) {
                        FnKeyChecks.Event(app, 255, 0x6A, false);
                        FnKeyChecks.Event(app, 255, 0x6A, true);
                        Require(saveFn.Enabled == (i == 3) && !fn.Checked, "Fn learning must wait for three matching taps and explicit save");
                    }
                    saveFn.PerformClick();
                    Require(fn.Checked && probe.IsDisposed, "saving a compatible Fn must enable switching");
                    Require((uint)typeof(TrayApp).GetField("fnLearnedScan", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(app) == 0x6A, "learned scan code was not retained");
                    fn.PerformClick(); Require(!fn.Checked, "Fn toggle off failed");
                    fn.PerformClick(); Require(fn.Checked, "remembered Fn toggle on failed");
                    foreach (Form open in Application.OpenForms) Require(!(open is FnProbeWindow), "remembered Fn must not reopen the check");
                    fn.PerformClick(); Require(!fn.Checked, "Fn toggle restore failed");
                    foreach (bool different in new[] { false, true }) {
                        FnProbeResult savedProbe = FnProbeResult.Unknown;
                        using (var sample = new FnProbeWindow(delegate(FnProbeResult outcome, string codes, uint scan) { savedProbe = outcome; })) {
                            sample.Show(form);
                            if (different) sample.Observe(new Native.KbdData { vkCode = 0xFF, scanCode = 0x55 }, true);
                            sample.Observe(new Native.KbdData { vkCode = 0xA3, scanCode = 0x1D, flags = 1 }, false);
                            ((Button)sample.Controls.Find("SaveFnProbe", true)[0]).PerformClick();
                        }
                        Require(savedProbe == (different ? FnProbeResult.DifferentSignal : FnProbeResult.NoSignal), "Fn diagnostic must distinguish the absence of a signal from a different code");
                    }
                    foreach (bool dark in new[] { false, true }) {
                        using (var preview = new FnProbeWindow(delegate { }, dark)) {
                            preview.Show(form);
                            var previewSave = (Button)preview.Controls.Find("SaveFnProbe", true)[0];
                            Require(previewSave is TrayDialogButton, "Fn uses shared dialog button renderer");
                            for (int i = 0; i < 3; i++) {
                                preview.Observe(new Native.KbdData { vkCode = 0xFF, scanCode = 0x78, flags = 1 }, true);
                                preview.Observe(new Native.KbdData { vkCode = 0xFF, scanCode = 0x78, flags = 129 }, false);
                            }
                            using (var screenshot = new Bitmap(preview.Width, preview.Height)) {
                                preview.DrawToBitmap(screenshot, new Rectangle(Point.Empty, screenshot.Size));
                                Point origin = preview.PointToScreen(Point.Empty);
                                origin.Offset(-preview.Left, -preview.Top);
                                using (var client = screenshot.Clone(new Rectangle(origin, preview.ClientSize), screenshot.PixelFormat))
                                    client.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "fn-probe-" + (dark ? "dark" : "light") + ".png"));
                            }
                        }
                    }
                    Console.WriteLine("Fn first-run check, stored toggle and diagnostic outcomes PASS");
                    ToolStripMenuItem correction = (ToolStripMenuItem)menu.Items[10];
                    Require(correction.DropDownItems.Count == 5, "correction key options missing");
                    ToolStripMenuItem pause = (ToolStripMenuItem)correction.DropDownItems[0], ctrl = (ToolStripMenuItem)correction.DropDownItems[4];
                    Require(pause.Checked && !ctrl.Checked, "default correction key must be Pause");
                    ctrl.PerformClick(); Require(ctrl.Checked && !pause.Checked && correction.Text.EndsWith("Ctrl"), "correction key selection failed");
                    pause.PerformClick(); Require(pause.Checked && !ctrl.Checked, "correction key restore failed");
                    Require(menu.Font.SizeInPoints == 10F && menu.Font.FontFamily.Equals(SystemFonts.MenuFont.FontFamily), "menu font must be 10pt with system family");
                    foreach (bool dark in new[] { false, true }) {
                        menu.ForceDarkForTest = dark;
                        menu.Show(form, new Point(20, 20));
                        await Task.Delay(100);
                        Require(menu.Visible && Native.IsWindowVisible(menu.Handle), "menu hidden");
                        Require(menu.DarkForTest == (dark && !SystemInformation.HighContrast), "wrong theme");
                        if (!SystemInformation.HighContrast) Require(!menu.Region.IsVisible(0, 0) && menu.Region.IsVisible(10, 0), "menu corners not rounded");
                        foreach (ToolStripItem item in menu.Items) {
                            Require(menu.ClientRectangle.Contains(item.Bounds), "clipped row: " + item.Text + " menu=" + menu.ClientRectangle + " item=" + item.Bounds);
                            if (!(item is ToolStripSeparator)) Require(TextRenderer.MeasureText(item.Text, menu.Font).Width <= menu.Width - 40, "clipped label: " + item.Text);
                        }
                        for (int i = 1; i <= 4; i++) {
                            ToolStripMenuItem item = (ToolStripMenuItem)menu.Items[i];
                            bool before = item.Checked; item.PerformClick();
                            Require(item.Checked != before, "toggle stopped working");
                            item.PerformClick(); Require(item.Checked == before, "toggle restore failed");
                        }
                        menu.Show(form, new Point(20, 20));
                        menu.Items[1].Select();
                        using (Bitmap bitmap = new Bitmap(menu.Width, menu.Height)) {
                            menu.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
                            bitmap.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "menu-" + (dark ? "Dark" : "Light") + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                        }
                        menu.Close();
                        Console.WriteLine((dark ? "Dark" : "Light") + ": visible, labels, commands, check states PASS");
                    }
                    menu.ForceDarkForTest = null;
                    menu.Show(form, new Point(20, 20));
                    Require(menu.DarkForTest == (HintTheme.IsDark() && !SystemInformation.HighContrast), "automatic theme failed");
                    menu.Close(); Console.WriteLine("automatic Windows theme PASS");
                    ToolStripMenuItem startup = (ToolStripMenuItem)menu.Items[17];
                    Require(!startup.Checked && startup.Enabled, "isolated startup test must begin disabled");
                    startup.PerformClick(); Require(startup.Checked, "startup menu enable failed");
                    menu.Show(form, new Point(20, 20)); Require(startup.Checked, "startup state was not refreshed");
                    startup.PerformClick(); Require(!startup.Checked, "startup menu disable failed");
                    menu.Close(); Console.WriteLine("startup menu toggle and actual state refresh PASS");
                    ToolStripMenuItem excluded = (ToolStripMenuItem)menu.Items[5], custom = (ToolStripMenuItem)menu.Items[13];
                    Require(!excluded.Enabled && !custom.Enabled, "empty context commands must be disabled");
                    typeof(TrayApp).GetField("lastApp", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(app, "MenuFixture");
                    typeof(TrayApp).GetField("lastUnknownWord", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(app, "raskladfixture");
                    menu.Show(form, new Point(20, 20));
                    Require(excluded.Enabled && excluded.Text.Contains("MenuFixture") && custom.Enabled && custom.Text.Contains("raskladfixture"), "dynamic context labels failed");
                    excluded.PerformClick(); Require(excluded.Checked, "exclude command failed");
                    excluded.PerformClick(); Require(!excluded.Checked, "exclude restore failed");
                    Require(custom.DropDown is TrayMenu && custom.DropDownItems.Count >= 2, "dictionary spelling choices missing");
                    ToolStripMenuItem original = (ToolStripMenuItem)custom.DropDownItems[0];
                    original.PerformClick(); Require(app.HasCustomWordForTest("raskladfixture", false) && original.Checked, "dictionary add failed");
                    original.PerformClick(); Require(!app.HasCustomWordForTest("raskladfixture", false) && !original.Checked, "dictionary remove failed");
                    menu.Close();
                    typeof(TrayApp).GetField("lastUnknownWord", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(app, "сдфгву");
                    typeof(TrayApp).GetField("lastUnknownRussian", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(app, true);
                    menu.Show(form, new Point(20, 20));
                    ToolStripMenuItem converted = (ToolStripMenuItem)custom.DropDownItems[1];
                    Require(converted.Text == "claude (EN)", "other layout must be available even if the system dictionary does not know it");
                    // The click must use the offered spelling, not mutable lastUnknownWord.
                    typeof(TrayApp).GetField("lastUnknownWord", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(app, "другое");
                    converted.PerformClick();
                    Require(app.HasCustomWordForTest("claude", false) && !app.HasCustomWordForTest("сдфгву", true) && !app.HasCustomWordForTest("другое", true), "wrong spelling added");
                    string saved = Path.Combine(Path.GetTempPath(), "Rasklad-menu-" + Guid.NewGuid().ToString("N") + ".txt");
                    try {
                        object words = typeof(TrayApp).GetField("customWords", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(app);
                        typeof(TrayApp).GetMethod("SaveCustomWords", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new[] { (object)saved, words });
                        var loaded = (System.Collections.Generic.HashSet<string>)typeof(TrayApp).GetMethod("LoadCustomWords", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { saved });
                        Require(loaded.Contains("en\tclaude") && !loaded.Contains("ru\tсдфгву"), "selected spelling persistence failed");
                    } finally { if (File.Exists(saved)) File.Delete(saved); }
                    menu.Close();
                    typeof(TrayApp).GetField("lastUnknownWord", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(app, "claude");
                    typeof(TrayApp).GetField("lastUnknownRussian", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(app, false);
                    menu.Show(form, new Point(20, 20));
                    Require(((ToolStripMenuItem)custom.DropDownItems[0]).Checked && custom.DropDownItems[1].Text == "сдфгву (RU)", "saved state or reverse layout choice failed");
                    ((ToolStripMenuItem)custom.DropDownItems[0]).PerformClick();
                    Require(!app.HasCustomWordForTest("claude", false), "selected spelling removal failed");
                    menu.Close(); Console.WriteLine("dynamic app exclusion and dictionary commands PASS");
                } catch (Exception ex) { Console.Error.WriteLine(ex); result = 1; }
                finally { form.Close(); app.ExitThread(); }
            };
            form.Show(); Application.Run(app); form.Dispose(); return result;
        }
    }
}
