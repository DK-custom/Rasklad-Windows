# Rasklad 1.9.21 — Windows x64

- Preserve word fragments after a click, arrow key or Escape when the field exposes the text before the caret. Automatic layout and spelling correction leave the fragment intact and pass through its delimiter.

# Rasklad 1.9.20 — Windows x64

- Learn a verified correction immediately for an unknown source word with at least four letters. Known words retain two-occurrence confirmation. Short words remain phrase-specific and require two corrections.
- Apply learned layout corrections and confirmed personal vocabulary before a space when Windows prediction finds no source-word completion. Recheck the input field, text and caret after asynchronous work. Unavailable predictions defer to the existing word-boundary path.
- Undo an early correction without adding a space, suppress automatic correction for the rest of that word, and preserve correction-key operation after a following space.

# Rasklad 1.9.19 — Windows x64

- Add metadata-only startup diagnostics for the first physical input and the first three queued words. Record field-query outcomes and correction decisions to help investigate skipped words after launch. The diagnostic contains no typed words or key codes.

# Rasklad 1.9.18 — Windows x64

- Allow up to 1.5 seconds for the first successful input-field query while Windows UI Automation initializes. Later automatic queries retain the 250 ms timeout. Password, code and focus checks still apply.
- Learn unfamiliar words with 4–30 letters after three unchanged uses across at least two days. Persist observations locally in Rasklad-personal.txt. Reject keyboard-neighbor runs and incomplete words. Reset unconfirmed observations after 30 days and expire vocabulary after 180 days without use. Undo and verified whole-word manual corrections forget matching entries. Short-word manual learning remains phrase-specific.

# Rasklad 1.9.17 — Windows x64

- Keep **Check for updates** after a manual check. Show **Install update** only when automatic checking is enabled and a background check found a newer version. Show the available version and the Install/Cancel buttons in the confirmation dialog. Background checks never install an update on their own.

# Rasklad 1.9.16 — Windows x64

- Record aggregate keyboard-hook timings, without key codes or typed text, and add a tray command to restore the keyboard hook without restarting Rasklad.

- Keep delayed input tied to the original field and caret revision. New input goes directly to a newly focused field, without replaying old keys there. In an unchanged native text field, restore a delayed space or punctuation at its original position after a click and preserve the new caret or selection.

- Keep Windows dead-key state intact when inspecting or converting keystrokes. Verify acute accents and diaereses on US-International.

- A manual update check opens a confirmation dialog with the installed and available versions. Install directly from the dialog or cancel. Background checks still only update the tray badge.

- Run Windows regression checks in GitHub Actions before uploading build artifacts.

# Rasklad 1.9.12 — Windows x64

- Learn a standalone Fn signal from three matching taps and save its scan code locally. Recognize the `VK=FF`, `E0 78` signal reported by Maibenben and reuse a complete saved report after upgrading. The diagnostic also accepts right Shift or right Ctrl when there is no Fn response.
- Use the shared Rasklad window palette, font and rounded buttons in the Fn prompt, with readable labels in both system themes.

# Rasklad 1.9.11 — Windows x64

- Run a one-time hardware check when Fn layout switching is first enabled on a computer. Right Shift confirms that the check is receiving keyboard events. Save the result locally and reuse it on later toggles. Copy unfamiliar key codes from the check window for diagnosis.

# Rasklad 1.9.10 — Windows x64

- Refresh the installer with the Windows 11 light style and Rasklad artwork. Keep the Russian/English language picker and use the native Windows drop-down control. The Windows display language remains the default selection.

# Rasklad 1.9.9 — Windows x64

- Undoing a verified learned replacement with the correction key weakens only the exact rule that was applied. It returns to Observations at 1/2 and needs a new manual correction to reactivate. Redo does not change the count.

- Restyle the learning window for light and dark themes and show first observations in a separate tab with counts. Remove individual observations or confirmed rules from their own tab.

- Add a learned rules list under Words in the tray menu. Show confirmed replacements with language and phrase context, and let users remove individual rules immediately.

