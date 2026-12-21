# Выпуск Windows-версии

Целевой отдельный репозиторий: `DK-custom/Rasklad-Windows`. Локальная подготовка не создаёт репозиторий на GitHub и не публикует релиз.

## Подготовка

1. Обновить `AssemblyFileVersion` в `src/AppBranding.cs` и `CHANGELOG.md`. Последний компонент версии EXE — `0`; имена пакетов используют первые три компонента.
2. Собрать `build-release.ps1 -IsccPath <ISCC.exe>` на Windows x64. Для установщика используется постоянный AppId — не менять между версиями.
3. На тестовом ПК с русскими и английскими средствами правописания закрыть рабочий Rasklad и последовательно выполнить:

   ```powershell
   .\build\Rasklad.exe --self-test
   .\build\Rasklad.exe --completion-test
   .\build\Rasklad.exe --dpi-test
   .\build\Rasklad.exe --menu-test
   .\build\Rasklad.exe --menu-test-ru
   .\build\Rasklad.exe --menu-test-en
   .\build\Rasklad.exe --menu-test-fallback
   .\build\Rasklad.exe --hint-test
   .\build\Rasklad.exe --integration-test-apostrophe
   .\build\Rasklad.exe --dead-key-test
   .\build\Rasklad.exe --copilot-test
   .\build\Rasklad.exe --correction-key-test
   .\build\Rasklad.exe --input-queue-test
   .\build\Rasklad.exe --typo-ending-test
   .\build\Rasklad.exe --compound-typo-test
   .\build\Rasklad.exe --short-phrase-test
   .\build\Rasklad.exe --abbreviation-test
   .\build\Rasklad.exe --macos-parity-test
   .\build\Rasklad.exe --december-parity-test
   .\build\Rasklad.exe --manual-learning-test
   .\build\Rasklad.exe --update-test
   .\build\Rasklad.exe --update-dialog-test
   .\build\Rasklad.exe --update-network-test
   .\build\Rasklad.exe --fn-test
   .\build\Rasklad.exe --fn-stress-test
   .\build\Rasklad.exe --punctuation-test
   .\build\Rasklad.exe --startup-test
   ```

   Проверять exit code, а не только вывод. UI-тесты требуют интерактивного рабочего стола; фокус не должен перехватываться другими окнами. Не запускать вместе с рабочей копией: обе используют клавиатурные hooks.

   Встроенный тестовый режим создаёт меню и значок в памяти. Регистрация значка в оболочке включается при обычном запуске приложения; это предотвращает накопление записей тестовых путей в настройках панели задач.

   `--dead-key-test` в собственном окне временно загружает US-International и восстанавливает исходный список раскладок. Тест не меняет настройки языков. При ошибке на этапе получения фокуса проверку ввода не считать выполненной.

4. Проверить установку, повторную установку поверх той же версии, запуск, ярлыки и удаление. Файлы настроек/словаря не должны перезаписываться или удаляться. Автозагрузка и рабочий стол не должны изменяться при выключенных задачах.

   Проверки `--update-test` и `--update-network-test` запускать после подписи EXE. Первая проверяет отказы подписи/версии и откат замены, вторая скачивает текущий публичный portable-выпуск без установки и проверяет его подпись. Для проверки установки из меню нужен более новый подписанный опубликованный выпуск; не заменять проверку его запуска одним сетевым тестом. При смене сертификата текущая версия отклонит обновление: переход выполняется вручную.
5. Проверить `SHA256SUMS.txt` и состав обоих ZIP: никаких личных словарей, настроек, журналов, токенов, старых EXE и исследованных сторонних программ.
   `Rasklad-personal.txt` содержит личные наблюдения словаря. Сохранять при обновлении и удалении приложения, исключать из всех публичных пакетов.
6. Для подписанной сборки передать `-SigningCertificateThumbprint` в `build-release.ps1`: EXE подписывается до упаковки, установщик — после компиляции, хеши вычисляются в конце. Самоподписанный сертификат явно отмечать как недоверенный; CI без ключа выпускает неподписанный пакет. Позже можно использовать сертификат доверенного издателя. Закрытые ключи в Git и ZIP не включать.

## Текущий самоподписанный сертификат

`CN=Rasklad (DK-custom)`, RSA 3072 / SHA-256, действует до 2028-10-22. Thumbprint: `20B9A56897C5750DC0484DBD0AAC22F08A16E15B`.

Открытая копия: `certificates/Rasklad-selfsigned.cer`. Закрытый ключ неэкспортируемый, находится только в `Cert:\CurrentUser\My` на машине владельца. Доверенные корни и Trusted Publishers не изменяются. Подпись без сервера временных меток; после истечения сертификата потребуется повторная подпись.

```powershell
.\build-release.ps1 -IsccPath '<ISCC.exe>' `
  -SigningCertificateThumbprint '20B9A56897C5750DC0484DBD0AAC22F08A16E15B'
```

## GitHub

На Windows CI запускает `build\Rasklad.exe --ci-test` после сборки и перед загрузкой артефактов. Этот режим проверяет правила исправления, обучение, встроенный IT-словарь и логику обновления с тестовыми данными. Проверки фокуса, системных словарей и подписи выполняются отдельно по процедуре выше.

Workflow `build.yml` собирает артефакты. После согласования выпуска публиковать подписанные пакеты сразу как публичный latest по принятому решению владельца. Пользователь обновляет постоянную копию через встроенную проверку обновлений Rasklad.

```powershell
# Публичность репозитория разрешена владельцем.
gh release create v1.9.18 --repo DK-custom/Rasklad-Windows --latest --target '<release-commit-sha>' `
  --title 'Rasklad 1.9.18 для Windows' `
  --notes-file build/github-1.9.18-notes.md `
  dist/Rasklad-1.9.18-windows-x64-Setup.exe `
  dist/Rasklad-1.9.18-windows-x64-portable.zip `
  dist/Rasklad-1.9.18-source.zip dist/Rasklad-signing.cer dist/SHA256SUMS.txt
```

`dist` должен быть собран из того же коммита, что отправлен в `main` (`git status` чистый).

После публикации сверить статус latest, тег и SHA-256 всех пяти файлов на GitHub, проверить скачивание portable и подпись через `--update-network-test`. Пользователь самостоятельно запускает обновление из меню Rasklad. В отчёте указывать опубликованную версию и оставшиеся проверки реального ввода, установленную версию подтверждать по факту проверки или сообщения пользователя. Обновить `PROJECT_CONTEXT.md`.

Установщик не мигрирует автоматически файлы из произвольных старых папок и не перенастраивает чужие задачи Copilot/Punto Switcher. Пользователь закрывает старую копию и переносит свои файлы явно.
