# Журнал работ

Формат: дата — что сделано или найдено — где (файл, класс, метод) — решение и почему.
Пути к классам — относительно `decompiled\client\Assembly-CSharp\`, если не указано иное.

---

## 2026-12-07 — Этап 0

### Окружение и решения
- В системе .NET SDK 9.0.318, .NET 10 нет. **Решение (с пользователем):** .NET 10 SDK ставим
  перед этапом 2, для анализа хватает .NET 9.
- ilspycmd: последняя версия с NuGet не ставится на SDK 9 («версия формата выше
  поддерживаемой»). Поставлен ilspycmd **9.1.0.7988** локально: `dotnet tool install ilspycmd
  --version 9.1.0.7988 --tool-path tools\ilspy` (с согласия пользователя).
- Декомпилированы (`-p`, проект на каждую сборку) в `decompiled\`: клиентские и серверные
  `Assembly-CSharp`, `Assembly-CSharp-firstpass`, клиентские `Svelto.ECS/Tasks/Common`.
- `git init` (с согласия пользователя), `.gitignore`: game/, decompiled/, *.dll, *.exe,
  ассеты Unity, tools/ilspy/, *.db, *.bytes, *.log, captures/.
- Скрипты в `tools\` должны быть сохранены в **UTF-8 с BOM**: Windows PowerShell 5.1 читает
  UTF-8 без BOM как ANSI и ломается на кириллице.

### Инструменты (наши)
- `tools\Find-WebRequests.ps1`: ищет наследников `BaseWebRequest*`, извлекает путь, метод,
  generic-типы и обработчик ответа.
- `tools\Show-DtoFields.ps1`: сериализуемые поля типа с точки зрения JsonUtility.
- `tools\Export-ApiCatalog.ps1`: генерирует `docs\api\REQUESTS.md`.

### Находки
- HTTP-слой: `Requests.Lobby.Web\BaseWebRequest.cs`. 79 запросов (Auth 7, Lobby 12,
  Inventory 60). Одинаковы в клиентской и серверной сборках. Тело — `JsonUtility.ToJson`,
  ответ — `JsonUtility.FromJson` или GhostSharp-бинарь. 205 = техобслуживание, 202 на
  steamauthenticate = NewSteamUser.
- URL берутся из ServerConfig.json как есть (`Game.Utilities\ServerConfigReader.cs`),
  значения по умолчанию в коде — http. **Вывод: эмулятору TLS не нужен.**
- Ключ `PhotonUrl` в ServerConfig.json игрой не читается (нет поля в `ServerConfig`). Есть
  скрытый ключ `IsDev`.
- `launcher.exe` = EasyAntiCheat Launcher (`eac_launcher.exe`), конфиг
  `EasyAntiCheat\Launcher\Settings.json`, запускает `Cardlife.exe` с проброшенными аргументами.
- `-offline` (`Game.Utilities.Account\AccountUtility.IsOffLineModeEnabled`) включает локальные
  фабрики на клиенте (`FrontEnd\MainFrontEnd.SetupContainer`, `GameFramework\MainLevel.SetupRequestFactories`)
  и на сервере (`GameServer.GameFramework\MainGameServer.SetupContainerOffline`).
  Офлайн-режим полностью локален, кроме `gameserver/offlineccu`, который не блокирует игру.
- Офлайн-файл: `%persistentDataPath%\data`, класс `OfflineSinglePlayer\OfflineDataStore`,
  шифр `OfflineSinglePlayer\ReversibleCipher` (Rijndael-256 block, PBKDF2 1000, ключ =
  deviceUniqueIdentifier). Пишется только после онлайн-входа (`ValidatePlayerRequestSteamClient.ProcessResponse`).
- Онлайн-сеть — PUN (Photon Cloud), офлайн — UNet `localhost:5055`
  (`Multiplayer.NetworkImplementation\ClientConnectionUNet.cs`), выбор в
  `MainLevel.SetupConnectionPun` и `MainGameServer.SetupConnection`.
- EAC: сервер — только с `-EAC` (`EAC\EACServerEngine`), клиент — только при `Runtime.IsActive()`.
- FTP-телеметрия на drivehq с зашитыми учётными данными (`Requests.Local\Send*Request.cs`).
  Учётные данные в документацию **не переносим**. Отключить в плагине.
- `hgdb` = хэш папки GameData (`MainLevel.IsGameDataHashValid`).
- Таблицы SQLite создаются динамически. Найдено 24 имени (см. INVENTORY §2).

### Тестовый запуск
- `game\Cardlife.exe -offline -screen-fullscreen 0 -screen-width 1280 -screen-height 720
  -logFile captures\run0_offline` при запущенном Steam. Лог: `captures\run0_offline0.txt`
  (в git не попадает: содержит deviceUniqueIdentifier и данные железа).
- Результат: «Steam initialized» → «Offline data file not found!» → «Offline User Verification
  Failed: Invalid player id …». Процесс завершился сам в течение 45 с (фатальная ошибка →
  `QuitApplicationCommand`, ❓ не проверено, было ли закрыто окно ошибки).
  Сервер не запускался.
- Побочный эффект запуска: Unity создала пустую папку `%LocalLow%\CardLife\CardLife`
  (persistentDataPath подтверждён). Файлов в ней нет.
- **Баг:** ~690 ошибок «Cannot parse Age 1.0 in a numeric value for recipe …» — `RecipeData`
  использует `float.TryParse` с текущей культурой, а система в ru-RU. Решение — инвариантная
  культура из плагина (этап 2/3).

## 2026-12-07 — Этап 1

### Сделано
- `docs\ARCHITECTURE.md`, `docs\SAVE_FORMAT.md` (схема сгенерирована новым скриптом
  `tools\Export-SqliteSchema.ps1`).

### Находки
- IPC клиент → сервер идёт через файлы в общем `%persistentDataPath%` (у клиента и сервера одинаковый
  `app.info`): `GameServerSettings.json` (`CopySettingsToLocalServerRequest`), `ServerStatus.txt`.
  `CardlifeGameServer_Data\GameServerSettings.json` имеет приоритет (`GetGameServerSettingsRequestLocal`).
  Это путь для автономного выделенного сервера.
- Офлайн-мир один: `GameId = 1` (`HostGameGuiEngine.CreateLocalOfflineGame`).
- Сетевой протокол: `NetworkDispatcherCode` (218, short) + `ISerializedNetData` → LZ4 → `object[]`
  → транспорт PUN `RaiseEvent` или UNet msg 1000 + BinaryFormatter.
- **UNet-офлайн однопользовательский** (6 мест, ARCHITECTURE §4.3): localhost, 1 подключение,
  playerId = 0 для всех, рассылка только игроку 0, одна личность из `data`.
- `hgdb` проверяется только в демо-режиме (`MainLevel.SetupModsAndLoadGeneralData`). Алгоритм
  (`HashcodeUtility.CalculateHashcodeForFolder`) воспроизведён в PowerShell: хэш текущего GameData
  совпал с `hgdb` (583 json). Сервер сверяет этот хэш с клиентским: у LAN-игроков GameData
  должна совпадать байт в байт.
- Photon Chat в офлайне не подключается (`MainLevel`: `if (!_offlineSinglePlayer)`).
- Флаг `UserFlags.Dev` включает `ConsoleInterface`, режим бога, GiveInv и dev-рецепты. Флаги в
  офлайне берутся из файла `data`, значит консоль можно включить без патча кода (этап 3).
- ❓ Баг: `OfflineSaveStructuresRequest` — UPDATE с непривязанным `@data` при `outlineData NOT NULL`.
- Steam: используются только 4 вызова API. EAC ни на что не влияет без лаунчера и `-EAC`.

### Решения (предложение к этапу 2)
- HTTP-эмулятор для одиночной игры не нужен. Начинать с BepInEx-плагина (вариант B), затем
  LAN (C) — через патч UNet-транспорта, а не через онлайн-ветку с Photon.