- Learn short-word and article corrections with the following word when present. A rule can start a phrase, such as `an book` → `a book`, and fires after the next word is complete. Retain source case, saved left-only rules, protected fields and undo of the entire edit.

- Learn complete manual word corrections: the first independent occurrence is an observation; the second identical pair becomes a rule. Support Copilot/Break, whole-word selections and verified complete deletion/retyping. Ignore partial edits and repeated toggles; undo revokes the observation. Unselected unfinished words wait for a confirming space.
- Scope source words with 1–3 letters to the same preceding one or two words and exact source case. Never learn an isolated short-word rule or a single capital letter. Preserve explicit replacement rules, accepted spellings, correction toggles and code/password guards; skip uncertain editor boundaries.
- Persist only bounded word pairs/counts/context locally in Rasklad-learning.txt, using atomic replacement. Add pure boundary/persistence/undo tests and --manual-learning-test for real input, phrase conflicts, partial edits and protected fields.

- Port suitable macOS 1.9.7–2.0.3 behavior: keep up to four ambiguous words, resolve confirmed phrase chains together and recognize common two-word phrases such as «так как» / “in the”. Bound chains to the same input field and break them on punctuation, navigation and numeric abbreviations.
- Correct lowercase Russian short words inside English phrases immediately (`apple b google` → `apple и google`, `hello lkz` → `hello для`); preserve named capital letters in `plan B` / `vitamin D`. This replaces the earlier deferred `how is b` behavior.
- Preserve unfamiliar words and grammatical forms: reject non-neighbor letter guesses and singular/plural or final-vowel form changes. Stop after an unsafe primary dictionary suggestion instead of searching less likely alternatives. Keep existing validated -чек/-чок and -нибуть/-нибудь rules, punctuation and joined-word corrections.
- Add an upward arrow badge and version tooltip when an update is available; restore the original tray icon when none is available. Keep the icon size, purple artwork and both UI languages.
- Skip pending replacement and delimiter delivery if a mouse action invalidates the caret revision while the field is being queried. Windows already queues subsequent key events; retain that mechanism and the existing signature checks. Apple permissions/notarization and text-bearing debug logs are not ported.
- Add --december-parity-test, pure typo/form/phrase-boundary checks and RU/EN update-indicator menu tests.

- Port suitable macOS 1.9.4–1.9.6 behavior: expand frequent short English words and keep letter/digit model tokens together (ь6→m6, ф4→a4, фшк ь6→air m6). Preserve Latin model tokens and frequent Russian words with digits; other RU→EN model conversions require English context or an impossible Russian initial. Short Russian tokens use the curated English list rather than arbitrary names accepted by Windows.
- Generalize trailing dot disambiguation to comma/semicolon: preserve punctuation in `cegth,` → `супер,` and `руддщ,` → `hello,`, while still recognizing `uhb,` → `гриб` and `j,` → `об`. Prefer frequent `не` plus a comma over the dictionary-accepted inflection `неб`. Keep model/punctuation undo and code/password guards.
- Add --macos-parity-test for real model/punctuation inputs, guarded Russian abbreviations, context and undo. The macOS-specific Ctrl+Option punctuation shortcut is not assigned on Windows.

- Protect a separate list of Russian tabular abbreviations and measurement symbols from automatic layout, typo and case changes. Preserve standalone abbreviations and forms after a number; allow confirmed English layout conversions only with English phrase context. Keep punctuation, manual conversion/undo and explicit personal replacement rules. Do not retroactively convert numeric abbreviations with the following English word.
- Add --abbreviation-test covering standalone entries, case, dots, quantities, phrase context, manual reversal, explicit rules, disabled auto-layout and code/password guards. macOS follow-up: https://github.com/DK-custom/Rasklad-MacOS/issues/1.

- Use the same three-part version format as macOS: major.minor.patch in the UI and packages, with a fourth zero only in Windows file metadata. Keep existing public 1.0.x releases unchanged.

