using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace RaskladWindows {
    sealed class AppUpdater : IDisposable {
        internal sealed class Release { internal Version Version; internal Uri Download; }
        internal const string Repository = "https://github.com/DK-custom/Rasklad-Windows";
        private const string DownloadPrefix = "/DK-custom/Rasklad-Windows/releases/download/";
        private readonly Timer timer = new Timer { Interval = 10000 };
        private readonly ToolStripMenuItem checkItem, automaticItem;
        private readonly Action exit, save;
        private readonly Func<Task<Release>> findLatest;
        private readonly Func<Release, bool> confirm;
        private readonly Func<Release, Task> install;
        private readonly Action<string> notify;
        private bool busy, disposed;
        private DateTime lastCheck = DateTime.MinValue;
        private Release available;
        internal bool Automatic = true;
        internal Action<string> AvailabilityChanged;
        internal void SetReleaseForTest(Release value) {
            if (!Program.TestMode) throw new InvalidOperationException("Test mode required");
            available = value; Refresh();
        }
        internal DateTime LastCheck { get { return lastCheck; } set { lastCheck = value; } }

        internal AppUpdater(TrayMenu menu, Action exit, Action save, Func<Task<Release>> findLatest = null,
            Func<Release, bool> confirm = null, Func<Release, Task> install = null, Action<string> notify = null) {
            this.exit = exit; this.save = save;
            this.findLatest = findLatest ?? FetchLatest;
            this.confirm = confirm ?? ConfirmInstall;
            this.install = install ?? Install;
            this.notify = notify ?? (message => MessageBox.Show(message, AppBranding.Name));
            menu.AddHeader(UiText.Get("Обновления", "Updates"));
            checkItem = new ToolStripMenuItem();
            checkItem.Click += async delegate { await Check(true); };
            automaticItem = new ToolStripMenuItem(UiText.Get("Проверять автоматически", "Check automatically"));
            automaticItem.Click += delegate { Automatic = !Automatic; Refresh(); save(); };
            menu.Items.Add(checkItem); menu.Items.Add(automaticItem);
            timer.Tick += async delegate {
                timer.Interval = 3600000;
                if (Automatic && DateTime.UtcNow - lastCheck >= TimeSpan.FromDays(1)) await Check(false);
            };
            Refresh();
        }
        internal void Start() { Refresh(); if (!Program.TestMode) timer.Start(); }
        private void Refresh() {
            if (disposed) return;
            checkItem.Enabled = !busy;
            checkItem.Text = busy ? UiText.Get("Обновление…", "Updating…") : available == null ?
                UiText.Get("Проверить обновления…", "Check for updates…") :
                UiText.Get("Обновить до ", "Update to ") + available.Version.ToString(3) + "…";
            automaticItem.Checked = Automatic;
            if (AvailabilityChanged != null) AvailabilityChanged(available == null ? null : available.Version.ToString(3));
        }
        internal static Release Parse(string json) {
            // Strict shape and URL validation: no arbitrary hosts, repository paths or executables.
            var data = new JavaScriptSerializer().DeserializeObject(json) as System.Collections.Generic.Dictionary<string, object>;
            object tag, assets, flag;
            if (data == null || !data.TryGetValue("tag_name", out tag) || !(tag is string) ||
                !data.TryGetValue("assets", out assets) || !(assets is object[]) ||
                data.TryGetValue("draft", out flag) && !Object.Equals(flag, false) ||
                data.TryGetValue("prerelease", out flag) && !Object.Equals(flag, false)) return null;
            string raw = (string)tag, versionText = raw.StartsWith("v", StringComparison.Ordinal) ? raw.Substring(1) : raw;
            Version version;
            if (!Version.TryParse(versionText, out version) || version.Build < 0 || version.Revision > 0) return null;
            string name = "Rasklad-" + version.ToString(3) + "-windows-x64-portable.zip";
            foreach (object asset in (object[])assets) {
                var entry = asset as System.Collections.Generic.Dictionary<string, object>;
                object n, link;
                if (entry == null || !entry.TryGetValue("name", out n) || !Object.Equals(n, name) ||
                    !entry.TryGetValue("browser_download_url", out link) || !(link is string)) continue;
                Uri url;
                if (Uri.TryCreate((string)link, UriKind.Absolute, out url) && url.Scheme == "https" &&
                    url.Host == "github.com" && url.IsDefaultPort && url.UserInfo.Length == 0 &&
                    url.Query.Length == 0 && url.Fragment.Length == 0 &&
                    url.AbsolutePath == DownloadPrefix + raw + "/" + name)
                    return new Release { Version = new Version(version.Major, version.Minor, version.Build, 0), Download = url };
            }
            return null;
        }
        internal static bool Newer(Version candidate, Version current) {
            return new Version(candidate.Major, candidate.Minor, Math.Max(0, candidate.Build), Math.Max(0, candidate.Revision)) >
                new Version(current.Major, current.Minor, Math.Max(0, current.Build), Math.Max(0, current.Revision));
        }
        internal static async Task Fetch(Uri uri, string path, long limit) {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(uri);
            request.UserAgent = "Rasklad-Windows/" + AppBranding.Version;
            request.Timeout = 20000; request.ReadWriteTimeout = 20000;
            request.AllowAutoRedirect = false;
            // GitHub release files redirect to its asset CDN. Validate each hop, including scheme.
            for (int redirects = 0; ; redirects++) {
                HttpWebRequest hop = request;
                // Async WebRequest does not honor Timeout for every phase: bound the entire hop.
                using (System.Threading.Timer timeout = new System.Threading.Timer(delegate { hop.Abort(); }, null, 60000, System.Threading.Timeout.Infinite))
                using (HttpWebResponse response = (HttpWebResponse)await request.GetResponseAsync()) {
                    int status = (int)response.StatusCode;
                    if (status == 301 || status == 302 || status == 303 || status == 307 || status == 308) {
                        Uri next;
                        if (redirects >= 4 || !Uri.TryCreate(request.RequestUri, response.Headers["Location"], out next) ||
                            next.Scheme != "https" || !next.IsDefaultPort || next.UserInfo.Length != 0 ||
                            (next.Host != "github.com" && next.Host != "release-assets.githubusercontent.com" && next.Host != "objects.githubusercontent.com"))
                            throw new IOException("Invalid update redirect");
                        request = (HttpWebRequest)WebRequest.Create(next);
                        request.UserAgent = "Rasklad-Windows/" + AppBranding.Version;
                        request.Timeout = 20000; request.ReadWriteTimeout = 20000; request.AllowAutoRedirect = false;
                        continue;
                    }
                    if (status != 200 || response.ContentLength > limit) throw new IOException("Invalid update response");
                    using (Stream input = response.GetResponseStream())
                    using (FileStream output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None)) {
                        byte[] buffer = new byte[65536]; int count; long total = 0;
                        while ((count = await input.ReadAsync(buffer, 0, buffer.Length)) > 0) {
                            total += count; if (total > limit) throw new IOException("Update is too large");
                            await output.WriteAsync(buffer, 0, count);
                        }
                    }
                    return;
                }
            }
        }
        private static async Task<Release> FetchLatest() {
            string temp = Path.Combine(Path.GetTempPath(), "Rasklad-release-" + Guid.NewGuid().ToString("N") + ".json");
            try {
                await Fetch(new Uri("https://api.github.com/repos/DK-custom/Rasklad-Windows/releases/latest"), temp, 1024 * 1024);
                Release release = Parse(File.ReadAllText(temp, Encoding.UTF8));
                if (release == null) throw new IOException("No compatible release");
                return release;
            } finally { try { File.Delete(temp); } catch (IOException) { } }
        }
        internal async Task Check(bool manual) {
            if (busy || disposed) return;
            busy = true; Refresh();
            try {
                if ((!manual || available == null) && !await RefreshRelease(manual)) return;
                if (!manual || disposed) return;
                Release found = available;
                if (found == null) {
                    notify(UiText.Get("Установлена последняя версия.", "You have the latest version."));
                } else if (confirm(found) && !disposed) {
                    await install(found);
                }
            } finally { busy = false; Refresh(); }
        }

        private async Task<bool> RefreshRelease(bool manual) {
            try {
                Release release = await findLatest();
                available = Newer(release.Version, new Version(AppBranding.Version)) ? release : null;
                return true;
            } catch (Exception) {
                DiagnosticLog.Write("update.check_failed");
                if (manual && !disposed) notify(UiText.Get("Не удалось проверить обновления. Попробуйте позже.", "Could not check for updates. Try again later."));
                return false;
            } finally {
                lastCheck = DateTime.UtcNow; if (!disposed) save();
            }
        }

        private static bool ConfirmInstall(Release release) {
            using (Form dialog = CreateConfirmation(AppBranding.Version, release.Version.ToString(3)))
                return dialog.ShowDialog() == DialogResult.OK;
        }

        internal static Form CreateConfirmation(string current, string next, bool? dark = null) {
            var palette = new UiPalette(dark ?? HintTheme.IsDark());
            var font = new Font(SystemFonts.MessageBoxFont.FontFamily, 10F);
            var dialog = new Form { Text = UiText.Get("Rasklad — обновление", "Rasklad — update"), Icon = AppBranding.WindowIcon,
                StartPosition = FormStartPosition.CenterScreen, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false,
                MinimizeBox = false, AutoScaleMode = AutoScaleMode.Font, Font = font, ClientSize = new Size(490, 164),
                Padding = new Padding(20, 16, 20, 16), BackColor = palette.Back, ForeColor = palette.Fore };
            dialog.Disposed += delegate { font.Dispose(); };
            var versions = new Label { Dock = DockStyle.Fill, Text = String.Format(UiText.Get(
                "Доступна версия {0}. Сейчас установлена {1}.\r\n\r\nУстановить обновление?",
                "Version {0} is available. Version {1} is installed.\r\n\r\nInstall the update?"), next, current) };
            var install = new TrayDialogButton(UiText.Get("Установить", "Install"), palette) { Name = "InstallUpdate", DialogResult = DialogResult.OK };
            var cancel = new TrayDialogButton(UiText.Get("Отмена", "Cancel"), palette) { Name = "CancelUpdate", DialogResult = DialogResult.Cancel };
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
            buttons.Controls.Add(install); buttons.Controls.Add(cancel);
            dialog.Controls.Add(versions); dialog.Controls.Add(buttons);
            dialog.CancelButton = cancel;
            dialog.ActiveControl = cancel;
            return dialog;
        }
        internal static void ExtractExecutable(string archive, string destination) {
            using (ZipArchive zip = ZipFile.OpenRead(archive)) {
                ZipArchiveEntry exe = null;
                foreach (ZipArchiveEntry entry in zip.Entries) if (entry.FullName == "Rasklad.exe") {
                    if (exe != null || entry.Length <= 0 || entry.Length > 32 * 1024 * 1024) throw new IOException("Invalid update executable");
                    exe = entry;
                }
                if (exe == null) throw new IOException("Update executable missing");
                // Never extract directories, personal data or paths supplied by an archive.
                using (Stream source = exe.Open())
                using (FileStream target = new FileStream(destination, FileMode.CreateNew)) {
                    byte[] buffer = new byte[65536]; int count; long total = 0;
                    while ((count = source.Read(buffer, 0, buffer.Length)) > 0) {
                        total += count;
                        if (total > 32 * 1024 * 1024 || total > exe.Length) throw new IOException("Invalid executable size");
                        target.Write(buffer, 0, count);
                    }
                    if (total != exe.Length) throw new IOException("Truncated executable");
                }
            }
        }
        private async Task Install(Release release) {
            string work = null; bool handedOff = false;
            try {
                string target = Application.ExecutablePath;
                work = Path.Combine(Path.GetDirectoryName(target), ".Rasklad-update-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(work);
                string zip = Path.Combine(work, "update.zip"), exe = Path.Combine(work, "Rasklad.exe");
                await Fetch(release.Download, zip, 64 * 1024 * 1024);
                await Task.Run(delegate { ExtractExecutable(zip, exe); ValidateExecutable(exe, target, release.Version); });
                if (disposed) return;
                Process.Start(new ProcessStartInfo(exe, "--apply-update " + Process.GetCurrentProcess().Id + " \"" + target + "\"") {
                    UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = work });
                handedOff = true; exit();
            } catch (Exception) {
                DiagnosticLog.Write("update.install_failed");
                if (!disposed) MessageBox.Show(UiText.Get("Обновление не установлено. Проверьте соединение, права на папку и подпись выпуска.",
                    "Update not installed. Check your connection, folder permissions and release signature."), AppBranding.Name, MessageBoxButtons.OK, MessageBoxIcon.Error);
            } finally {
                if (!handedOff && work != null) { try { Directory.Delete(work, true); } catch (IOException) { } }
            }
        }
        internal static void ValidateExecutable(string candidate, string current, Version expected) {
            if (new Version(FileVersionInfo.GetVersionInfo(candidate).FileVersion) != expected) throw new IOException("Wrong update version");
            using (X509Certificate2 ours = new X509Certificate2(X509Certificate.CreateFromSignedFile(current)))
            using (X509Certificate2 theirs = new X509Certificate2(X509Certificate.CreateFromSignedFile(candidate))) {
                if (!String.Equals(ours.Thumbprint, theirs.Thumbprint, StringComparison.OrdinalIgnoreCase) ||
                    DateTime.Now < theirs.NotBefore || DateTime.Now > theirs.NotAfter ||
                    !SignatureValid(candidate) || !SignatureValid(current)) throw new IOException("Update signature rejected");
            }
        }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct TrustFile { internal uint size; [MarshalAs(UnmanagedType.LPWStr)] internal string path; internal IntPtr file, subject; }
        [StructLayout(LayoutKind.Sequential)]
        private struct TrustData {
            internal uint size; internal IntPtr callback, sip; internal uint ui, revocation, choice;
            internal IntPtr info; internal uint action; internal IntPtr state, url; internal uint flags, context;
        }
        [DllImport("wintrust.dll", ExactSpelling = true)]
        private static extern int WinVerifyTrust(IntPtr window, ref Guid action, ref TrustData data);
        internal static bool SignatureValid(string path) {
            TrustFile file = new TrustFile { size = (uint)Marshal.SizeOf(typeof(TrustFile)), path = path };
            IntPtr ptr = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(TrustFile)));
            Guid action = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
            TrustData data = new TrustData { size = (uint)Marshal.SizeOf(typeof(TrustData)), ui = 2, choice = 1,
                info = ptr, action = 1, flags = 0x1000 | 0x2000 };
            try {
                Marshal.StructureToPtr(file, ptr, false);
                int result = WinVerifyTrust(new IntPtr(-1), ref action, ref data);
                // An exact signer match is required separately. Permit only its untrusted self-signed root,
                // never bad digests, unsigned files, expiry or other signature failures. No trust-store changes.
                return result == 0 || result == unchecked((int)0x800B0109);
            } finally {
                data.action = 2; WinVerifyTrust(new IntPtr(-1), ref action, ref data);
                Marshal.DestroyStructure(ptr, typeof(TrustFile)); Marshal.FreeHGlobal(ptr);
            }
        }
        internal static int Apply(string pidText, string target) {
            string self = Application.ExecutablePath, work = Path.GetDirectoryName(self);
            try {
                target = Path.GetFullPath(target);
                if (Path.GetFileName(target) != "Rasklad.exe" ||
                    !Path.GetFileName(work).StartsWith(".Rasklad-update-", StringComparison.Ordinal) ||
                    !String.Equals(Path.GetDirectoryName(work), Path.GetDirectoryName(target), StringComparison.OrdinalIgnoreCase))
                    throw new IOException("Invalid update destination");
                Version version = new Version(FileVersionInfo.GetVersionInfo(self).FileVersion);
                ValidateExecutable(self, target, version);
                if (!Newer(version, new Version(FileVersionInfo.GetVersionInfo(target).FileVersion)))
                    throw new IOException("Update is not newer");
                int pid; if (!Int32.TryParse(pidText, out pid) || pid == Process.GetCurrentProcess().Id) throw new IOException("Invalid update process");
                Process old = null;
                try { old = Process.GetProcessById(pid); } catch (ArgumentException) { }
                if (old != null) using (old) {
                    // The parent normally exits immediately after starting this helper.
                    try {
                        if (!old.HasExited && !String.Equals(old.MainModule.FileName, target, StringComparison.OrdinalIgnoreCase))
                            throw new IOException("Wrong update process");
                    } catch (InvalidOperationException) { if (!old.HasExited) throw; }
                    catch (System.ComponentModel.Win32Exception) { if (!old.HasExited) throw; }
                    if (!old.WaitForExit(30000))
                        throw new IOException("Application did not exit");
                }
                ValidateExecutable(self, target, version);
                string staged = Path.Combine(work, "replacement.exe");
                File.Copy(self, staged, false);
                ReplaceAndLaunch(staged, target, delegate { LaunchInstalled(target); });
                return 0;
            } catch (Exception) {
                MessageBox.Show(UiText.Get("Обновление не завершено. Рабочая копия сохранена; запустите Rasklad через ярлык.",
                    "Update not completed. Your working copy is preserved; start Rasklad using its shortcut."), AppBranding.Name);
                return 1;
            }
        }
        internal static void ReplaceAndLaunch(string staged, string target, Action launch) {
            string backup = target + ".update-backup";
            File.Replace(staged, target, backup, true);
            try { launch(); }
            catch { File.Replace(backup, target, null, true); throw; }
        }
        private static void LaunchInstalled(string target) {
            string shortcut = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Rasklad.lnk");
            // Use the user's permanent shortcut when it points to this copy; otherwise Explorer opens this EXE.
            bool valid = new StartupRegistration(shortcut, target).Enabled;
            Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"),
                "\"" + (valid ? shortcut : target) + "\"") { UseShellExecute = true, WindowStyle = ProcessWindowStyle.Hidden });
        }
        public void Dispose() { disposed = true; timer.Dispose(); }
    }
}
