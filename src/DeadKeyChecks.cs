using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RaskladWindows {
    static class DeadKeyChecks {
        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnloadKeyboardLayout(IntPtr layout);

        private static void Require(bool ok, string name) {
            if (!ok) throw new Exception(name);
            Console.WriteLine(name + " PASS");
        }

        private static IntPtr[] Layouts() {
            var layouts = new IntPtr[Native.GetKeyboardLayoutList(0, null)];
            return layouts.Take(Native.GetKeyboardLayoutList(layouts.Length, layouts)).ToArray();
        }

        internal static int Run() {
            Application.EnableVisualStyles();
            int result = 1;
            using (var fixture = new Form { Text = "Rasklad US-International test", ClientSize = new Size(320, 70), TopMost = true }) {
                fixture.Shown += async delegate {
                    await Task.Delay(180);
                    IntPtr previous = Native.GetKeyboardLayout(0), layout = IntPtr.Zero;
                    IntPtr[] before = Layouts();
                    var keys = new byte[256];
                    var text = new StringBuilder(8);
                    try {
                        fixture.Activate();
                        Require(Native.GetForegroundWindow() == fixture.Handle, "US-International fixture has focus");
                        layout = Native.LoadKeyboardLayout("00020409", 0x80); // KLF_NOTELLSHELL; never change user language settings.
                        Require(layout != IntPtr.Zero, "US-International layout loaded");
                        Func<uint, uint, int> translateNormally = delegate(uint vk, uint scan) {
                            text.Clear();
                            return Native.ToUnicodeEx(vk, scan, keys, text, text.Capacity, 0, layout);
                        };
                        translateNormally(0x20, 0x39); // Clear any pending dead key owned by this fixture.
                        Require(translateNormally(0xDE, 0x28) < 0 && translateNormally(0x45, 0x12) == 1 && text[0] == '\u00e9',
                            "Windows composes acute e in US-International");
                        Require(TrayApp.Translate(0xDE, 0x28, keys, layout) == '\0', "Rasklad leaves the dead key to Windows");
                        Require(translateNormally(0x45, 0x12) == 1 && text[0] == 'e', "reading a dead key does not arm an accent");
                        Require(translateNormally(0xDE, 0x28) < 0, "Windows arms an accent on actual translation");
                        TrayApp.Translate(0x45, 0x12, keys, layout);
                        Require(translateNormally(0x45, 0x12) == 1 && text[0] == '\u00e9', "reading a letter does not consume the pending accent");
                        keys[0x10] = 0x80; // Shift + the apostrophe key is a dead double quote.
                        Require(TrayApp.Translate(0xDE, 0x28, keys, layout) == '\0', "Rasklad leaves the dead double quote to Windows");
                        Require(translateNormally(0xDE, 0x28) < 0, "Windows arms a diaeresis on actual translation");
                        keys[0x10] = 0;
                        TrayApp.Translate(0x55, 0x16, keys, layout);
                        Require(translateNormally(0x55, 0x16) == 1 && text[0] == '\u00fc', "reading a letter preserves the pending diaeresis");
                        result = 0;
                    } catch (Exception ex) { Console.Error.WriteLine(ex); }
                    finally {
                        if (layout != IntPtr.Zero) {
                            Array.Clear(keys, 0, keys.Length);
                            Native.ToUnicodeEx(0x20, 0x39, keys, text, text.Capacity, 0, layout);
                            Native.ActivateKeyboardLayout(previous, 0);
                            if (!before.Contains(layout) && Layouts().Contains(layout) && !UnloadKeyboardLayout(layout)) {
                                Console.Error.WriteLine("Could not unload the temporary test layout: " + Marshal.GetLastWin32Error());
                                result = 1;
                            }
                        }
                        if (!new System.Collections.Generic.HashSet<IntPtr>(before).SetEquals(Layouts())) {
                            Console.Error.WriteLine("Input layout list changed during the test"); result = 1;
                        } else Console.WriteLine("Original input layout list preserved PASS");
                        fixture.Close();
                    }
                };
                Application.Run(fixture);
            }
            return result;
        }
    }
}