- Port macOS 1.9.1 phrase rules for short words: preserve шт/рук without English context, defer short layout candidates in a phrase matching the current layout, and allow the following word to resolve the pair. Ambiguous words no longer establish the phrase language. Manual correction remains available.
- Add RU/EN update menu: optional daily GitHub check and user-initiated installation. Validate release URLs, ZIP size, executable version, Authenticode integrity and an exact signer match. Self-signed roots require the same pinned signer; Windows trust stores remain unchanged. Replace only the EXE, keep a backup and restore it if launching fails. Restart through Explorer and the permanent shortcut.
- Add --short-phrase-test, --update-test and --update-network-test, including pair undo, signature tampering, publisher mismatch and replacement rollback.

- Treat internal hyphens and straight/curly apostrophes as word joiners. Preserve surrounding punctuation and apostrophe style during typo correction; keep abbreviation and edit-distance limits.
- Reconstruct complete hyphenated candidates from Windows spelling-error ranges, so a component suggestion never drops the rest of the word. Check dictionary-confirmed -нибудь candidates when Windows only suggests standalone fragments.
- Personal dictionary and spelling-choice menu support joined words. Tests cover whole-word correction/undo, quotes, accepted spellings, disabled corrections, code/password protection and layout conversion.

- Validate spelling suggestions against the dictionaries and consider up to eight candidates instead of blindly using the first suggestion. For unknown Russian words ending in -чек, prefer a dictionary-confirmed -чок correction; valid words, accepted user spellings, case and distance limits remain protected.
- Add Russian typo regression checks, including лючек→лючок, крючек→крючок, значек→значок, пучек→пучок, мячек→мячик and ключек→ключик. Keep скачек unchanged because it is a valid word form requiring context.

- Fast Fn switching for systems with exactly the loaded RU/EN layouts: request the target layout directly instead of simulating Win+Space on every tap. Other configurations retain the Windows input switcher fallback. Verified with 480 switches, text/selection preservation and no text-field focus.
- Add --fn-stress-test with delivery counts and latency measurements; retain the local fixes from 1.0.33.2 below.

- Keep an internal dot in the word buffer: gjlrk.xbk converts as a whole to подключил, automatically and manually. Resolve an ambiguous final dot as Russian ю only for a known target word while preserving punctuation after known source words.
- Reuse the validated correction context for manual conversion instead of making a second UI Automation request that could time out and silently skip the correction.
- Retain metadata-only correction diagnostics from local build 1.0.33.1.

# Rasklad 1.0.33 — Windows x64

- «Считать правильным» предлагает исходное слово, вариант в другой раскладке и до трёх предложений системного словаря для каждого языка. Выбранное написание сохраняется в пользовательском словаре; повторный выбор удаляет запись.
- Клавиша исправления на выбор: Copilot / Break, левый или правый Alt, левый или правый Ctrl. Одиночное нажатие исправляет слово/выделение; сочетания сохраняют обычное действие. Copilot работает независимо от выбранной клавиши.
- Fn переключает язык ввода даже без активного текстового поля. При нескольких установленных способах ввода используется системный порядок Windows.
- Улучшена защита inline-кода и блоков кода: закрывающая обратная кавычка сохраняется, обычный текст после неё исправляется. Семантический тег code распознаётся через Windows UI Automation и после переходов мышью или стрелками.
- Чтение контекста ограничено текущим полем ввода: история чата не влияет на распознавание кода.
- Убран лишний разделитель над первой секцией меню.

English:
- Accept spelling offers the original word, the other keyboard layout and up to three Windows spelling suggestions per language. Each choice independently adds/removes the selected spelling in the user dictionary.
- Select Copilot / Break, Left/Right Alt or Left/Right Ctrl as the correction key. Standalone modifier taps correct text without breaking normal shortcuts; Copilot remains independent.
- Fn switches input languages even without text-field focus, following the Windows input-method order.
- Inline and rich code protection survives closing backticks and caret navigation. Native Windows UIA code roles are recognized; context reads stay inside the current field.
- Removed the leading tray-menu separator.

