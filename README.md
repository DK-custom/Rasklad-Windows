# Rasklad for Windows — Russian/English keyboard layout switcher

**English** · [Русский](README.ru.md)

A free, open-source **Punto Switcher alternative for Windows 10/11**. Rasklad automatically switches the Russian and English keyboard layouts, fixes text typed in the wrong layout, corrects small typos and accidental Caps Lock, and works offline with Windows spelling dictionaries.

**[Download the latest Windows installer or portable ZIP](https://github.com/DK-custom/Rasklad-Windows/releases/latest)**

The latest Windows release is **1.9.12**. See [CHANGELOG.md](CHANGELOG.md) for details.

The Windows application is developed separately from [Rasklad for macOS](https://github.com/DK-custom/Rasklad-MacOS). Releases and platform-specific shortcuts are independent.

## Features

- **Automatic RU ↔ EN layout correction:** `ghbdtn` → `привет` after a word boundary. Short and ambiguous words use additional language rules.
- **Phrase chains and common expressions:** resolve up to four ambiguous words together, including `nfr rfr yfib` → `так как наши`. Lowercase short words can switch within an English phrase (`apple b google` → `apple и google`); capital names such as `plan B` are preserved.
- **Conservative typo correction:** preserve unfamiliar terms and inflected forms (`кейсы`, `пайплайны`, `tokens`), rather than changing them to similar dictionary words or singular forms. Candidate acceptance uses keyboard-neighbor and edit checks; spelling results still depend on the Windows dictionaries.
- **Expanded short English words and model designations:** `фшк` → `air`, `ь6` → `m6`, `ф4` → `a4`. Keep letters and digits together; preserve Latin `x5`/`i7` and Russian `в5`. Other short models use English phrase context.
- **Trailing punctuation:** `cegth,` → `супер,`, `руддщ,` → `hello,`; dictionary-confirmed final Russian letters still work (`uhb,` → `гриб`, `j,` → `об`).
- **Phrase-aware short words:** preserve Russian abbreviations `шт` and `рук` without English context. The next word can resolve a deferred pair: `шт ерут` → `in then`, `руку цу пщ` → `here we go`. Russian phrases defer ambiguous short candidates; lowercase Russian targets inside English phrases can switch immediately. Manual correction still works.
- **Tabular abbreviations and units:** protect `руб`, `упак`, `компл`, `табл`, `кг` and other listed abbreviations from automatic layout, typo and case changes. Preserve them after numbers; English phrase context permits only a dictionary-confirmed layout conversion. Punctuation, manual correction and explicit personal replacement rules are preserved.
- **Typo and case correction**, including mixed-layout words such as `cvj;ешь` → `сможешь`.
- **Whole-word spelling correction:** hyphens and apostrophes stay inside words (`well-knwon` → `well-known`, `don'tt` → `don't`); surrounding punctuation is preserved. Russian corrections include `лючек` → `лючок`. Valid dictionary forms are left unchanged.
- **Copilot or Pause/Break:** convert selected text, manually convert a word, or undo the last correction. Repeated presses switch the same word or selection back and forth, including immediately after a space. The clipboard is not used.
- **Configurable correction key:** under **Keys → Correction key**, choose Copilot / Break (default), Left/Right Alt or Left/Right Ctrl. Copilot remains an independent option. Alt/Ctrl trigger correction only on a standalone tap and release; chords retain their usual behavior.
- **Fn layout switching:** a single Fn press switches RU ↔ EN directly when those are the only two loaded layouts. Other configurations use the Windows input switcher (Win+Space), preserving its input-method order. Existing text and selection remain unchanged, including when no text field has focus. Requires a compatible keyboard that reports a supported standalone Fn event (`VK=255`, extended scan code `E0 63` as observed on ThinkPad or `E0 78` as reported on Maibenben). Fn combinations keep their original functions.
- **Fn learning:** tap Fn three times and select **Save Fn**. Rasklad learns its separate `VK=FF` keyboard event for this computer. If no Fn event appears, right Shift or right Ctrl can confirm that the check is receiving input. If Fn was already enabled in an older version, turn it off and back on once.
- **Punctuation spacing:** `word ,` → `word,`. Copilot restores the removed space once. Double spaces, opening brackets and dashes are preserved.
- **Code and password protection:** recognized password fields, excluded applications, terminals, code editors and Markdown code are skipped.
- **Personal dictionary and application exceptions.** The **Accept spelling** submenu offers the original word, the other layout and Windows spelling suggestions; select a spelling to add it, or select a checked spelling to remove it. Repeated undo/redo of the same correction does not train the dictionary.
- **Automatic personal vocabulary:** unfamiliar words with at least four letters become recognized after three uses across at least two days. Only complete words left uncorrected are counted; neighboring-key runs are rejected. Observations are stored in `Rasklad-personal.txt` next to the executable. Unconfirmed observations reset after 30 days, and words expire after 180 days without use. Undo or manual correction removes the word from this vocabulary.
- **English and Russian interface**, selected from the Windows display language at startup. Other display languages use English. The menu language is independent of the active keyboard layout.
- **Caret-anchored hints**, light/dark themes, rounded tray menu sections and a 10 pt menu font.
- **Start with Windows** toggle in the tray menu, compatible with the installer's per-user startup shortcut.
- **Updates from the tray menu:** optional daily GitHub checks; install on request after verifying the version, file integrity and the same signing certificate. Personal data stays in place; Windows trust stores are not changed.
- **Offline IT dictionary:** FOLDOC (~15,000 English terms) and Russian IT terms.

Typed text is not sent anywhere or written to the diagnostic log. Rasklad does not add spelling underlines to arbitrary applications; existing underlines belong to the editor itself.

In 1.9.16, **Diagnostic log** can include counts and the slowest keyboard callback time, without text or key codes. If Rasklad stops responding to keys, use **Restore keyboard handling** in the tray menu.

With automatic update checks enabled, Rasklad contacts GitHub once a day. An upward arrow on the tray icon and a version tooltip indicate an available update. Turn checking off under **Updates → Check automatically**. In 1.9.13, downloading a release requires choosing **Install** in the confirmation dialog.

## Requirements

- Windows 10 (build 18362+) or Windows 11, x64 compatible.
- .NET Framework 4.8 or newer.
- Windows Russian (`ru-RU`) and English (`en-US`) spelling tools installed.

## Install

1. Download the Windows x64 installer from [Releases](https://github.com/DK-custom/Rasklad-Windows/releases/latest).
2. Choose startup and desktop shortcuts if needed. Installation is per-user, without administrator rights, under `%LOCALAPPDATA%\Programs\Rasklad`.
3. Start Rasklad and right-click its tray icon. Enable **Use the Copilot key** or **Fn — switch RU / EN** under **Keys** if supported by your keyboard.

Close Punto Switcher or other keyboard conversion utilities before using Rasklad to avoid competing input hooks.

**Portable:** extract the ZIP into a writable folder and run `Rasklad.exe`. Keep the entire folder when moving it.

### Updates and uninstalling

In 1.9.13, use **Updates → Check for updates…** and choose **Install** in the same dialog if a new version is found. The signed portable release replaces only the EXE, saves the previous EXE as `Rasklad.exe.update-backup` and restarts the application. Unsigned CI packages and releases signed by another certificate are rejected. Unsigned running builds cannot use this update path.

For a manual installer update, exit Rasklad first. The installer keeps settings and personal dictionary files during upgrades and uninstalling. An older copy in a custom folder is not migrated automatically.

Files beside `Rasklad.exe`:

- `Rasklad-settings.txt` — settings;
- `Rasklad-words.txt` — personal words;
- `Rasklad-exclusions.txt` — excluded applications;
- `Rasklad-replacements.txt` — optional custom replacement rules;
- `Rasklad-learning.txt` — local observations and learned replacement rules;
- `Rasklad-diagnostics.log` — diagnostic event metadata, without typed text.

### Learning manual corrections

A verified manual correction creates a rule immediately when the source has at least four letters and is unknown in its language. Known words need two identical corrections in separate occurrences. Copilot/Break, whole-word selections and verified complete deletion/retyping are supported. Partial edits and repeated toggles do not train rules. An unselected unfinished word waits for a confirming space; continuing the word cancels the observation. Undo, including immediate Ctrl+Z, revokes it.

Learned layout corrections and confirmed personal vocabulary can apply before a space, from four letters. The source must be unknown and system predictions must indicate no longer word beginning with it. The field, caret and text are checked again before replacement. If prediction is unavailable, correction waits for the word boundary. Undo restores the unfinished word and pauses automatic correction until that word ends.

Source words with 1–3 letters, including `a`, `an` and `the`, use exact source case, up to two preceding words and the following word when visible. After two manual `an book` → `a book` corrections, the rule can apply at the start of a phrase once `book` is complete. It leaves `an apple` alone. Rules do not cross punctuation or line breaks. The only allowed single uppercase source is `A` → `An` with a following word. Editors with uncertain boundaries skip learning. Code and password protection remains in effect.

Only word pairs, counts and short contexts are stored locally in `Rasklad-learning.txt`, without full field text. Explicit replacement rules and accepted spellings retain priority. Exit Rasklad and remove this file to reset learning.

Open **Words → Learned rules…** in the tray menu to see confirmed replacements and their context. The **Observations 1/2** tab lists first corrections that have not yet become rules. Remove an entry from either tab with **Remove selected**. Undoing an automatic learned replacement with the correction key returns the exact applied rule to Observations at 1/2 if the field still matches the edit.

### Signing

Release installers and executables are signed with the **self-signed** `Rasklad (DK-custom)` SHA-256 certificate. It is not a trusted-publisher certificate: Windows may display a warning. The public certificate is included as `Rasklad-signing.cer`; the installer does not modify trust stores. Verify downloads with `SHA256SUMS.txt`. GitHub Actions builds without the private key are unsigned.

## Shortcuts and limitations

Copilot normally sends left Win+Shift+F23. The built-in handler suppresses that chord and the Start menu; the physical key has been tested on a ThinkPad. Other keyboards may report different codes. The optional [AutoHotkey example](docs/copilot.ahk) is provided for other setups, but is not installed or configured automatically.

Fn support is hardware-specific. Custom password controls that do not expose their password state may not be recognized. Some editors do not expose a reliable caret or selection. Ambiguous short words may need manual correction. Mixed-DPI multi-monitor setups have not been verified separately.

## Build

Uses the Windows .NET Framework compiler, without NuGet or an additional .NET SDK:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

Output: `build\Rasklad.exe`. To regenerate icons, use `make-icon.ps1` and `make-icon.ps1 -Tray`.

Installer packages require [Inno Setup 6.7.3](https://jrsoftware.org/isdl.php) or a compatible version:

```powershell
.\build-release.ps1 -IsccPath 'C:\Program Files (x86)\Inno Setup 6\ISCC.exe'
```

The release script creates the installer, portable ZIP, source ZIP and SHA-256 manifest in `dist`. Pass `-SigningCertificateThumbprint` to sign with a code-signing certificate in the current user's store. Never commit private keys. See [RELEASING.md](RELEASING.md) for the release procedure.

### Verification

Run UI checks separately from the working copy, without keyboard or mouse input:

```powershell
.\build\Rasklad.exe --self-test
.\build\Rasklad.exe --menu-test-ru
.\build\Rasklad.exe --menu-test-en
.\build\Rasklad.exe --menu-test-fallback
.\build\Rasklad.exe --copilot-test
.\build\Rasklad.exe --fn-test
.\build\Rasklad.exe --fn-stress-test
.\build\Rasklad.exe --typo-ending-test
.\build\Rasklad.exe --compound-typo-test
.\build\Rasklad.exe --punctuation-test
.\build\Rasklad.exe --startup-test
```

Language checks use simulated UI cultures without changing the Windows display language. Startup checks use temporary shortcuts and preserve the real startup registration. Fn handler checks replay the observed event into the handler; physical hardware is tested separately.

## License

Rasklad code and Russian IT terms: [MIT](LICENSE), Copyright (c) 2026 DK.

The Free On-line Dictionary of Computing, [FOLDOC](https://foldoc.org/), Editor Denis Howe, Copyright 1985 Denis Howe: GNU FDL 1.1 or later, with no invariant sections or cover texts. The unchanged dictionary source and license are included. See [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
