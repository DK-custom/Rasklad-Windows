using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace RaskladWindows {
    static class UpdateChecks {
        private static void Check(bool ok, string name) { if (!ok) throw new Exception(name); Console.WriteLine(name + " PASS"); }
        private static bool Rejects(Action action) { try { action(); return false; } catch (Exception) { return true; } }
        private static void CheckManualFlow() {
            var release = new AppUpdater.Release { Version = new Version(99, 1, 0, 0) };
            string commandText = UiText.Get("Проверить обновления", "Check for updates");
            string installText = UiText.Get("Установить обновление", "Install update");
            int checks = 0, prompts = 0, installs = 0, messages = 0, saves = 0;
            bool approve = false;
            AppUpdater active = null;
            using (var menu = new TrayMenu())
            using (var updater = new AppUpdater(menu, delegate { }, delegate { saves++; },
                () => { checks++; return Task.FromResult(release); },
                found => {
                    Check(Object.ReferenceEquals(found, release), "dialog offers the exact release from the check");
                    prompts++;
                    active.Check(false).GetAwaiter().GetResult(); // A timer tick during confirmation cannot replace the offer.
                    return approve;
                },
                found => { if (Object.ReferenceEquals(found, release)) installs++; return Task.FromResult(0); },
                message => { messages++; })) {
                active = updater;
                ToolStripItem command = menu.Items[1];
                Check(command.Text == commandText, "initial update check menu label");
                bool badge = false;
                updater.AvailabilityChanged = available => badge = available;
                updater.Check(true).GetAwaiter().GetResult();
                Check(checks == 1 && prompts == 1 && installs == 0 && messages == 0 && saves == 1 && badge,
                    "manual check offers install immediately; cancel avoids download and keeps the badge");
                Check(command.Enabled && command.Text == commandText, "cancel keeps the update check menu label");
                approve = true;
                updater.Check(true).GetAwaiter().GetResult();
                Check(checks == 1 && prompts == 2 && installs == 1 && saves == 1, "cached offer installs only with confirmation and without checking again");
            }
            checks = prompts = installs = messages = 0;
            using (var menu = new TrayMenu())
            using (var updater = new AppUpdater(menu, delegate { }, delegate { }, () => { checks++; return Task.FromResult(release); },
                found => { prompts++; return true; }, found => { installs++; return Task.FromResult(0); }, message => { messages++; })) {
                bool badge = false;
                updater.AvailabilityChanged = available => badge = available;
                updater.Check(false).GetAwaiter().GetResult();
                Check(checks == 1 && prompts == 0 && installs == 0 && messages == 0 && badge && menu.Items[1].Text == installText,
                    "background update check changes the label without prompting or installing");
                menu.Items[2].PerformClick();
                Check(!updater.Automatic && menu.Items[1].Text == commandText, "turning off automatic checks restores the check label");
            }
            checks = prompts = installs = 0;
            using (var menu = new TrayMenu())
            using (var updater = new AppUpdater(menu, delegate { }, delegate { }, () => { checks++; return Task.FromResult(release); },
                found => { prompts++; return Object.ReferenceEquals(found, release); },
                found => { if (Object.ReferenceEquals(found, release)) installs++; return Task.FromResult(0); }, message => { throw new Exception(message); })) {
                updater.Check(true).GetAwaiter().GetResult();
                Check(checks == 1 && prompts == 1 && installs == 1, "one manual check can directly install a newly found update");
            }
            foreach (bool failed in new[] { false, true }) {
                string notice = null;
                using (var menu = new TrayMenu())
                using (var updater = new AppUpdater(menu, delegate { }, delegate { }, () => {
                    if (failed) throw new IOException("fixture network failure");
                    return Task.FromResult(new AppUpdater.Release { Version = new Version(AppBranding.Version) });
                }, found => { throw new Exception("must not ask to install"); },
                    found => { throw new Exception("must not install"); }, message => { notice = message; })) {
                    updater.Check(true).GetAwaiter().GetResult();
                    string expected = failed ? UiText.Get("Не удалось проверить обновления. Попробуйте позже.", "Could not check for updates. Try again later.") :
                        UiText.Get("Установлена последняя версия.", "You have the latest version.");
                    Check(notice == expected, failed ? "failed check reports error" : "current version requires no confirmation");
                }
            }
        }

        internal static int Dialog() {
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            try {
                foreach (bool dark in new[] { false, true }) {
                    using (Form dialog = AppUpdater.CreateConfirmation("1.9.12", "1.9.13", dark)) {
                        var install = (Button)dialog.Controls.Find("InstallUpdate", true)[0];
                        var cancel = (Button)dialog.Controls.Find("CancelUpdate", true)[0];
                        Check(install is TrayDialogButton && cancel is TrayDialogButton && dialog.CancelButton == cancel,
                            "update confirmation uses shared buttons and Esc cancels");
                        dialog.Shown += delegate {
                            dialog.BeginInvoke((Action)delegate {
                                using (var frame = new Bitmap(dialog.Width, dialog.Height)) {
                                    dialog.DrawToBitmap(frame, new Rectangle(Point.Empty, frame.Size));
                                    Point origin = dialog.PointToScreen(Point.Empty);
                                    origin.Offset(-dialog.Left, -dialog.Top);
                                    using (var client = frame.Clone(new Rectangle(origin, dialog.ClientSize), frame.PixelFormat))
                                        client.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "update-dialog-" + (dark ? "dark" : "light") + ".png"));
                                }
                                if (dark) cancel.PerformClick(); else install.PerformClick();
                            });
                        };
                        Check(dialog.ShowDialog() == (dark ? DialogResult.Cancel : DialogResult.OK), dark ? "Cancel rejects update" : "Install confirms update");
                    }
                }
                using (Form closing = AppUpdater.CreateConfirmation("1.9.12", "1.9.13")) {
                    closing.Shown += delegate { closing.BeginInvoke((Action)closing.Close); };
                    Check(closing.ShowDialog() == DialogResult.Cancel, "closing dialog cancels update");
                }
                return 0;
            } catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        }
        internal static int Run(bool checkSignatures = true) {
            string work = Path.Combine(Path.GetTempPath(), "Rasklad-update-check-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(work);
            try {
                CheckManualFlow();
                string filename = "Rasklad-1.2.3-windows-x64-portable.zip";
                Func<string, string> json = delegate(string url) {
                    return new JavaScriptSerializer().Serialize(new { tag_name = "v1.2.3", assets = new[] { new { name = filename, browser_download_url = url } } });
                };
                string good = AppUpdater.Repository + "/releases/download/v1.2.3/" + filename;
                AppUpdater.Release release = AppUpdater.Parse(json(good));
                Check(release != null && release.Version == new Version(1, 2, 3, 0), "release parsing");
                foreach (string url in new[] { good.Replace("https:", "http:"), good.Replace("github.com", "github.com.evil.example"),
                    good.Replace("Rasklad-Windows/", "other/"), good + "?token=x", good.Replace("v1.2.3/", "v9/"),
                    good.Replace("https://", "https://evil@"), good.Replace("github.com", "github.com:444") })
                    Check(AppUpdater.Parse(json(url)) == null, "untrusted URL rejected");
                Check(AppUpdater.Parse("{}") == null && Rejects(delegate { AppUpdater.Parse("not json"); }), "bad metadata rejected");
                Check(AppUpdater.Newer(new Version(1, 10, 0, 0), new Version(1, 9, 9, 0)) &&
                    !AppUpdater.Newer(new Version(1, 2, 3, 0), new Version(1, 2, 3, 0)) &&
                    !AppUpdater.Newer(new Version(1, 9, 1, 0), new Version(1, 9, 1)) &&
                    AppUpdater.Newer(new Version(1, 9, 1), new Version(1, 0, 33, 5)), "numeric versions and Windows migration");
                string zip = Path.Combine(work, "test.zip"), output = Path.Combine(work, "extracted.exe");
                using (ZipArchive archive = ZipFile.Open(zip, ZipArchiveMode.Create)) {
                    using (StreamWriter writer = new StreamWriter(archive.CreateEntry("../Rasklad-settings.txt").Open())) writer.Write("bad");
                    using (StreamWriter writer = new StreamWriter(archive.CreateEntry("Rasklad.exe").Open())) writer.Write("fixture");
                }
                AppUpdater.ExtractExecutable(zip, output);
                Check(File.ReadAllText(output) == "fixture" && !File.Exists(Path.Combine(Path.GetDirectoryName(work), "Rasklad-settings.txt")), "archive extracts executable only");
                File.Delete(zip); File.Delete(output);
                using (ZipArchive archive = ZipFile.Open(zip, ZipArchiveMode.Create)) {
                    archive.CreateEntry("Rasklad.exe"); archive.CreateEntry("Rasklad.exe");
                }
                Check(Rejects(delegate { AppUpdater.ExtractExecutable(zip, output); }), "duplicate executable rejected");
                string target = Path.Combine(work, "target.exe"), staged = Path.Combine(work, "staged.exe");
                File.WriteAllText(target, "old"); File.WriteAllText(staged, "new");
                AppUpdater.ReplaceAndLaunch(staged, target, delegate { Check(File.ReadAllText(target) == "new", "replacement before launch"); });
                Check(File.ReadAllText(target + ".update-backup") == "old", "old executable backup");
                File.WriteAllText(staged, "bad-launch");
                Check(Rejects(delegate { AppUpdater.ReplaceAndLaunch(staged, target, delegate { throw new IOException("fixture launch error"); }); }) &&
                    File.ReadAllText(target) == "new", "failed launch rolls back");
                if (!checkSignatures) {
                    Console.WriteLine("Update flow, metadata, archive and rollback checks PASS");
                    return 0;
                }
                string self = Application.ExecutablePath, tampered = Path.Combine(work, "tampered.exe");
                Version version = new Version(FileVersionInfo.GetVersionInfo(self).FileVersion);
                AppUpdater.ValidateExecutable(self, self, version);
                Check(true, "self-signed matching executable accepted");
                Check(Rejects(delegate { AppUpdater.ValidateExecutable(self, self, new Version(99, 0, 0, 0)); }), "wrong version rejected");
                File.Copy(self, tampered);
                using (FileStream file = new FileStream(tampered, FileMode.Open, FileAccess.ReadWrite)) {
                    file.Position = 1024; int b = file.ReadByte(); file.Position = 1024; file.WriteByte((byte)(b ^ 1));
                }
                Check(!AppUpdater.SignatureValid(tampered), "modified signed executable rejected");
                string other = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "System32", "notepad.exe");
                Check(Rejects(delegate { AppUpdater.ValidateExecutable(other, self, new Version(FileVersionInfo.GetVersionInfo(other).FileVersion)); }), "different publisher rejected");
                Console.WriteLine("update checks PASS"); return 0;
            } catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
            finally { Directory.Delete(work, true); }
        }
        internal static int Network() {
            string work = Path.Combine(Path.GetTempPath(), "Rasklad-network-check-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(work);
            try {
                string json = Path.Combine(work, "release.json"), zip = Path.Combine(work, "release.zip"), exe = Path.Combine(work, "Rasklad.exe");
                AppUpdater.Fetch(new Uri("https://api.github.com/repos/DK-custom/Rasklad-Windows/releases/latest"), json, 1024 * 1024).GetAwaiter().GetResult();
                AppUpdater.Release release = AppUpdater.Parse(File.ReadAllText(json));
                Check(release != null, "live GitHub metadata");
                AppUpdater.Fetch(release.Download, zip, 64 * 1024 * 1024).GetAwaiter().GetResult();
                AppUpdater.ExtractExecutable(zip, exe);
                AppUpdater.ValidateExecutable(exe, Application.ExecutablePath, release.Version);
                Check(true, "live release download and signature " + release.Version);
                return 0;
            } catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
            finally { Directory.Delete(work, true); }
        }
    }
}
