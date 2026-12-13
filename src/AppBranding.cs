using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

[assembly: AssemblyTitle("Rasklad")]
[assembly: AssemblyProduct("Rasklad")]
[assembly: AssemblyDescription("Русско-английская раскладка и правописание Windows")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.9.12.0")]

namespace RaskladWindows {
    static class AppBranding {
        internal const string Name = "Rasklad";
        internal static string Version {
            get {
                AssemblyFileVersionAttribute file = (AssemblyFileVersionAttribute)Attribute.GetCustomAttribute(
                    typeof(AppBranding).Assembly, typeof(AssemblyFileVersionAttribute));
                return file == null ? "?" : new System.Version(file.Version).ToString(3);
            }
        }
        internal static readonly Icon TrayIcon = LoadIcon(SystemInformation.SmallIconSize, "Tray.Icon");
        internal static readonly Icon UpdateTrayIcon = CreateUpdateTrayIcon();
        internal static readonly Icon WindowIcon = LoadIcon(SystemInformation.IconSize);
        [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr icon);
        private static Icon CreateUpdateTrayIcon() {
            using (Bitmap bitmap = TrayIcon.ToBitmap()) {
                using (Graphics g = Graphics.FromImage(bitmap)) {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    float s = bitmap.Width, x = s * .72F, y = bitmap.Height * .27F, radius = s * .23F;
                    using (Brush background = new SolidBrush(Color.FromArgb(69, 47, 153))) g.FillEllipse(background, x - radius, y - radius, radius * 2, radius * 2);
                    using (Pen arrow = new Pen(Color.White, Math.Max(1F, s * .075F))) {
                        arrow.StartCap = arrow.EndCap = LineCap.Round; arrow.LineJoin = LineJoin.Round;
                        g.DrawLine(arrow, x, y + s * .12F, x, y - s * .12F);
                        g.DrawLines(arrow, new[] { new PointF(x - s * .09F, y - s * .02F), new PointF(x, y - s * .12F), new PointF(x + s * .09F, y - s * .02F) });
                    }
                }
                IntPtr handle = bitmap.GetHicon();
                try { using (Icon temporary = Icon.FromHandle(handle)) return (Icon)temporary.Clone(); }
                finally { DestroyIcon(handle); }
            }
        }
        private static Icon LoadIcon(Size size, string resource = "App.Icon") {
            using (Stream stream = typeof(AppBranding).Assembly.GetManifestResourceStream(resource)) {
                if (stream == null) throw new InvalidOperationException(UiText.Get("Значок Rasklad не найден в приложении.", "The Rasklad icon is missing from the application."));
                return new Icon(stream, size);
            }
        }
        internal static void Check() {
            using (Stream stream = typeof(AppBranding).Assembly.GetManifestResourceStream("Tray.Icon"))
            using (BinaryReader reader = new BinaryReader(stream)) {
                int[] sizes = { 16, 20, 24, 32, 40, 48, 64, 256 };
                if (reader.ReadUInt16() != 0 || reader.ReadUInt16() != 1 || reader.ReadUInt16() != sizes.Length)
                    throw new Exception("Invalid dedicated tray ICO header");
                foreach (int size in sizes) {
                    int width = reader.ReadByte(), height = reader.ReadByte();
                    reader.ReadUInt16(); int planes = reader.ReadUInt16(), bpp = reader.ReadUInt16();
                    uint length = reader.ReadUInt32(), offset = reader.ReadUInt32();
                    if ((width == 0 ? 256 : width) != size || (height == 0 ? 256 : height) != size ||
                        planes != 1 || bpp != 32 || offset + length > stream.Length)
                        throw new Exception("Tray ICO frame invalid: " + size);
                }
            }
            using (Icon original = LoadIcon(SystemInformation.SmallIconSize))
            using (Bitmap expected = original.ToBitmap())
            using (Bitmap actual = TrayIcon.ToBitmap()) {
                if (expected.Size != actual.Size) throw new Exception("Tray icon size changed");
                for (int y = 0; y < actual.Height; y++) for (int x = 0; x < actual.Width; x++)
                    if (actual.GetPixel(x, y) != expected.GetPixel(x, y)) throw new Exception("Original Rasklad artwork changed");
                actual.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Rasklad-tray-preview.png"));
            }
            Console.WriteLine("dedicated tray ICO: 8 frames, 32bpp, original purple artwork unchanged PASS");
            AssemblyProductAttribute product = (AssemblyProductAttribute)Attribute.GetCustomAttribute(typeof(AppBranding).Assembly, typeof(AssemblyProductAttribute));
            if (product == null || product.Product != Name) throw new Exception("Product name mismatch");
            foreach (Icon icon in new[] { TrayIcon, WindowIcon }) {
                using (Bitmap bitmap = icon.ToBitmap()) {
                    if (bitmap.Width < 16 || bitmap.GetPixel(0, 0).A != 0 || bitmap.GetPixel(bitmap.Width / 2, bitmap.Height / 2).A == 0)
                        throw new Exception("Rasklad icon transparency or content invalid");
                    int left = bitmap.Width, right = -1;
                    for (int y = 0; y < bitmap.Height; y++) for (int x = 0; x < bitmap.Width; x++)
                        if (bitmap.GetPixel(x, y).A > 16) { left = Math.Min(left, x); right = Math.Max(right, x); }
                    if (left > 1 || right < bitmap.Width - 2) throw new Exception("Icon has excessive transparent margins");
                }
            }
            Console.WriteLine("Rasklad product and transparent tray/window icons PASS");
        }
    }
}
