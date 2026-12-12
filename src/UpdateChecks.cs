using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace RaskladWindows {
    static class UpdateChecks {
        private static void Check(bool ok, string name) { if (!ok) throw new Exception(name); Console.WriteLine(name + " PASS"); }
        private static bool Rejects(Action action) { try { action(); return false; } catch (Exception) { return true; } }
        internal static int Run() {
            string work = Path.Combine(Path.GetTempPath(), "Rasklad-update-check-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(work);
            try {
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
