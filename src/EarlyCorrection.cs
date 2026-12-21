using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace RaskladWindows {
    static class EarlyCorrection {
        internal static void RestoreWord(List<KeyStroke> word, StringBuilder recent, UndoRecord record, string text, string replaced, IntPtr layout) {
            word.Clear();
            int language = unchecked((ushort)layout.ToInt64());
            for (int i = 0; i < record.earlyKeys.Length; i++) {
                KeyStroke key = record.earlyKeys[i];
                word.Add(new KeyStroke { vk = key.vk, scan = key.scan, keyboardState = key.keyboardState,
                    language = language, character = text[i] });
            }
            if (recent.ToString().EndsWith(replaced, StringComparison.Ordinal))
                recent.Remove(recent.Length - replaced.Length, replaced.Length).Append(text);
        }
        internal static bool Allowed(string source, bool known, bool sourceKnown, bool? hasPrefix, bool refused) {
            if (!known || sourceKnown || hasPrefix != false || refused || String.IsNullOrEmpty(source) || source.Length < 4) return false;
            foreach (char c in source) if (!Char.IsLetter(c)) return false;
            return true;
        }
        internal static bool SameWord(LearningFrame before, LearningFrame after, string source) {
            return before != null && after != null && before.Field == after.Field && before.Text == after.Text &&
                before.Start == after.Start && before.Length == 0 && after.Length == 0 &&
                after.WordAt(after.Start - source.Length, source);
        }
    }

    static class WordCompletions {
        internal static async Task<bool?> HasPrefix(string prefix, bool russian) {
            Task<bool?> query = Task.Run(async delegate {
                try {
                    Type type = Type.GetType("Windows.Data.Text.TextPredictionGenerator, Windows.Data.Text, ContentType=WindowsRuntime", true);
                    object generator = Activator.CreateInstance(type, new object[] { russian ? "ru-RU" : "en-US" });
                    string resolved = (string)type.GetProperty("ResolvedLanguage").GetValue(generator, null);
                    if ((bool)type.GetProperty("LanguageAvailableButNotInstalled").GetValue(generator, null) ||
                        !resolved.StartsWith(russian ? "ru" : "en", StringComparison.OrdinalIgnoreCase)) return (bool?)null;
                    object operation = type.GetMethod("GetCandidatesAsync", new[] { typeof(string) }).Invoke(generator, new object[] { prefix });
                    Type extensions = Assembly.LoadFrom(Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(), "System.Runtime.WindowsRuntime.dll"))
                        .GetType("System.WindowsRuntimeSystemExtensions", true);
                    MethodInfo convert = null;
                    foreach (MethodInfo method in extensions.GetMethods()) {
                        if (method.Name != "AsTask" || !method.IsGenericMethodDefinition || method.GetGenericArguments().Length != 1 || method.GetParameters().Length != 1) continue;
                        Type parameter = method.GetParameters()[0].ParameterType;
                        if (parameter.IsGenericType && parameter.GetGenericTypeDefinition().FullName == "Windows.Foundation.IAsyncOperation`1") { convert = method; break; }
                    }
                    if (convert == null) return (bool?)null;
                    var task = (Task<IReadOnlyList<string>>)convert.MakeGenericMethod(typeof(IReadOnlyList<string>)).Invoke(null, new[] { operation });
                    foreach (string candidate in await task.ConfigureAwait(false))
                        if (candidate.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return (bool?)true;
                    return (bool?)false;
                } catch (Exception) { return (bool?)null; }
            });
            return await Task.WhenAny(query, Task.Delay(350)).ConfigureAwait(false) == query ? await query.ConfigureAwait(false) : null;
        }
    }
}
