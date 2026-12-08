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

### Решения (предложение к этапу 2, подтверждено пользователем)
- HTTP-эмулятор для одиночной игры не нужен. Начинать с BepInEx-плагина (вариант B), затем
  LAN (C) — через патч UNet-транспорта, а не через онлайн-ветку с Photon.

## 2026-12-07 — Этап 2 (часть B: одиночная игра)

### Установлено (с согласия пользователя)
- .NET SDK 10.0.404 (winget, системно).
- BepInEx 5.4.23.6 win_x64 в `game\`. Архив хранится в `tools\bin\` (в git не попадает),
  SHA-256 сверен с опубликованным в релизе GitHub.
- NuGet `Microsoft.NETFramework.ReferenceAssemblies.net472`: только reference assemblies
  для сборки плагина под net472 (Unity 2018 Mono не исполняет .NET 10).

### Сделано
- Решение `CardLife-Restoration.sln`, проект `src\CardLife.Revival` (BepInEx-плагин, net472).
  Ссылки на DLL игры и BepInEx берутся из `game\` и не копируются (Private=false).
  После сборки плагин копируется в `game\BepInEx\plugins\CardLife.Revival`.
- Функции плагина (конфиг `game\BepInEx\config\cardlife.revival.cfg`):
  - `ForceOfflineMode` — патч `AccountUtility.IsOffLineModeEnabled` → true;
  - `ManageOfflineIdentity` — файл `data` штатным `OfflineDataStore` (сохраняет существующий
    publicId; PlayerId, DisplayName, UserFlags, Purchases из конфига; по умолчанию flags = 0, purchases = 2/game);
  - `InvariantCulture`;
  - `DisableFtpTelemetry` (пропуск `Upload` в 4 `Requests.Local.Send*Request`), `DisableDeltaDna`
    (12 статических методов `DeltaDNAAnalyticsEvent`), `DisableOfflineCcu` (пустой `CCUReporter`).
- `src\GameFiles\Log4Net{Client,Server}.config` → `game\Logs\{client,server}.log`
  (оригиналы сохраняются как `*.orig`).
- `tools\Install-Revival.ps1` — установка на копию (отказ для пути `steamapps\common`).
- `tools\Show-SaveDb.ps1` — просмотр SQLite через `Mono.Data.Sqlite` игры (только чтение).
- `tools\GameUi.ps1` — снимок окна и клик/клавиша для тестов.

### Проверено запуском (автоматизация кликов + снимки окна + логи)
- Главное меню без ошибок авторизации; «Сетевая игра» неактивна (офлайн).
- Создать → «Одиночная игра — локальная» → Играть → сервер стартует с `-offline` → редактор
  персонажа → Создать → игровой мир. Квест «Лесоруб», смена дня и ночи.
- Esc → «Вернуться в главное меню» → появилась кнопка «Продолжить», сервер завершился.
- Полный выход → новый запуск → «Продолжить» → мир без повторного создания персонажа.
- БД `OffLineDB_<id>.db`: 17 таблиц созданы. `user_<id>.db`: LocalGames, LastPlayedGame,
  GamesWithCreatedCharacter заполнены.
- **Не проверено автоматически:** добыча, крафт, строительство, инвентарь (синтетические клики
  в мире не дали эффекта, ❓ дальность или Rewired). Нужен ручной тест.

### Найдено и исправлено
- **Doorstop не грузил BepInEx в сервер:** клиент передаёт серверу своё окружение с
  `DOORSTOP_INITIALIZED` (и другими DOORSTOP_*). Плагин в клиенте очищает эти переменные
  (`DoorstopEnv`). Проверено: сервер пишет `LogOutput.log.1` «loaded in SERVER process».
- **Локаль ломала сохранения, а не только рецепты:** `OfflineSavePlayerSpawnPointRequest`
  собирает INSERT через `string.Format`. На ru-RU координаты `-576,087` дают «10 values for 7 columns»,
  и точка спавна не сохранялась. После InvariantCulture в сервере запись есть
  (`spawnpoints`: 1 строка). Вероятно, то же касалось всех офлайн-INSERT с float
  (modifiedflora, durability…), то есть оригинальная игра на ru-RU теряла часть сохранений.

### Важно для части C (LAN)
- Офлайн-клиент читает ландшафт (`OfflineLoadTerrainInBoundingBoxRequest`), постройки
  (`OfflineLoadStructuresInCellRequest`) и туман войны **прямо из локальной SQLite**, а не с
  игрового сервера. Удалённый клиент со своей пустой БД не увидит ранее сохранённый мир хоста.
  Онлайн-клиент получал те же данные по HTTP `inventoryclient/*`. Отсюда план: хост
  отдаёт `inventoryclient/*` из своей SQLite по HTTP (часть эмулятора A), присоединяющийся клиент
  использует онлайн-фабрику `ClientSavingRequestFactory` с InventoryUrl хоста.
  → Решено иначе, без HTTP: прокси двух запросов поверх UNet (см. «Этап 2, часть C»).
  Туман войны — гипотеза из ранних заметок: в клиентском коде его запросов нет (`OfflineWorldMapFogOfWar*`
  лежат в `Requests.Offline.Server`), то есть его читает сервер.

### 2026-12-07 — вылет у пользователя на 99 % загрузки
- Отчёт Unity: `%TEMP%\CardLife\CardLife\Crashes\Crash_2026-12-07_024702933\error.log`, событие Windows 1000.
  Access violation в ntdll внутри рабочего потока драйвера NVIDIA `nvwgf2umx.dll`
  (в стеке есть `NVENCODEAPI_Thunk`). Главный поток в этот момент — в D3D11 (`OpenAdapter10`).
  Управляемых кадров и BepInEx в стеке нет.
- Последние строки клиента: `VF Initialisation complete...`, `QuestProgressInitBundle...`, то есть создание
  буферов ландшафта Voxelfarm (MeshPool 575 МБ). Сервер отработал штатно и сохранил userlogin при отключении.
- GPU: RTX 4060, драйвер 32.0.16.2147 (28.11.2026); в системе есть адаптер «Meta Virtual Monitor».
- Повтор: 5 из 5 загрузок того же мира при том же разрешении (1424×714, оконный режим) без вылета.
- Вывод: плавающий сбой драйвера, плагин ни при чём (гипотеза). Гипотеза о причине: захват NVENC
  (NVIDIA Instant Replay или оверлей, Meta Quest Link) или многопоточный D3D11 в Unity 2018 с новым драйвером.
  Проверка: если вылет повторится, сравнить запуск с `-force-d3d11-singlethreaded` и с отключённым оверлеем NVIDIA.

## 2026-12-07 — Этап 2 (часть C: кооператив по LAN)

### Как устроен офлайн-сервер (по коду)
- Офлайн-транспорт — UNet HLAPI: `Multiplayer.NetworkImplementation.ServerConnectionUNet` /
  `ClientConnectionUNet`, порт 5055, `HostTopology(…, 1)` (одно подключение), клиент подключается к
  зашитому `localhost`. Игровые события — msgType 1000 `NetworkMessageUNet {eventCode, content}`,
  content сериализован `BinaryFormatter`.
- Игровая логика (ECS) многопользовательская: онлайн шла через Photon. Сервер хранит inventory,
  quests, spawnpoints по `PublicID` (`Requests.Offline.Server.*`), так что несколько игроков в одной
  OffLineDB предусмотрены схемой.
- Связь игрок ↔ соединение: `IPlayerIdMap<int>` (connectionId → playerId, счётчик по возрастанию).
  В офлайне `NetworkServerEventListenerUNet.OnMessageReceived` и `NetworkEventDispatcherServerUNet`
  считают, что игрок один (playerId 0 / соединение 1).
- Персонаж: сервер `PlayerConnectedCallbackUNet.OnSpawnPlayer` → `NetworkServer.Spawn` префаба
  `PC_offline`; на клиенте `RemoteCharacterInstantiationUNet.Awake` →
  `RemoteObjectInstantiatedFactory.RegisterPhontonObjectInstantiated(go, isLocal, photonId)` →
  `CharacterOwnerAssignmentEngine` → `CharacterFactory.CreateCharacterEntity` (локальному — камера).
- В префабе `PC_offline` стоит `Game.Character.ComponentImplementors.OwnerLocalComponentImplementor`:
  `isLocalPlayer => true`, `photonId => 1` зашиты; тег объекта — `LocalPlayer`.
- Проверка игрока: `OfflineValidatePlayerRequestServer` — личность из файла `data` хоста; сервер сверяет
  моды и хэш GameData (`SerializedUserInfo`), офлайн-токен = "0" и не проверяется.
- Офлайн-клиент сам читает из своей OffLineDB только два запроса (`Requests.Offline.Client`):
  `OfflineLoadTerrainInBoundingBoxRequest` (изменённые ячейки ландшафта) и
  `OfflineLoadStructuresInCellRequest` (постройки). Онлайн-аналоги — HTTP
  (`Requests.ClientSaving.LoadTerrainInBoundingBoxRequest` / `LoadStructuresInCellRequest`).
  В офлайне gameId всегда 1 (`HostGameGuiEngine`: `createGameResponse.GameId = 1L`).
- `SQLiteAsync` выполняет запросы в своём потоке, а колбэки вызывает в корутине `ProcessResults` на
  главном потоке.

### Что сделано (плагин, файлы в src/CardLife.Revival)
- `Lan.cs` — настройки `[LAN]`: Enabled, MaxPlayers, Port, JoinHost, RemoteWorldData; аргументы
  `-revival-join <host[:port]>`, `-revival-profile <имя>` (второй клиент на той же машине со своей
  личностью; GUID — MD5 от имени, файл `data` не пишется).
- `LanServer.cs` — сервер: `Listen` на всех интерфейсах с MaxPlayers; сообщения → playerId по
  connectionId; рассылка всем и адресно; спавн персонажа для своего соединения
  (`AddPlayerForConnection`); при отключении — `DestroyPlayersForConnection` (как autoCleanUp в
  Photon); OwnerMap (msgType 1100: «me=<conn>;<netId>=<conn>…») каждому клиенту; гость с чужим GUID
  проходит проверку со своей личностью (имя — из токена `revival-name:<имя>`).
- `LanClient.cs` — клиент: адрес хоста; в режиме присоединения не запускать свой сервер; регистрация
  персонажа по OwnerMap («свой/чужой» и владелец), чужой — только после готовности ландшафта.
- `CharacterOwnership.cs` — постфиксы геттеров `OwnerLocalComponentImplementor.isLocalPlayer/photonId`:
  реальные значения для каждого объекта; чужому персонажу снимается тег `LocalPlayer`.
  **Это была причина «оба в воздухе над рваным ландшафтом»**: у гостя персонаж хоста тоже считался
  локальным (зашитые true/1) — две локальные сущности, камера и позиция путались, а на сервере оба
  персонажа доставались игроку 0 (и позиция гостя записалась хосту).
- `TerrainGuard.cs` — запросы к voxelfarm.dll до `TerrainModelClient.Initialise` роняли гостя
  (`cell_ray_test`, `does_player_intersect_terrain`): блокируем RayTest до готовности ландшафта.
- `WorldDataProxy.cs` — данные мира для гостя с другой машины. Два клиентских запроса уходят хосту по
  тому же UNet-соединению: 1101 (StringMessage, только числа: границы, диапазон изменений / cellId),
  1102 (ответ частями по 16 КБ, не больше 8 частей за кадр). Сервер выполняет тот же SELECT своим
  `SQLiteAsync` (перехват конструктора с `/OffLineDB_`), строки разбирает оригинальный
  `OnComplete(IDataReader)`. SQL от клиента не принимается. Включается для любого гостя (`-revival-join`).
- `Diagnostics.cs` — `[Debug] DebugLog`: `BepInEx\revival-<client|server>-<pid>.log` без буферизации и
  раз в 5 с снимок персонажей (позиция, netId, local, тег). По умолчанию выключено.
- `DoorstopEnv.cs` — клиент очищает `DOORSTOP_*`, чтобы дочерний CardlifeGameServer загрузил BepInEx.

### Проверено (два клиента на одной машине, гость — `-revival-join 127.0.0.1 -revival-profile Guest`)
- Гость подключается, сервер принимает его как отдельного игрока («Guest», свой PublicID).
- Оба стоят на земле, у каждого своя камера, свой инвентарь и квесты; каждый видит персонажа другого.
- Движение синхронизируется: позиция гостя у хоста меняется вместе с его движением (снимки DebugLog).
- Выход гостя: его персонаж исчезает у хоста, сервер обрабатывает отключение.
- Повторный вход: сервер присылает сохранённую точку гостя; песок, собранный гостем, остался в его
  инвентаре; в `spawnpoints` и `quests` отдельные строки по PublicID хоста и гостя.
- Прокси мира: 130 запросов на вход (около 80 ландшафт, 50 постройки), ошибок нет; после того как
  хост и гость копали, на сервере 7 изменённых ячеек, и все 7 пришли гостю через прокси при
  повторном входе.

### Ограничения и риски
- Проверено только на одной машине (127.0.0.1). Две машины по LAN не проверены: нужно открыть UDP 5055
  в брандмауэре Windows на хосте (CardlifeGameServer.exe) — делает пользователь.
- Не проверено напрямую, что гость видит раскопки хоста **в реальном времени**: при тесте на одной
  машине Rewired принимает клавиатуру и мышь и в фоновом окне, и оба персонажа копали одновременно.
  Живые изменения идут игровыми событиями через уже пропатченную рассылку — гипотеза, что работают.
  Проверка: два компьютера или ручной тест.
- Моды и GameData у гостя должны совпадать с хостом (проверка оригинального сервера).
- Прокси отдаёт мир любому подключившемуся к порту — для домашней сети приемлемо.
- Однократное «Send Error: WrongConnection» в логе сервера при выходе гостя — отправка уже закрытому
  соединению, безвредно.
- На ru-RU в логе сервера остаются ошибки durability, они были и без LAN (проверено с Enabled=false).

## 2026-12-07 — Этап 3 (QoL)

### Логи
- log4net уже пишет в `game\Logs\{client,server}.log` (установщик кладёт свои `Log4Net*.config`, этап 2B).
- Разбор `client.log`: вылетов из управляемого кода нет. Ошибки — при выходе из мира
  (`EnginesRoot.Dispose`: ResourcePickup*, CharacterResourcePickup), `CreatureAudioEngine.Remove`
  (KeyNotFound в DataImplementor), `DurabilityGUIEngineClient` (было до плагина). `PersistentAudioListener`
  «same ID» и NRE в `CameraSettingsEngine` в 06:59/07:08 — следствие бага LAN с двумя локальными
  персонажами (исправлен). Ошибки сервера «Cannot parse Age» и «values for columns» — до CultureFix.

### Вылеты драйвера NVIDIA (нативный код — варианты, а не догадки)
- За день 5 дампов в `%TEMP%\CardLife\CardLife\Crashes`, во всех одно и то же: access violation в рабочем
  потоке `nvwgf2umx.dll` (`NVAPI_Thunk` ← `NVENCODEAPI_Thunk` ← `SetDependencyInfo`), во время загрузки
  мира (лог обрывается на `VF LoadingBundle terrain_bundle`). Управляемого кода в стеке нет.
- Варианты: (1) `-force-d3d11-singlethreaded` (аргумент Unity); (2) выключить оверлей / Instant Replay
  GeForce Experience и захват Meta Quest Link (в стеке NVENC); (3) другой драйвер. Вариант 1 проверяется
  A/B-тестом загрузок.
- A/B (08:03–08:25): 5 загрузок с `-force-d3d11-singlethreaded` и 5 без, чередуя; 9 успешных, 1 таймаут
  (не нажался «Продолжить»), **0 вылетов** в обоих вариантах. Вывод: вылет редкий (5 за ~30 загрузок за
  день), 10 попыток не различают варианты. Флаг по умолчанию не включаем; в README — как необязательный
  обходной путь вместе с отключением оверлея NVIDIA.

### Графика (GraphicsTweaks.cs, [Graphics])
- **Найден баг оригинала: ползунок «Поле зрения» ни на что не влияет.** `PlayerPrefs "FOV"` (по
  умолчанию 90) только сохраняется и показывается (`GraphicsValuesLoadSaveEngine`,
  `GraphicsMenuDisplayEngine`, `GraphicsMenuApplyOnChangeEngine.OnFovChanged`). Камера берёт
  `NormalFOV=60`/`AimModeFOV=50` из `GameData\CameraStats.json` (`CameraFOVEngine.ChangeFov`, вызывается
  только при смене прицеливания).
- Решение: значение ползунка — горизонтальный угол (90° при 16:9 = 58,7° по вертикали ≈ 60 — гипотеза о
  замысле), подставляется в `CameraStatsData` (прицел — в той же пропорции 50/60) и в камеру `MainCamera`
  при её появлении. `CameraFOVEngine.Add` для персонажа не вызывается (проверено логом), поэтому камера
  находится запасным путём. В мире две камеры: `MainCamera` (мир) и `ForegroundCamera` (руки) — вторую
  не трогаем. `[Graphics] FieldOfView` — фиксированный угол вместо ползунка.
- Лимит кадров: в игре только 60/120/240/без лимита (`GetCapValue`). `FrameRateLimit` — любое значение;
  Unity игнорирует `targetFrameRate` при vSync, поэтому vSync при этом выключается (проверено: 225 → 75 FPS).
- `UiScale` — эксперимент: при 1.3 элементы главного меню наезжают друг на друга (холсты масштабируются
  по-разному). По умолчанию 1.0. Широкие экраны игра уже обрабатывает сама (`DevTools.Gui.CanvasScalerSetter`:
  Shrink/Expand по порогу 21:9).
- `ShadowDistance`, `LodBias` — значения Unity QualitySettings поверх пресета.

### Бэкапы (SaveBackups.cs, [Saves])
- Отдельного «сохранить» в игре нет: сервер пишет в OffLineDB по ходу игры. Снимок = копия базы под
  `BEGIN IMMEDIATE` своим соединением Mono.Data.Sqlite. В SQLite игры (3.19.3) нет `VACUUM INTO`, в
  Mono.Data.Sqlite игры нет `BackupDatabase` (проверено рефлексией).
- Когда: старт сервера (до загрузки мира), каждые N минут, выход сервера, F9 у хоста. Куда:
  `%LocalLow%\CardLife\CardLife\Backups\OffLineDB_<id>\<время>-<метка>.db` + `.data`. Ротация: N последних.

### Консоль разработчиков (DevConsole.cs, [Console])
- В игре остался SRDebugger 1.6.2 (firstpass) с командами `DevTools.ConsoleInterface` / `SROptions`:
  режим бога, выдача ресурсов/инструментов/оружия/брони/верстаков (`GiveInvRequest`), перезагрузка
  GameData, скрытие интерфейса. В релизе панель не открывается; F10 открывает вкладку Options.
- Права проверяет сервер: режим бога — флаг Dev (`GodModeServerEngine`), выдача — Dev или GiveInv на
  неофициальном сервере (`GiveInvEngine`). Флаги хоста — `[Offline] UserFlags`; гости — None.
- `TEMP_ArtDebugTools` (F1–F5, F9, F11, F12: полёт камеры, сохранение/возврат позиции F4/F5) — компонент
  арт-отладки; есть ли он в сценах релиза — не проверено (гипотеза: нет).

### Настройки мира (WorldSettings.cs, [World], окно F11)
- Генерирует мод `Mods\RevivalWorld` из оригинальных GameData с изменёнными полями (смысл подтверждён кодом):
  `DayNight.LengthOfDay/LengthOfNight` (секунды, int), `HungerPoints.LossPer*`, `CreatureStats.DamageMin/
  DamageMax/Health`, `WeaponStats.MinDamage/MaxDamage` (int), `ToolStats.BaseTime` (÷ скорость добычи).
- Количество добычи не меняем: `ItemsPerUnit` одновременно размер единицы в инвентаре и стоимость построек.
- Мод выбирается в игре при создании/запуске мира; гостям LAN нужен тот же мод.

### Проверено в игре (08:26–08:37)
- FOV: `FieldOfView=110` → `MainCamera` 77,6° по вертикали (расчёт 77,5°); `ForegroundCamera` 60°.
- Лимит кадров 75 соблюдается (fps 75–76 в снимках).
- F9 — снимок `manual`; снимок `start` при запуске сервера; `exit` — после правки (см. ниже).
- **Выход:** «Сохранить и выйти» закрывает клиент `Application.Quit`, сервер исчезает вместе с ним без
  `OnApplicationQuit` и даже без записи об отключении игрока; выход в меню убивает сервер
  `GameServerProcess` (`Process.Kill`). Поэтому снимок `exit` делает клиент хоста (OnApplicationQuit, если
  в сессии был в мире) и перед `Kill`. Проверено: `…-exit.db` создан.
- F10 — панель SRDebugger, вкладка Options со всеми командами (ReloadData, Craft*, HideUI, GodMode,
  Give*). Сами команды не нажимал (флаги хоста — 0).
- F11 — окно настроек мира рисуется. В мире курсор захвачен игрой, ползунки удобнее двигать в главном
  меню (гипотеза; в мире не проверено).
- Генератор: значения из конфига дали `Mods\RevivalWorld` (DayNight 1, HungerPoints 9, CreatureStats 46,
  WeaponStats 134, ToolStats 36 значений); игра показывает мод в списке «Модификации» экрана создания игры.
  Мир с модом не запускал, чтобы не менять мир пользователя.
- `TEMP_ArtDebugTools` в мире нет (проверка FindObjectOfType в снимке) — F1–F12 этого компонента не работают
  и с клавишами плагина не конфликтуют.

## 2026-12-07 — Этап 4 (начало)
- Решения пользователя: Core + прототип Godot; пакеты Microsoft.Data.Sqlite, xunit, K4os.Compression.LZ4 разрешены;
  Godot 4.7.2 .NET скачан в tools\godot (SHA512 сверен с SHA512-SUMS.txt релиза), в .gitignore.
- Создано решение CardLife.sln: src\CardLife.Core, src\CardLife.Tools, tests\CardLife.Core.Tests (пока пустые).
- Формат GameData (Requests.Local.LoadGameDataRequest, Game.DataLoader.GeneralDataLoader): файл — словарь
  ключ → {Type, Description?, Data}; разбор MiniJSON (запятые не обязательны). Слои: GameData, ServerGameData
  (только сервер), моды по порядку. Для типа сначала накладываются все записи "Default" всех слоёв, затем
  вхождения самой записи по слоям; наложение по полям (JsonUtility.FromJsonOverwrite), массивы целиком.
- Модели: GameData\ExportedModels — 200 моделей, PNG-контуры + JSON (CraftedParts: name, parent, outlinePath,
  texture, cardType, color, localPosition, localRotation, pixelDensity, verticesZOffset, minUv…).
- LZ4: игра использует LZ4Sharp (firstpass); формат заголовка ещё не разобран (следующий шаг).

### Этап 4 — Core, утилиты, тесты, прототип клиента (2026-12-07)
- CardLife.Core:
  - Json\LenientJson — разбор как у MiniJSON игры (необязательные и лишние запятые);
  - Data\GameDataSet — слои GameData → ServerGameData → моды, наложение Default и затем записей (по GeneralDataLoader);
  - Models\ExportedModel — модели и детали;
  - Saves\SaveDatabase — чтение OffLineDB, LZ4.
- Сохранения (Requests.Offline.Server.OfflineSaveTerrainRequest, OfflineSaveStructuresRequest):
  - terrain.binaryData и buildings.outlineData — сырой блок LZ4 (LZ4Sharp) без заголовка;
  - size / outlineDataSize — длина СЖАТЫХ данных; исходная длина не хранится.
  - Проверено на реальной базе: 7/7 ячеек распаковываются. Распакованное содержимое ячейки — формат voxelfarm, не разобран.
- TerrainBuilding.CardygonSerialiser — отдельный формат «кардигонов» (контуры моделей, версия 8):
  - заголовок ushort version, int uncompressed, int compressed, 4×int 0, затем LZ4;
  - в таблицах сохранений не используется.
- GameData:
  - 4607 записей, 70+ типов, разбираются без ошибок; с модом CreativeMode — 5314 записей.
  - Типы без "Default" (Recipe, Creature, CardCraftedModel, …) GeneralDataLoader не обрабатывает, у них свои загрузчики.
- ExportedModels: 200 моделей.
  - outlinePath бывает с ведущим "\" и смешанными разделителями.
  - У 6 деталей PC_FK имя файла в JSON не совпадает с диском (Leg_R__mirror_Leg_L ↔ Leg_R__mirror__Leg_L). Эвристика сравнения без "_" находит 2 из 6.
  - Игра может строить модель из готовых контуров (CraftingToolImporter.BuildModelFromOutline), а не из PNG.
- Форматы PNG деталей:
  - (1) картон на белом фоне, синий контур, зелёный крестик — точка опоры;
  - (2) маска: белое на чёрном, синий пиксель опоры. Текстура детали (`texture`, напр. T_Cardboard_Face_BC) — в ассетах Unity.
- Прототип CardLife.Client (Godot 4.7.2 .NET, net10.0): детали — плоские карточки, иерархия, позиция и Эйлер Unity (Z→X→Y) с отражением оси Z.
  - Персонаж PC_FK и медведь отображаются узнаваемо (скриншоты проверены).
  - Гипотезы: точка опоры = крестик; масштаб = px / pixelDensity; повороты в градусах.
- Тесты: 12/12 (dotnet test). Тесты на файлах игры работают с копией game\ и с копией базы во временной папке.

## 2026-12-07 — Этап 5 (проверка и документация)
- Эмулятор сервисов не создавался: на этапе 2 решено обойтись плагином, поэтому автотесты эмулятора не нужны.
- Автотесты (17, `dotnet test CardLife.sln`), включая сверку с оригиналом через рефлексию
  (Assembly-CSharp-firstpass.dll из копии игры, без копирования кода):
  - `MiniJson.Json.Deserialize` и наш `LenientJson` дают одинаковые деревья на всех JSON из GameData,
    ServerGameData и Mods;
  - LZ4: наша упаковка читается `LZ4Sharp.LZ4.Decompress`, упаковка игры — нами; блобы реальной базы
    распаковываются одинаково;
  - схема реальной OffLineDB совпадает с docs/SAVE_FORMAT.md (таблицы и колонки). Тест нашёл в документе
    буквальный `\t` в itemVersions (из строковой константы), исправлено.
- Установка с нуля проверена: robocopy оригинала в `verify-clean\` → `Install-Revival.ps1` → запуск →
  главное меню, офлайн-личность, «Продолжить». Папка удалена; `client.log` пишется при выходе (буфер log4net).
- Написаны README.md (установка, кооп, настройки, сборка, известные проблемы) и docs/CHECKLIST.md
  (критерии этапа 2, каждое QoL, этап 4; со статусами).
- Не проверено (в чек-листе ➖): игра без интернета (запускали с сетью), LAN между двумя ПК и живые изменения,
  мир с модами CreativeMode и RevivalWorld, команды консоли с флагами Dev, восстановление из снимка.

## 2026-12-07 — Проверки на одном ПК (у пользователя нет второго игрока)
- Новое в плагине:
  - `DataDir.cs`: `-revival-datadir <папка>` / `REVIVAL_DATADIR` — постфикс геттера
    `Application.persistentDataPath` (extern-метод, HarmonyX патчит его нормально). Клиент ставит переменную
    окружения, сервер-потомок её наследует. В этой папке своя личность (`OfflineIdentity`: PlayerId из
    файла папки, имя = имя папки, общий конфиг не трогается). Все 20 обращений игры идут через этот геттер.
  - `InputFocus.cs`, `[Fixes] IgnoreUnfocusedInput`: пока окно не в фокусе — `ReInput.controllers.Keyboard/Mouse.enabled = false`.
    Побочный эффект: первый клик по неактивному окну только активирует его (кнопка «Играть» сработала со второго клика).
  - `DevConsole`: в мире кнопки SRDebugger не нажимались. Причины (проверено логом):
    - курсор Locked → освобождаем в LateUpdate, пока панель открыта;
    - `Game.Utilities.EventSystemEngine` каждый кадр зовёт `EventSystemCL.MockNotInFocus`, если не открыт
      игровой интерфейс → префикс пропускает вызов при открытой панели, LateTick вызывает `MockFocus`.
    - После исправления GiveTools выдал 34 предмета; сервер: «GiveInv Tools for player 0».
  - `Diagnostics`: при DebugLog клиент пишет «Terrain change from server» на каждое
    `VoxelFarm.Client.TerrainModificationEngineClient.UpdateTerrainCell`.
- Живые изменения ландшафта (по коду): сервер рассылает `terrainStateComponent.onTerrainCellChangedInGame` с данными
  ячеек (`TerrainCellData`, struct), клиент применяет `TerrainModelClient.UpdateModifiedCell`. Это обычная рассылка
  событий, не чтение базы — гонки с записью нет. `TerrainLoadingClientEngine` → `ApplyTerrainModification` — только
  начальная подгрузка сохранённых изменений вокруг персонажа (у гостя через WorldDataProxy).
- Проверено (всё в `game\Sandbox\*`, мир пользователя не менялся — LocalLow без записей с 08:36):
  - новый мир с CreativeMode (здоровье 50000, бесплатный крафт лопаты), «Продолжить» после перезапуска;
  - гость с отдельной папкой (`Sandbox/Guest`) подключился по адресу Radmin VPN 26.x: новый персонаж, тот же мод
    обязателен; хост копает — гость (в фоне, ввод выключен) получил 9 изменений ячеек одновременно с хостом;
  - хост вышел в меню → у гостя «Disconnected from offline server... Reason: Timeout», меню паузы, выход в меню штатно;
  - бэкап: F9 (песок 206 фрагментов) → копали (418) → выход (снимок exit) → копия manual.db поверх базы →
    «Продолжить»: песок 20 в слоте, в базе 206;
  - UserFlags=1: панель F10 → GiveTools работает (GodMode не подтверждён);
  - мод RevivalWorld (день и ночь по 1 мин): яркость неба по снимкам через ~25 с — 21, 69, 98, 105, 40, 23;
  - сеть: за 30 минут (два клиента, сервер) ни одного TCP-соединения, только локальные UDP-порты (5055 у сервера);
    в DNS-кэше нет доменов Freejam / DeltaDNA / Photon. Куда шлются UDP-пакеты, этим способом не видно.
- Ещё один вылет драйвера NVIDIA (`nvwgf2umx`, `NVAPI_Thunk`) на той же стадии загрузки — 6-й за день.
- Утилита: `CardLife.Tools sql <db> "<SELECT>"` (только чтение).
- `tools\GameUi.ps1`: Invoke-GameHold, Move-GameMouse.
- Не проверено: два физических ПК, режим бога, расход сытости в моде, запуск с отключённым сетевым адаптером.

## 2026-12-07 — Этап 4: инструменты сохранений
- `itemHashId` в сохранениях = поле `Data.ID` записи GameData. Словарь строит
  `Game.InventoryHashIds.MappingHashIdItemKeyEngine` по 12 классам в порядке Weapon, Tool, Structure,
  TerrainResource, FloraResource, CreatureResource, CreatureSoulResource, CraftingMat, Accessories (класс
  AccessoryResourceData), Armor, Projectile, UsableResource; при повторе ID берётся первый. Строка типа —
  `BaseData.type` класса. Поле ID есть и у других типов (CreatureStats повторяет ID существ), но в словарь
  они не входят — первая версия справочника по всем типам из-за этого давала ложные повторы.
- Названия: `GameData\LocalizationFiles\Localization_<Язык>.txt`, строки `ключ=значение`
  (имена файлов из LanguageFiles.json); ключ названия — поле `Name` записи.
- Core: `Data\ItemCatalog.cs` (Localization, ItemCatalog), `Saves\SaveBackups.cs` (список снимков плагина,
  восстановление только при закрытой игре, текущая база и её `-journal/-wal/-shm` уходят в `…-before-restore`).
- Tools: `inventory`, `backups`, `restore <N>`, опция `--datadir`. На реальном сохранении пользователя все 18
  предметов распознаны (только чтение; восстановление на реальной базе не запускалось, проверено тестом
  на временных файлах).
- Тесты: 20/20.

## 2026-12-07 — Этап 4: редактор инвентаря
- Источники (сервер, декомпилированный код):
  - запись/удаление — `Requests.Offline.Server.OfflineSaveInventoryRequest` (INSERT/UPDATE inventory),
    `OfflineDeleteInventoryRequest` (по uniqueId+gameId), `OfflineDeleteDurabilityItemRequest` (durability.itemId);
    enchantments при удалении игра не чистит;
  - uniqueId — `GameServer.UniqueIds.UniqueIdUtility.GetNewInventoryUniqueId`: globaldata 'inventoryuid' + 1, счётчик
    общий для инвентаря, сундуков (ServerStorageEngine), крафта, подбора, наград, разделения стопок;
  - слоты — `Utilities.GameConstants`: 0–9 панель, 10–49 рюкзак (PLAYER_STORAGE_SLOT_COUNT 50), 50–53 броня,
    54–57 аксессуары, 58–60 души;
  - стопка — `InventoryUtility.GetStackCapTotalAmount`: классы с IStackableResourceData (Structure, TerrainResource,
    FloraResource, CreatureResource, CraftingMat, UsableResource, Projectile) — ItemsPerUnit × InventoryResourceCountCap (99
    в CharacterBaseStats.json), остальные — 1;
  - загрузка — `GameServer.PlayerLoading.ServerInventoryLoadingEngine.AssignLoadedResources`: slotIndex < 0 или занятый
    слот → первый свободный, а если свободного нет — **предмет удаляется из базы**; неизвестный hashId пропускается.
- `Core\Saves\SaveEditor.cs`: Give (только в свободные слоты 0–49, отказ при нехватке), Remove (inventory + durability),
  новый id = max(счётчик, MAX(inventory.uniqueId), MAX(storagechests.resourceId)) + 1, счётчик обновляется в той же
  транзакции; снимок `before-edit` перед правкой; отказ, если игра запущена.
- Tools: `items`, `give`, `remove`, опции `--player`, `--game`, `--db`.
- Проверено в игре (`Sandbox/Edit`, новый мир): выданы кирка, лопата, песок 150 → в панели кирка, лопата, ×99, ×51;
  кирка в руке работает, полоса прочности полная (строки durability нет — это значит «новая»); после выхода строки на
  месте, счётчик 4. Тест на копии реального сохранения (выдача, счётчик, удаление, отказ при 60 слотах). Тесты 21/21.
- Ещё один вылет драйвера при создании мира (ntdll 0xc0000005), повтор прошёл.
- Не проверено: выдача гостю (`--player`) в игре, предметы в слоты экипировки (редактор их не трогает).

## 2026-12-07 — Этап 4: картон с толщиной в прототипе Godot
- Импорт детали в игре (`Game.Crafting.CraftingToolImporter`, `CraftingToolImporterThreadSafe`):
  - PNG двух видов: 1106 масок (угол чёрный; синий (0,0,255) — опора, FindPivot) и 46 «старого формата»
    (угол alpha 254; TryConvertTexture: alpha 254/пурпурный — снаружи, зелёный (0,255,0) — опора); ещё 11 PNG —
    billboard-картинки растений. Опора — центр рамки пикселей-меток, от нижнего края; без меток — центр картинки.
  - Контур: OpenCV findContours(RETR_TREE, CHAIN_APPROX_SIMPLE) + approxPolyDP(1.5, closed); несколько внешних
    контуров → "More than one outline found!", берётся первый.
  - Координаты (ConvertCvPixelToVector2): x = −(px − pivotX)/pixelDensity, y = (H − py − pivotY)/pixelDensity —
    **ось X зеркальна**, прототип раньше рисовал детали отражёнными.
  - Толщина: CardTypes.json, тип "Card", поле Thickness по cardType детали (нет ключа → Default 0.125);
    грани на ±Thickness/2, затем z += verticesZOffset.
  - minVertex/maxVertex — рамка вершин в пространстве UV: x *= −1, поворот на −uvAngleOffset° (AngleAxis)
    (CreateUvsFromCraftedPart).
- Core: `Models\CardShape.cs` (маска и опора по правилам игры, трассировка контуров по краям пикселей, Дуглас — Пекер
  1.5 px, перевод координат, рамка в UV-пространстве), `CardTypes.Thickness`; ModelPart.MinVertex/MaxVertex/UvAngleOffset.
- Клиент: деталь — ArrayMesh: лицевая и задняя грани (прямоугольник с вырезом по маске) + боковые стенки по
  контурам (внешний и дыры). Режим `--verify`.
- Сверка с игрой по всем 1716 деталям с рамкой: медиана 0.8 px, 90% — 1.3 px, ≤3 px у 92.7%. Без зеркала по X —
  90% = 55 px: знак X подтверждён. Выбросы (TreeOak_A/Branch_E 512 px, Age01HeavyHead/Helmet_Front 216 px и др.,
  ~7%) — гипотеза: несколько внешних контуров (игра берёт первый) или PNG изменён после экспорта; проверить по
  числу контуров у этих деталей.
- Снимки PC_FK, Bear_Static, TreeOak_A, Tool_Pickaxe — объём читается; тесты Core 28/28.
- Не сделано: текстуры (ассеты Unity — нужен AssetRipper), вставки (ImportInsets), отражённые детали (__mirror),
  LOD, анимации.

## 2026-12-07 — Этап 4: зеркальные детали, вставки, выбросы сверки
- `__mirror`: в готовых моделях у зеркальной детали свой PNG — уже отражённая картинка исходной
  (Leg_R__mirror__Leg_L.png против Leg_L__drawn.png: 100% совпадения с отражением, 94% с оригиналом).
  Отражение «на лету» (CraftingToolPartModificationPropagator.UpdateMirrors: MirrorImageData,
  pivotX = W − 1 − pivot.X) нужно только в экране крафта, когда игрок перерисовывает деталь. Прототип рисовал
  руку и ногу правильно и раньше (имя файла находилось по сравнению без «_»).
- Вставки: CraftingToolHierarchyParser.IsInset — вторая секция имени по "__" равна "inset". ImportInsets строит
  каждый внешний контур отдельным куском (findContours RETR_CCOMP); обычные детали (ImportPng) — один контур.
  В PC_FK вставки только Head_Back и Torso_Back_L; "Hair_R__inset_Hair_Front__…" по правилу игры — не вставка.
  ModelPart.IsInset.
- Поиск PNG (эвристика проекта): если нет файла с тем же именем без «_», берётся единственный файл с началом
  «Имя__тип». PC_FK: найдены 3 пряди волос, без файла остаётся только Torso_Back_L (на диске его нет). Файлы
  не находятся только у PC_FK — модель игрока, вероятно, строится из контуров нарисованного персонажа
  (BuildModelFromOutline), гипотеза.
- Выбросы сверки minVertex/maxVertex: гипотеза «несколько внешних контуров» опровергнута (стратегия «один
  наибольший контур» дала ровно те же цифры). Разбор худших: ветки TreeOak_A — рамка игры зеркальна нашей,
  SimpleWallPlaque / Planet ring — меньше в 0.71 раза, шлем Age01 — в 0.19 раза. Вывод (гипотеза): эти PNG
  отражены или перемасштабированы после экспорта, а minVertex остались старыми; геометрию игра строит из
  текущего PNG по той же формуле, поэтому наш рендер с ней согласован. Проверить можно только сравнением
  снимков из игры.
- `--verify` печатает подробности по деталям с ошибкой > 60 px.

## 2026-12-07 — Этап 4: перенос вещей между мирами
- Связанные с предметом данные (декомпилированный сервер):
  - durability (itemId = uniqueId, gameId, durability) — OfflineLoad/Save/DeleteDurabilityRequest;
  - enchantments (gameId, itemId, stat0..2, magicEssenceCount, masterwork) — Requests.ServerSaving.OfflineLoad/SaveEnchantmentRequest;
  - свой дизайн предмета — inventory.versionId → itemVersions (name, revisionNumber, outlineData, outlineDataSize);
    таблица без gameId, versionId AUTOINCREMENT (OfflineSaveItemVersionRequest вставляет без id),
    загрузка — OfflineLoadMultipleItemVersionDefinitionRequest по списку versionId.
- `SaveEditor.ImportInventory`: копия инвентаря игрока из другой базы/мира; новые uniqueId из счётчика цели,
  новые строки itemVersions, копии durability/enchantments; слоты сохраняются, если свободны (экипировка 50–60 тоже),
  иначе первый свободный 0–49; всё в одной транзакции, при нехватке места — отказ. Неизвестный hashId — отказ.
- Tools: `players`, `transfer --from <db|папка> [--from-player] [--from-game]`. Источник читается из временной копии.
- Проверено: тест на копиях реального сохранения (хост → гость в той же базе: слоты без пересечений, прочность,
  дизайны, новые id); в игре — вещи из основного мира пользователя (только чтение, хэш файла не изменился) в новый
  мир `Sandbox/Xfer`: 16 предметов, шлем и доспех надеты (броня 1650, выносливость 504), прочность частичная как в
  исходнике, 2 своих дизайна; после выхода всё на месте. Тесты 29/29.
- Не проверено: зачарованные предметы (в доступных сохранениях их нет); вид предмета со своим дизайном в руке
  (outlineData перенесена байт в байт — гипотеза, что игра покажет его так же).

## 2026-12-07 — ROADMAP A1, A2, B1
- План работ сведён в `docs/ROADMAP.md`; дальше задачи выполняются по нему без подтверждений (решение пользователя).
- B1, логи сервера: `Logging.RemoteLogger` пишет в log4net только Error/Exception (KibanaLogger), поэтому
  `server.log` получает лишь ошибки. Последние — 05:30–05:40 (`OfflineSavePlayerSpawnPointRequest`: «10 values for 7
  columns» — запятая в числах ru-RU) — до исправления локали. С тех пор ошибок сервера нет; файл не «потерян».
- B1, клиент: 34 × KeyNotFoundException в `Game.Fauna.CreatureAudioEngine.Remove` (`dataDB.GetValue<CreatureData>(creatureKey)`),
  все в 17:32 — гость при отключении от хоста; исключение прерывает колбэк удаления Svelto. Исправление
  `BugFixes.cs`, `[Fixes] CreatureRemoveFix`: HarmonyX finalizer гасит только KeyNotFoundException этого метода
  (отписки StopNotify уже выполнены до этой строки, пропускается лишь остановка звука). Воспроизвести не удалось:
  одиночный клиент с убитым сервером и гость с убитым сервером хоста — ошибки не было и до финализатора не
  дошло (существа без данных не попались). Статус: установлено, в деле не наблюдалось.
- Оставшиеся ошибки клиента — из оригинала: «no durabilityNode on client» (DurabilityGUIEngineClient, гонка
  сообщений при загрузке), «Could not find renderer material» для ручек инструментов.
- A1: Diagnostics (DebugLog, сервер) — постфиксы `GodModeServerEngine.GodModeRequested` и сеттера
  `GodModeComponentImplementor.godModeEnabled`. F10 → GodMode при UserFlags=1: «GodMode component: godModeEnabled = True».
  Урон отменяет `ServerCharacterHealthEngine.CheckGodMode` (по коду); падением не проверяли.
- A2: Diagnostics (DebugLog, клиент) — префикс `Game.UI.FoodBarEngine.OnFoodPointsUpdate` (BarUpdate.targetValue).
  HungerRate=0 (мод RevivalWorld, LossPer* = 0): 100 всё время (≈5.5 мин, часть — ходьба). Контроль HungerRate=1:
  100 первые ≈3 мин (запас переваривания, MaxHungerDigestionPoints 50 — гипотеза), затем 59 → 56 к 6-й минуте.
- Конфиг возвращён (DebugLog=false, UserFlags=0, HungerRate=1), песочницы и сгенерированный мод удалены.

## 2026-12-07 — ROADMAP A3, B2
- A3: Diagnostics пишет `QualitySettings.shadowDistance` и `lodBias`. По умолчанию в мире 50 / 1.00; с
  `ShadowDistance = 300`, `LodBias = 4` — 300 / 4.00 в той же точке камеры (−561, 31.9, 799.6). На снимке тени
  деревьев появились на дальних склонах; время суток между снимками разное, сравнение глазом приблизительное.
- B2, причина наезжания: дамп всех `CanvasScaler` (Diagnostics, DebugLog) — у игры почти все холсты
  `ScaleWithScreenSize`, ref 5120×2880, `Shrink` (+ `CanvasCrosshair` ConstantPixelSize, `Trigger` ConstantPhysicalSize;
  `DevTools.Gui.CanvasScalerSetter` переключает Shrink/Expand на 21:9). Каждый холст — полный экран. UiScale > 1
  уменьшал виртуальный экран, и полноэкранные окна (главное меню, инвентарь, Esc) переставали помещаться.
- Решение (`GraphicsTweaks.ScaleUi`): > 1 — только холсты HUD по именам префабов (CanvasHotBar, HealthBar, StaminaBar,
  Hunger, Compass, QuestHUD, ToolIndicator, ToolFeedback, Crosshair, DamageIndicators, MessageBoard, Prompt, ChatCanvas);
  остальные — `min(UiScale, 1)`. Проверено при 1.5: HUD крупнее, меню/инвентарь/Esc как в оригинале, без наложений.

## 2026-12-07 — ROADMAP C1, E1: окно «Сохранения»
- Новый проект `src/CardLife.Manager` (WinForms, net10.0-windows, без дизайнера — разметка в коде). Работает только
  через `CardLife.Core`: чтение — новые статические `SaveEditor.Worlds/Players/Inventory(SaveDatabase, …)` на
  базе только для чтения (соединение закрывается после каждого запроса), правка — `SaveEditor.Open` (снимок
  before-edit, отказ при запущенной игре), восстановление — `SaveBackups.Restore`. Источник переноса читается из
  временной копии в %TEMP% (удаляется при закрытии окна).
- Список сохранений: `%LocalLow%\CardLife\CardLife` и `game\Sandbox\*`. Аргумент `--db <файл>` открывает только эту
  базу — так проверялось, не открывая основной мир пользователя.
- Таймер 2 с проверяет процессы игры (`SaveBackups.GameIsRunning`) и выключает кнопки правки.
- Проверено на песочнице Sandbox/Mgr: выдача (вишнёвая древесина 150 → 99 + 51, железная кирка) → игра показала
  их в слотах 1–3; при запущенной игре кнопки серые; восстановление снимка до выдачи → инвентарь пуст, появился
  before-restore; перенос из этого before-restore → 3 предмета вернулись; удаление кирки. Песочница удалена.
- README: раздел «Утилиты» (окно + консольные команды), обновлены «Что внутри» и описание `UiScale`.

## 2026-12-07 — ROADMAP C2: пакет для другого игрока
- `tools/New-FriendPackage.ps1` → `dist\CardLife-Revival-<версия>.zip` (dist в .gitignore): плагин (Release,
  `DeployToGame=false`), `src/GameFiles/Log4Net*.config`, `tools/package/{Install.ps1, Install.cmd, README.txt}`,
  `CardLife.Manager` (publish win-x64, framework-dependent — нужен .NET 10 Desktop Runtime). 1,3 МБ.
- Проверка чистоты: SHA-256 каждого файла пакета против всех dll/exe/json/config/orig/txt/png/assets/resS копии игры
  (без BepInEx, Logs, Sandbox; Log4Net*.config в копии — уже наши, вместо них сравниваются *.orig) и белый список
  имён сборок (CardLife., Microsoft., System., SQLitePCLRaw., e_sqlite3, K4os. — MIT-библиотека LZ4 для Core).
- Install.ps1 — автономный: BepInEx 5.4.23.6 с GitHub и тот же SHA-256, что у `Install-Revival.ps1`; *.orig для
  конфигов; отказ для `steamapps\common` без `-AllowSteamFolder` (проверка до любой записи; на оригинальной папке
  не запускался — правило 1, отказ проверен только чтением кода). Скрипты в UTF-8 с BOM: Windows PowerShell 5.1
  иначе читает кириллицу как ANSI и не разбирает файл.
- Проверено: свежая robocopy-копия → распаковка → Install.ps1 → `Cardlife.exe -revival-datadir Sandbox/Friend` →
  новый мир без ошибок входа → `Manager\CardLife.Manager.exe` из пакета видит мир и снимки. Копия удалена.
- Имя `README.txt` вместо кириллического: Compress-Archive в PS 5.1 может исказить не-ASCII имена в zip.

## 2026-12-07 — ROADMAP D1: текстуры картона в прототипе Godot
- AssetRipper 2.0.0 (github.com/AssetRipper, релиз 2026-08-24), `AssetRipper_win_x64.zip`, SHA-256
  `9a7ef0e7…1baf7` — совпал с `digest` релиза. `tools/Export-Assets.ps1`: `--headless --port`, POST `/LoadFolder`
  и `/Export/UnityProject` (форма `Path`, ответ 302), готовность — по строкам лога «Finished processing assets» /
  «Finished post-export». Экспорт копии игры: 13 412 ассетов, ~2 ГБ, ~70 с, в `extracted\assetripper` (вне git).
- Материалы деталей — код игры: `CraftingUtility.SetRendererMaterial` ставит `{ cardData.faceMaterial,
  cardData.edgeMaterial }`, `CardData.faceMaterial => Resources.Load<Material>(FaceMaterialName)`; индекс
  материала по имени детали `_MatA/_TrimA` → 0, `_MatB` → 1… из ресурсов рецепта (`GetCardData`).
  Отсюда ошибка B1 «Could not find renderer material» для `Pickaxe_Handle_MatB__drawn`: `_MatB` = индекс 1, а
  ресурс у выданной кирки один — ошибка оригинала, безвредна (деталь остаётся с прежним материалом).
- Default: `Materials/Card/M_AFlute_Face` (Standard: `_MainTex` T_Cardboard_Face_BC 1024², `_BumpMap` …_N,
  `_MetallicGlossMap` …_M) и `M_AFlute_Edge` (свой шейдер; T_Cardboard_Edge_BC 1024×128 — гофра).
  Из 170 материалов CardTypes.json 153 дают текстуру: 6 материалов руд (Carborundum, Mythril, Protonium) в
  ресурсах игры нет, у 5 пустой `_MainTex`, у 6 кристаллов шейдер без `_MainTex`.
- UV (`CraftingToolImporterThreadSafe`): торец `u = Σ длина · 0.125 / (2·полутолщина)`, `v` 0 у −h и 1 у +h;
  лицевые грани `CreateUvsFromCraftedPart`: x·−1, поворот −uvAngleOffset, `minUv + (v − minVertex)·|ΔUv|/|ΔVertex|`.
  Полутолщина в меше = `CardData.Thickness · 0.5` (`CraftingToolImporter.CreateMesh`).
- Core: `UnityMaterials` (Resources-путь → .mat → guid → файл по .meta, кеш `guid-index.tsv`),
  `CardTypes.Materials`. Исправлено: `GameDataSet.Get(type, "Default")` возвращал null (Default не входит в
  Resolved), из-за чего `SaveEditor` брал лимит стопки 99 из запасного значения, а не из CharacterBaseStats
  (совпадало случайно; с модом разошлось бы). Теперь Default — наложение записей Default по слоям.
- Гипотеза: у части моделей (PC_FK) minVertex/maxVertex не сохранены (у игры масштаб UV был бы бесконечным);
  прототип берёт рамку CardShape.UvBounds (совпадает с сохранённой у ~93% деталей). Проверить сравнением
  со снимком персонажа в игре.
- Проверено снимками: PC_FK — картон на гранях, гофра на торцах (`--debug-edges` подтвердил, что «узор» — торцы:
  тип Craft_Creature_PC_FK_0 нет в CardTypes → Default 0.125, торцы широкие); Tool_Pickaxe — гофра вдоль кромки.
  Нормали и металличность (_BumpMap, _MetallicGlossMap) пока не используются.

## 2026-12-08 — ROADMAP F1–F5: играбельный клиент на Godot
Цель пользователя — играть с друзьями (у всех CardLife куплена), ускоренный порядок: ядро и сеть сначала.
- Ландшафт свой (`Core.World`): шум Перлина, поле плотности, Surface Nets, куски 32³, копание шаром; voxelfarm.dll
  не используется (закрытая сторонняя DLL). Слои и жилы — своя раскладка (гипотеза), ключи — из `Terrain.json`
  (Drop, TerrainStats, CardType → текстура через CardTypes, как у картона).
- Время добычи — по коду `Game.Handhelds.ToolOperationTimeEngine.SetOperationTime` (проверено):
  BaseTime · materialToughness · (оптимально ? OptimumToolMultiplier : NonOptimumToolMultiplier) · множитель возраста;
  разрешено, если категории пересекаются и `minToolLevel ≤ Level`. Тест: рука по дереву 2.4 с.
- Флора: Flora → FloraModelParameters.ModelName, FloraDrops; постройки: Structure → CraftableResource.Model;
  существа: Creature → CreatureStats, CraftableResource.Model, CreatureDrops; еда: Consumable → ConsumableResources →
  ConsumableStats; голод: HungerPoints/HungerStates; день/ночь: DayNight (960 / 480 с).
- Гипотезы (по виду, проверить по коду, если понадобится точность): начало координат моделей флоры и построек —
  точка у земли; буфер пищеварения; скорость игрока 5 м/с при MoveSpeed 2 (существа в том же масштабе);
  радиус ямы = DigMineRadius × 3.2; поведение и спавн существ — упрощение (CreatureBehaviors/SpawnRules не перенесены).
- Найденные и исправленные ошибки: габариты моделей по прямоугольнику PNG (а не по контуру) — висящие аватары;
  RPC без связи не вызываются даже локально — fallback на локальное применение; коллизия нового куска появляется
  в физике со следующего шага — постановка игрока на землю через 3 кадра; гость терял вещи при выходе (Close рвёт
  соединение до отправки) — отчёт хосту при каждом изменении инвентаря.
- Проверка на одном ПК: хост + 2 клиента по 127.0.0.1 (позднее подключение получает правки, вещи гостя
  восстанавливаются), `--selftest`, `--combat-test`, тесты Core (40).

## 2026-12-08 — плагин 0.2.0: оптимизация и новые QoL
Решение: точная копия игры на Godot не делается (это воссоздание чужой игры); оригинал играбелен с плагином,
дальше развиваем плагин. Godot-клиент остаётся отдельным прототипом.
- Оптимизация. `Plugin.Update`: каждая функция в своём try/catch (`Safe`), ошибка одной не останавливает остальные,
  в лог — один раз. `GraphicsTweaks`: масштаб UI — постфикс `CanvasScaler.OnEnable` + пересчёт по `UiScale.SettingChanged`
  вместо `FindObjectsOfType<CanvasScaler>` раз в секунду; `Camera.main` (поиск по тегу) — раз в 30 кадров;
  `PlayerPrefs.GetInt("FOV")` и размер окна — раз в 10 кадров вместо каждого кадра.
- `[World] CraftSpeed`: `CraftTime` во всех `*Recipes.json` и `EnchantingRecipes.json`. Проверено по коду: сервер ждёт
  `recipe.CraftTime` (`GameServer.Crafting.ContinuousServerCraftingEngine`, `ServerEnchantingEngine`); поле float
  (`RecipeData`, `EnchantingRecipeData`) — пишем дробным.
- `[World] StackSize`: `CharacterBaseStats.InventoryResourceCountCap` (ushort). Предел стопки проверяет сервер
  (`InventoryMergeValidationServerEngine`, `ServerStorageEngine`, `CollectQuestRewardValidationEngine`) и клиент
  (`InventoryResourceCheckFreeSpaceEngine`, `SelectedCraftingRecipeEngine`). Меньше 99 не разрешаем: сохранённые
  стопки больше предела — неизвестное поведение (гипотеза: потеря излишка).
- `Qol.cs`: F12 скриншот (`ScreenCapture`), F8 скрыть/вернуть все корневые Canvas (как `HideUI` в
  `DevTools.ConsoleInterface`, но обратимо; панель SRDebugger не трогаем), F7 FPS, `MuteWhenUnfocused`
  (`AudioListener.volume`), `[Graphics] FullscreenMode` — игра переключает экран через `Screen.SetResolution(w,h,bool)`
  (`GraphicsMenuApplyOnChangeEngine`, `ResolutionCheck`), мы меняем `Screen.fullScreenMode`, только когда игра полноэкранная.
- Проверка: копия игры, `-revival-selftest-qol` (окно не в фокусе — клавиши Windows не доставляет): два снимка — с FPS
  и с FPS без интерфейса, лог без ошибок; мод RevivalWorld с `CraftSpeed=2` дал `CraftTime 0.5 → 0.25`,
  `StackSize=198` → `InventoryResourceCountCap 198`. Не проверено вживую: тишина при потере фокуса, Borderless, UiScale в мире
  после замены опроса на OnEnable, стопка 198 в самом мире.

## 2026-12-08 — плагин 0.3.0: исправления по логам, окно настроек, перезагрузка конфига
Чеклист доработки — `docs/MOD_CHECKLIST.md` (статусы, что ждёт проверки в мире).
- Разбор `game\Logs\client.log`/`server.log`: `Cannot parse Age` и `SqliteSyntaxException: N values for N columns`
  (`OfflineSavePlayerSpawnPointRequest`) прекратились 07.12 в 05:38 — с включением `InvariantCulture`.
- `AIClientSpawningEngine.Remove(AIClientAgentNode)` → `RecycleGameObject` → `GameObject.SetActive` уничтоженного объекта
  при `EnginesRoot.Dispose` (выход из мира): финализатор гасит только NRE (`CreatureRemoveFix`).
- `GuiCraftingToolDrawingSpaceView.TryBuildShape`: `BuildShapeIgnoreHoles` вернул false и `importedPartShape == null`,
  затем `importedPartShape.holes2D.Clear()` → NRE. Финализатор: NRE → `false` (`ShapeDrawFix`).
- Прочность: `DurabilityGUIEngineClient.OnServerNotifyChange` — «no durabilityNode on client» 127 раз для 7 предметов.
  Запись `DurabilityClientNode` создаёт только `DurabilityEngineClient.OnServerNotifyNewItem` (сообщение DurabilityNewItem;
  вариант AllPlayers сервер не использует — `CreateDurabilityServerNode` всегда с `IsBroadCast: false`). Гипотеза: при входе
  сообщение о вещах из базы приходит до подписки клиента. Исправление: если записи нет, создаём её из DurabilityUpdate
  (те же поля) штатным `OnServerNotifyNewItem` (`DurabilitySyncFix`). Члены найдены рефлексией при запуске — ошибок нет;
  в мире не проверено.
- `ConfigWatcher`: FileSystemWatcher → `ConfigFile.Reload` в основном потоке через 0,5 с; свою запись не перечитываем.
  Проверено: правка файла во время работы → «Config reloaded».
- Окно F11: вкладки «Мир» и «Графика и удобства» (FOV, лимит кадров, HUD, тени, LOD, полный экран, FPS, тишина,
  увеличение скриншота) — значения действуют сразу. Проверено снимком из `-revival-selftest-qol`.

## 2026-12-08 — плагин 0.4.0: улучшенная графика, панель HUD, приближение
- Графика игры: Post Processing Stack v2 (`Unity.Postprocessing.Runtime.dll`), deferred (`UseDeferredRendering`).
  `Game.QualitySettings.CameraSettingsEngine.UpdateSettings` по пресету `GameData\QualityWorldSettings.json` ставит
  `PostProcessLayer.antialiasingMode` (во всех пресетах AA = 1 — FXAA), `AmbientOcclusion/Bloom/ColorGrading.active`
  через `Game.GameCamera.PostProcessCameraImplementor`, тени, `layerCullDistances`. `GraphicsEnhance`: префикс
  UpdateSettings забывает сохранённые значения игры, постфикс/смена [Enhanced] — применить заново; исходные значения
  (AA, cull, AO mode/quality/intensity, grading, bloom, SSR, тени, анизотропия) запоминаются и возвращаются при выключении.
  API PPv2 сверено с декомпиляцией `Unity.Postprocessing.Runtime.dll` (во временной папке, в репозиторий не идёт).
  Проверено: в меню применяется к 1 камере без ошибок. Визуальное сравнение в меню ненадёжно (в меню идёт смена дня).
- HUD: `Game.Env.VFX.SkyDomeTextures_Controler` (публичные `animationAmount`, `m_isDay`; сеттер
  `lastServerDayNightVal`: день = значение < 0.5). Скорость анимации днём/ночью разная (`DayNightClientEngine`:
  AnimationTotalLength·0.5/LengthOfDay|LengthOfNight) — меряем по ходу игры. Сытость — `FoodBarEngine.OnFoodPointsUpdate`
  `BarUpdate.targetValue` (очки, лог DebugLog: 100 → 99.3 → 98.2). У здоровья и выносливости число уже есть
  (`LocalHealthVisualizationEngine` HEALTH_TEXT_FORMAT, `StaminaBarEngine.displayedText`).
- Приближение: LateUpdate, `fieldOfView` камеры персонажа, возврат к углу до приближения.
- Не проверено в мире: панель HUD, приближение, эффекты [Enhanced] на ландшафте.

## 2026-12-08 — 0.5.0: автотест в мире, установщик, яркость ночи
- `AutoTest` (`-revival-autotest <сценарий>`): сценарий по строкам, нажимает кнопки UI по тексту
  (`Button.onClick.Invoke`), ждёт мир, делает снимки, меняет конфиг, пишет `BepInEx\autotest.log`.
  Кнопки на экране смены сцены сначала падают с NRE: `click` повторяет до 5 раз через 2 с.
  Точное совпадение текста приоритетнее частичного (`СОЗДАТЬ` ≠ `СОЗДАТЬ/ ОДИНОЧНАЯ ИГРА`).
  Сценарии: `tools\autotest\new-world.txt`, `world-graphics.txt`.
- **Проверено в мире (песочница `Sandbox/autotest`):** создание персонажа и мира, «Продолжить» (повторный вход в тот же мир),
  панель HUD (`День, до ночи 8:56 | X -561 Y 31 Z 800 С 0° | Сытость 100`, часы), приближение (снимок), скрытие HUD,
  [Enhanced] вкл/выкл, SMAA↔TAA, пресеты цвета, дальность ×3 — всё применяется к 1 камере, исключений нет.
  Cinematic в мире заметно теплее и контрастнее, разница вкл/выкл видна по теням (AO).
- `[Enhanced] NightBrightness` (0–2 EV): ночью плавно (~8 с/EV) добавляет `ColorGrading.postExposure`;
  день/ночь — `SkyDomeTextures_Controler.IsDay`. По умолчанию 0. Ночью в мире не проверено.
- **Установщик** `src\CardLife.Installer` → `CardLife-Revival-Setup.exe` (WinForms, net472 — .NET Framework есть в Windows 10/11,
  отдельный рантайм не нужен). Ищет игру: реестр Steam (`SteamPath`/`InstallPath`) → `steamapps\libraryfolders.vdf` →
  `appmanifest_920690.acf` (`installdir`). Вшиты: BepInEx 5.4.23.6 (SHA-256 сверяется при сборке), плагин, 2 конфига log4net.
  Ставит BepInEx только если его нет (и запоминает это в `revival-install.txt`), сохраняет `*.config.orig`, ярлык на рабочем
  столе → `Cardlife.exe` напрямую. Удаление: плагин, ярлык, конфиги из `.orig`, `Mods\RevivalWorld` (по файлу-маркеру),
  BepInEx — только если ставил он и в `plugins` больше ничего нет. Тихий режим: `/install|/uninstall /path <папка> /log <файл>`.
  **Проверено на свежей robocopy-копии оригинала** (`verify-clean`): установка → игра дошла до мира (новый персонаж,
  HUD работает) → удаление → все файлы оригинала на месте, хэши `Log4Net*.config`, `ServerConfig.json`,
  `Assembly-CSharp.dll` совпадают; лишние только созданные самой игрой логи, `Screenshots`, `Sandbox`.
- Запуск через Steam (кнопка «Играть»): гипотеза — Steam может запускать `launcher.exe` (EAC), который требует сервис EAC.
  Проверить: запустить из Steam после установки и посмотреть `BepInEx\LogOutput.log`. Поэтому установщик делает ярлык на
  `Cardlife.exe`; `steam_appid.txt` в папке игры есть, Steam должен быть открыт.

## 2026-12-08 — 0.6.0: прочность числом, автопродолжение, запуск из Steam
- **Что запускает Steam:** разбор `Steam\appcache\appinfo.vdf` (v29, запись app 920690, только чтение) — в launch-конфиге
  `launcher.exe` с аргументом `-steam`. Это EAC Launcher; `EasyAntiCheat\Launcher\Settings.json` → `Cardlife.exe`.
  Старой службы `EasyAntiCheat` в системе нет (есть только `EasyAntiCheat_EOS`), лаунчер полезет её ставить через
  `EasyAntiCheat_Setup.exe` (UAC) — не проверяли (установка стороннего ПО; запуск тронул бы оригинальную папку).
  Решение: параметр запуска Steam `"<папка>\Cardlife.exe" %command%`. Игра получит argv[1] = путь к launcher.exe:
  `AccountUtility.IsPlayerIdPassed` проверяет GUID и вернёт false, `GetPublicIdAndToken` в офлайн-ветке не вызывается
  (запуски с `-revival-datadir` первым аргументом это подтверждают). Установщик: кнопка «Запуск из Steam…» копирует
  строку и объясняет, куда вставить. Steam-конфиг (`localconfig.vdf`) сам не правим. Через Steam не проверено.
- **Прочность числом:** постфикс `DurabilityGUIEngineClient.SetBarAndColors`; текст — дочерний объект `DragAndDropCell`
  (иерархия ячейки: `Empty`, `Full/Icon/Counter`, `Voxel Fragment`, `Full_Broken`, `Durability_Container`; ячейка 170×170
  единиц холста `CanvasHotBar`). Первая версия была невидима: шрифт 11 при ячейке 170 и `VerticalWrapMode.Truncate`
  (строка NotoSans 37 выше поля 44 → не рисуется). Размер шрифта — 0.22 высоты ячейки, вертикальный Overflow.
  **Найдена особенность оригинала:** полосы на панели быстрого доступа обновляются только при открытии инвентаря
  (`OnScreenWasOpened(InventoryScreen)`) — новые инструменты без полосы. Мод вызывает этот метод раз в 2 с.
  Проверено автотестом `qol-durability-night.txt` (выдача `SROptions.GiveTools/GiveWeapons` с `UserFlags = 1`): `100%`
  на всех ячейках, снимок.
- **Автопродолжение** `[QoL] AutoContinue` / `-revival-continue`: `ButtonNEW_Continue.onClick` после появления меню,
  Shift — отмена. Проверено: «Continue pressed» → сервер стартовал через ~15 с → мир загружен.
  (Первая попытка не работала: многострочная замена в PowerShell не совпала по переводам строк, блок не попал в файл.)
- **Яркость ночи** проверена в мире (`forcenight 1`, NightBrightness 1.5 → заметно светлее, снимки).
- `CreatureRemoveFix` теперь гасит и NullReferenceException из `CreatureAudioEngine.Remove` при выходе
  (`EventManager.PostEvent` уничтоженного объекта, лог 02:16).
- Окно F11: непрозрачная подложка (сквозь стандартный скин IMGUI просвечивали кнопки меню).
- Вылет NVIDIA (`nvwgf2umx`, `NVENCODEAPI_Thunk`) ещё 2 раза на ~8 загрузок, в конце загрузки мира. Плагина в стеке нет.
  Гипотеза: запись игры сторонней программой (запущен Discord: клипы/оверлей). Проверить: выключить оверлей и клипы
  Discord и NVIDIA, посчитать вылеты на 20 загрузках.

## 2026-12-08 — 0.7.0: смерть и числа урона
- **Смерть (разбор):** клиент `Game.Character.CharacterDeathEngine.OnDeathStateChange` (получает `SerializedDeathState`
  {state: alive/diedHunger/diedPvP/diedPvE, ownerId, attackerId}) → для своего игрока ставит тег `DEAD_PLAYER`, затем
  `SendRespawnRequest()` пишет позицию персонажа в `spawnPointRequest` → сервер
  `GameServer.Inventory.ServerDeathDropCrateEngine.OnDeathPositionDetermined(playerId, ref SerialisedVector3)`
  (код `OnSpawnPointNeeded`): если игрок мёртв и есть что ронять — `ServerDropCrateUtilities.TryFindDropCrate` и перенос
  всех ячеек инвентаря и экипировки, кроме `ISoulResource`. Сервер объявляет смерть в
  `GameServer.Character.ServerCharacterHealthEngine.Die(node, DeathState, attackerId)`. Команды «умереть» в SROptions нет.
- **KeepInventoryOnDeath** (`[World]`, по умолчанию выкл.): префикс `OnDeathPositionDetermined` → false. Метод зовётся и
  при входе в мир (лог сервера), там оригинал выходит по `isDead == false` — пропуск безвреден.
- **Метка смерти** (`[HUD] DeathMarker`): префикс `SendRespawnRequest`. Первая версия не срабатывала: `FindWithTag("LocalPlayer")`
  к этому моменту пуст, тег уже `DEAD_PLAYER` — берём кэш объекта из `Hud`. Файл `revival-deathpoint.txt` в
  `Application.persistentDataPath`. Вторая ошибка нашлась на проверке установщика (возрождение в 38 м, строки нет): пока открыт экран смерти, персонаж стоит в точке смерти, и правило «ближе 4 м — снять» срабатывало сразу. Теперь снимается только после того, как игрок отошёл дальше 8 м. Повтор: после «ОЖИТЬ» «Вещи после смерти: 51 м →» (точка восточнее, взгляд на север — верно).
- **Числа урона** (`[QoL] DamageNumbers`): префикс `Game.UI.WorldHealthBarEngine.OnHealthUpdate(ref BarUpdate)`; источник —
  `ObsoleteAIAgentDamageEngine` (сервер, `FaunaHealthUpdate`, `snapTarget = health`). Урон = прошлое значение − новое.
  Общий помощник `SveltoQuery` (TryQueryEntityView по DEPRECATED_GROUP через рефлексию).
- **Проверка:** тестовый хук `die` (флаг `BepInEx\revival-test-die` → сервер вызывает свой `Die`). Автотесты в
  `Sandbox/autotest`: по умолчанию после «ОЖИТЬ» хотбар пуст; с `KeepInventoryOnDeath` 10 инструментов на месте; включение
  во время игры (`set` + `save`) сервер подхватил через ConfigWatcher. Строка HUD «Вещи после смерти: 50 м ↗» и отрисовка
  чисел — снимки. Числа урона в настоящем бою — гипотеза (существ в песочнице не искали).
- Автотест: `set` не пишет файл (`SaveOnConfigSet = false`), для сервера нужна новая команда `save`.
- `Safe()`-слотов стало больше 16 — массив `Failed` увеличен до 24.