Signed with the self-signed Rasklad (DK-custom) certificate. This is not a trusted-publisher certificate; Windows trust stores are not changed. Public certificate and SHA256SUMS.txt are included.

# Rasklad 1.0.32 — Windows x64

- English and Russian UI follows the Windows display language at startup; other languages fall back to English. Menu commands, dictionary window, hints and application messages are localized.
- Русский и английский интерфейс по языку Windows: меню, окно словаря, подсказки и сообщения. Для других языков используется английский.
- English README and Russian README.ru.md, with direct download links and descriptions of the Windows keyboard layout switcher / аналога Punto Switcher.
- Both documentation languages are included in installer, portable and source packages.
- UI tests cover ru-RU, en-US and fallback cultures in light and dark themes.

Signed with the self-signed Rasklad (DK-custom) certificate. Public certificate and SHA256SUMS.txt are included; Windows trust stores are not changed.

## Previous release: 1.0.31

- Встроенная обработка Copilot без AutoHotkey; предотвращено открытие «Пуска».
- Многократная смена слова/выделения и исправление предыдущего слова после пробела по Copilot/Pause.
- Переключение RU ↔ EN одиночной Fn на совместимых ThinkPad (обнаруженный код E0 63), отдельная настройка в меню.
- Удаление одного лишнего пробела перед закрывающими знаками препинания с однократной отменой по Copilot.
- Меню с разделами и разделителями, текущей версией, сохранёнными светлой/тёмной темами и шрифтом 10 pt.
- Переключатель автозагрузки, совместимый с пользовательским ярлыком установщика.
- Проверки Copilot/Fn/пунктуации/автозагрузки, защиты паролей, фокуса и сохранности пользовательских данных.

## Требования и подпись

Windows 10/11 x64, .NET Framework 4.8+, средства правописания ru-RU и en-US. Copilot и Fn включаются в разделе «Клавиши». Fn поддерживается только там, где клавиатура передаёт обнаруженный сигнал в Windows. Приложение не добавляет подчёркивание ошибок в произвольные редакторы.

Установщик и EXE подписаны самоподписанным сертификатом Rasklad (DK-custom), SHA-256; это не сертификат доверенного издателя. Windows может показывать предупреждение. Открытый сертификат и SHA256SUMS.txt приложены; доверенные хранилища автоматически не изменяются. Сборка GitHub Actions без закрытого ключа остаётся неподписанной.

## Предыдущий выпуск: 1.0.30

Первый подготовленный дистрибутив Windows-версии.

- Автоматическое переключение RU ↔ EN со словарями Windows.
- Исправление опечаток, регистра и смешанных слов.
- Pause/Break для выделения, ручной коррекции и отмены.
- Личный словарь, исключения приложений и защита редакторов кода.
- Офлайн IT-словарь FOLDOC и русские термины.
- Подсказки над текстовой кареткой и меню с поддержкой темы Windows.
- Исходный фиолетовый значок Rasklad, отдельный ICO для трея.
- Установщик для текущего пользователя, автозагрузка по выбору и portable ZIP.

## Требования и ограничения

Windows 10/11, x64, .NET Framework 4.8+, средства правописания `ru-RU` и `en-US`. Copilot требует отдельного переназначения в Pause/Break. Приложение не создаёт подчёркивание ошибок в редакторах. Совместимость с каждым приложением не гарантируется; разные DPI нескольких мониторов отдельно не проверялись.

Локальный тестовый дистрибутив подписан самоподписанным сертификатом `Rasklad (DK-custom)` (SHA-256). Он не является сертификатом доверенного издателя; без отдельного доверия Windows может показывать предупреждение. Открытый сертификат включён в пакет, доверенные хранилища установщик не изменяет. Автоматическая сборка без параметра подписи создаёт неподписанные пакеты. Контрольные суммы опубликованы в `SHA256SUMS.txt`.
