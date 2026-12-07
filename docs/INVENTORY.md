# Этап 0. Инвентаризация CardLife 1.0.62.02

Дата: 2026-12-07. Источники: файлы копии игры `game\`, декомпиляция ilspycmd 9.1
(`decompiled\`, в git не попадает), один тестовый запуск клиента (`captures\run0_offline0.txt`).
Пути к классам даны относительно `decompiled\client\Assembly-CSharp\`.

Обозначения: ✅ подтверждено, ✏️ уточнено или исправлено, ❓ гипотеза (как проверить — указано).

---

## 1. Сводка

1. Все обращения к сервисам Freejam идут через один базовый класс
   `Requests.Lobby.Web\BaseWebRequest.cs`: **79 запросов**, все POST с JSON-телом
   (кроме `GET status/devmsg`). URL = значение из `ServerConfig.json` + путь.
   Полный каталог с полями запросов и ответов: [api/REQUESTS.md](api/REQUESTS.md).
2. **Режим `-offline` в игре есть и почти полностью локальный.** Клиент и сервер
   переключаются на локальные фабрики: авторизация берётся из файла, миры хранятся в SQLite,
   сеть — UNet через `localhost:5055` вместо Photon. Блокирует только отсутствие
   офлайн-файла `%LocalLow%\CardLife\CardLife\data`, который игра пишет **лишь после
   успешного онлайн-входа**. Подтверждено запуском: «Offline data file not found!» →
   «Offline User Verification Failed: Invalid player id».
3. Офлайн-файл не подписан. Это JSON, зашифрованный симметрично (Rijndael-256/CBC,
   PBKDF2) ключом `SystemInfo.deviceUniqueIdentifier` этой же машины. Его можно
   сгенерировать штатным кодом игры (`OfflineDataStore.Save()`) из BepInEx-плагина
   или пропатчить проверку. Подробности — на этапе 1.
4. Онлайн-мультиплеер шёл через **Photon Cloud (PUN classic)** с AppID Freejam, а
   сохранения онлайн-миров хранились на live-save (`inventory/*`). Офлайн-сеть — UNet
   с адресом `localhost`, зашитым в код. Для LAN-коопа понадобится патч (риск, см. §8).
5. `launcher.exe` — это стандартный **EasyAntiCheat Launcher**, не обязателен.
   `Cardlife.exe` запускается напрямую. Без лаунчера EAC на клиенте не активируется,
   а на сервере EAC включается только флагом `-EAC`.

---

## 2. Проверка раздела «Что уже известно»

| Утверждение из CLAUDE.md | Статус | Доказательство / уточнение |
|---|---|---|
| Версия 1.0.62.02, AppID 920690, ~3,7 ГБ | ✅ | `Version.txt`, `steam_appid.txt`; 3,45 ГиБ ≈ 3,7 ГБ |
| Unity 2018.3.5f1, Mono, .NET 4.x, без IL2CPP | ✅ | строка `2018.3.5f1` в `globalgamemanagers`; `boot.config: scripting-runtime-version=latest`; нет `GameAssembly.dll`; есть `MonoBleedingEdge\` |
| Ключевые сборки | ✅ | `Cardlife_Data\Managed\`. Дополнительно: DOTween, Fabric (аудио), BehaviorDesigner, TextMeshPro, PostProcessing, `UnityEngine.Networking.dll` (UNet) |
| Нативные плагины | ✏️ дополнено | `Cardlife_Data\Plugins\`: `steam_api64.dll`, `EasyAntiCheat.dll`, `sqlite3.dll`, `voxelfarm.dll` (воксельный ландшафт), `opencvforunity.dll`, `opus_egpv.dll`/`libspeexdsp.dll`/`AudioIn.dll` (голос), `RenderingPlugin.dll`, `WindowsProcessLoader.dll`, VC++ runtime |
| Два exe; клиент сам запускает сервер | ✅ | `FrontEnd\StartGameServerCommand.cs`: `CardlifeGameServer.exe -batchmode -nographics [-offline] -logFile serverOutputLog`, рабочая папка — корень игры |
| `CardlifeGameServer_Data` со своими данными | ✅ | Сборки сервера отличаются по размеру, но набор из 79 HTTP-запросов совпадает (код общий) |
| ServerConfig.json: адреса | ✅ / ✏️ | Читает `Game.Utilities\ServerConfigReader.cs` через `JsonUtility.FromJsonOverwrite`. **Ключ `PhotonUrl` игрой не читается**: в классе `ServerConfig` такого поля нет. Есть неописанное поле `IsDev` (bool) и `GameServerPathEditor`/`GameServerExeEditor`. Значения по умолчанию в коде — `http://` (auth `:3000`, IP 52.30.18.118) |
| Логи log4net по UDP | ✅ | `Logging\RemoteLogger.cs` → `XmlConfigurator.ConfigureAndWatch("<Data>/../Log4NetClient.config")` (сервер — `Log4NetServer.config`), порог WARN |
| Флаг `-offline`, строки офлайн-режима | ✅ | `Game.Utilities.Account\AccountUtility.cs:IsOffLineModeEnabled()` = `-offline` в аргументах **или** Steam запущен, но `!SteamUser.BLoggedOn()` |
| Гипотеза: офлайн проверяет кэшированный файл после онлайн-входа | ✅ подтверждено | Файл пишет только `Requests.Client\ValidatePlayerRequestSteamClient.ProcessResponse` (успешный онлайн-вход). Читают его `Requests.Offline\OfflineValidatePlayerRequest`, `Requests.Client\OfflineValidatePlayerRequestSteamClient`, `Requests.Server\OfflineValidatePlayerRequestServer` |
| `/OffLineDB_`, `/savedata.bytes` | ✅ / ✏️ | `SQL.SQLite\SQLiteUtility.cs`: `%persistentDataPath%/OffLineDB_<publicId>.db` (офлайн-миры), `user_<publicId>.db` (клиентский кэш), `server_<name>.db` (онлайн-сервер, имя `clinventory_dev`). `savedata.bytes` лежит в `Cardlife_Data\` и относится к «Cardygon» (рисунки крафта): `Requests.Local\SaveCardygonRequest.cs` |
| GameServerToken, NewSteamUser, offlineccu, LoginResult | ✅ | `NewSteamUser` = ответ HTTP 202 на `auth/steamauthenticate` (тело = временный токен) → экран выбора ника → `auth/steamchoosedisplayname`. `gameserver/offlineccu` клиент шлёт раз в 60 с в офлайн-игре (`Game.Offline\ReportOfflineCCUEngine.cs`); при ошибке только пишет в лог |
| Сохранения — SQLite с таблицами … | ✅ / ✏️ | Таблицы создаются динамически (`SQL.SQLite\SQLiteAsync.cs`, `CREATE TABLE IF NOT EXISTS`). Найдено 24 имени: buildings, durability, enchantments, exclusionzones, gametime, globaldata, inventory, itemVersions, modifiedflora, playerSpawnPoints, questconditions, quests, spawnpoints, storagechests, storageChestsTable, terrain, terrainoreseed, userlogin, usersWorldMaps, GamesWithCreatedCharacter, LastCraftedItemVersion, LastPlayedGame, LocalGames, MaxCraftedItemVersion. Схема — этап 1 |
| Photon «как минимум для чата» | ✏️ исправлено | Photon (PUN classic, `PhotonNetwork.ConnectUsingSettings("v1.0")`) — **основной транспорт онлайн-игры** клиент ↔ сервер (`NetworkImplementation.Plugins.Pun.*`). Кроме того, есть Photon Chat и Photon Voice. AppID зашиты в `Game.Utilities\CardLifePhotonSettings.cs`. В офлайне вместо него UNet (`Multiplayer.NetworkImplementation\*UNet.cs`) |
| EAC включается/выключается | ✅ | Сервер: `EAC\EACServerEngine.cs` — только при аргументе `-EAC`, иначе «EAC protection disabled». Клиент: `EAC\EACClientEngine.cs` — инициализация только если `Runtime.IsActive()` |
| Mods\ подменяют JSON из GameData\ | ✅ | `Mods\ReadMe.txt`; моды выбираются при Host/Singleplayer; папка внутри Mods = один мод |
| Почти все данные в JSON | ✅ | 120+ файлов в `GameData\`, плюс `GameData\AIServerParameters`, `ExportedModels`, `LocalizationFiles`; `ServerGameData\FloraPlantingRules.json` |

### Дополнительные находки

- **`hgdb`** в корне игры — хэш папки `GameData` (`GameFramework\MainLevel.cs:IsGameDataHashValid`,
  `HashcodeUtility.CalculateHashcodeForFolder`). ❓ Что происходит при несовпадении
  (правка JSON без папки Mods), разберу на этапе 1.
- **`Cardlife.exe.eac`** — заглушка-«stub» (текст «this shouldn't be necessary when we get a
  fixed set of dlls»). `installscript.vdf` ставит службу EAC при установке через Steam.
- **Steam:** `SteamManager` вызывает `RestartAppIfNecessary(AppId_t.Invalid)`, то есть
  перезапуска через Steam нет. Благодаря `steam_appid.txt` `SteamAPI.Init()` проходит и при прямом
  запуске, если Steam открыт (подтверждено логом: «Steam initialized»). Если Steam не запущен,
  игра идёт по ветке «mail/pass» (`ValidatePlayerRequestClient`) с GUID и токеном из аргументов.
- **Баг с локалью (подтверждён):** на системе ru-RU `RecipeData` разбирает `Age` через
  `float.TryParse` без InvariantCulture. В логе ~690 ошибок «Cannot parse Age 1.0 …», `numericAge = -1`
  для рецептов. Вероятно, есть и другие места с `float.Parse`. Исправление (этап 2/3):
  плагин выставляет `CultureInfo.InvariantCulture` при старте.
- **Отладочное:** `CharacterSpawnerEngine.UseSpectatorCam()` — камера-наблюдатель, если последний
  аргумент `SuperSecretPassCode`; `RequestTest` (MonoBehaviour) — тестовый запрос к старому auth.

---

## 3. Запуск: launcher.exe и Cardlife.exe

### launcher.exe
- VersionInfo: `EasyAntiCheat Ltd / EasyAntiCheat Launcher / eac_launcher.exe`.
- Конфиг: `EasyAntiCheat\Launcher\Settings.json`: `executable = Cardlife.exe`,
  `use_cmdline_parameters = 1` (свои аргументы передаёт игре), `parameters = ""`.
- Функция: загружает `EasyAntiCheat_x64.dll`, ставит или проверяет службу EAC, показывает
  сплэш и запускает `Cardlife.exe`. Своей логики авторизации нет.
- **Вывод: не обязателен.** Без него не активируется только клиентский EAC (`Runtime.IsActive() == false`).
  ❓ Проверить при входе в мир, что клиент без EAC пускают на локальный сервер. По коду
  сервер без `-EAC` клиентов не проверяет.

### Аргументы командной строки (найдены в коде)

| Аргумент | Где | Действие |
|---|---|---|
| `-offline` | клиент и сервер, `AccountUtility.IsOffLineModeEnabled` | Офлайн-фабрики: авторизация из файла, SQLite-сохранения, UNet; кнопка «Играть онлайн» неактивна |
| `-demo` | `AccountUtility.IsDemo_…` | Демо-режим |
| `argv[1]` = GUID, `argv[2]` = токен | `AccountUtility.GetPublicIdAndToken` | publicId/токен для входа без Steam (`auth/token/`) |
| `-logFile <base>` | `CustomLogger` | Имя лог-файла: `<base>0..10.txt` (ротация на 11 файлов). Unity тоже использует этот флаг |
| `-EAC` | сервер, `EACServerEngine` | Включить серверный EAC |
| `-INFINITESERVER` | сервер, `MainGameServer.BuildInfiniteServers` | Сброс ландшафта, распад построек (режим официальных серверов) |
| `-batchmode -nographics` | сервер (стандартные Unity) | Так сервер запускает клиент |
| `SuperSecretPassCode` (последний аргумент) | `CharacterSpawnerEngine` | Камера-наблюдатель |
| `-screen-fullscreen/-width/-height` | Unity | Работают (проверено запуском) |

Прямой запуск проверен: `Cardlife.exe -offline -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -logFile …`
из папки `game\` при запущенном Steam. Клиент стартует, читает ServerConfig.json, проходит
SteamAPI.Init, загружает GameData и падает на офлайн-проверке (см. §6). Сервер не запускался.

---

## 4. HTTP-запросы

Механика (`Requests.Lobby.Web\BaseWebRequest.cs` и наследники `BaseWebRequestAnswerOnComplete*`,
`BaseWebRequestAnswerOnFail`):

- URL: `ServerConfigReader.Get{Auth|Lobby|Inventory}Url()` + путь. При сетевой ошибке клиент
  переключается на `Fallback*Url`, если основной URL ни разу не сработал.
- Запрос: `UnityWebRequest`, тело = `UTF8(JsonUtility.ToJson(dependency))` (или `"fakeBody"`, если
  dependency = null), заголовок `Content-Type: application/json`, до 3 попыток.
- Ответ: 200 → `JsonUtility.FromJson<ResponseType>` (или бинарный формат GhostSharp для
  `getstructures*`, `getterraincells*`). 205 → режим техобслуживания. Запросы без ResponseType ждут
  только 200. Класс может принять и другие коды через `AreProcessExceptionValid`
  (так обрабатывается 202 = NewSteamUser).
- **HTTPS не требуется**: URL берутся как есть, значения по умолчанию в коде — `http://`.
  Значит, эмулятор на `http://localhost:PORT/api/` подключается только правкой ServerConfig.json.
  `ServicePointManager.ServerCertificateValidationCallback` к `UnityWebRequest` не относится.
- Сериализация — Unity `JsonUtility`: только public-поля и `[SerializeField]`, имена
  чувствительны к регистру, свойства игнорируются, `Dictionary` не поддерживается, `char`
  сериализуется числом (❓ проверить на трафике), `long` — числом.

### Сводка по сервисам

| Сервис (ключ ServerConfig) | Кол-во | Пути | Кто вызывает | Нужен в `-offline` |
|---|---|---|---|---|
| Auth (`AuthUrl`) | 7 | `auth/steamauthenticate`, `auth/token/`, `auth/steamchoosedisplayname`, `auth/temporarygetuserid/`, `auth/getaccountid`, `auth/getownerdisplaynames` | клиент (вход), сервер (проверка игроков, имена владельцев) | нет: офлайн-фабрики `LocalAuthRequestFactoryClient` / `OfflineServerLobbyRequestFactory` |
| Lobby (`LobbyUrl`) | 12 | `client/{games,create,entergame,enterlocalgame,transaction}`, `gameserver/{gameserverupdate,generateId,getgameserversettings,offlineccu,resume,setplayers}`, `GET status/devmsg` | фронтенд (список серверов, хостинг), сервер (регистрация в лобби) | только `gameserver/offlineccu`, ошибка не блокирует; `devmsg` в офлайне отключён |
| Inventory (`InventoryUrl`) | 60 | `inventory/*` (54) — сохранения онлайн-миров: постройки, ландшафт, инвентарь, сундуки, квесты, прочность, чары, флора, точки спавна, игровое время, ID; `inventoryclient/*` (5) — клиент подгружает постройки и ландшафт по ячейкам, туман войны | сервер (онлайн), клиент (`inventoryclient`) | нет: `LocalSinglePlayerServerSavingRequestFactory` / `LocalSinglePlayerClientSavingRequestFactory` → SQLite `OffLineDB_<id>.db` |

Полный список путей, классов, тел и ответов — в [api/REQUESTS.md](api/REQUESTS.md)
(сгенерировано `tools\Export-ApiCatalog.ps1`).

### Прочие внешние обращения (не через BaseWebRequest)

| Что | Адрес | Где | Блокирует игру? | Действие на этапе 2 |
|---|---|---|---|---|
| Аналитика DeltaDNA | `http://collect9819crdlf.deltadna.net/collect/api`, `engage9819…` | `Framework.Analytics\DeltaDNAAnalyticsEvent.cs` | ❓ вероятно нет (асинхронный SDK) | заглушить в плагине |
| log4net UDP | `logs.freejamgames.com:4650` / `:4660` | `Logging\RemoteLogger.cs` + `Log4Net*.config` | нет (UDP) | переписать конфиг на локальный файл |
| Photon Cloud (PUN) | NameServer `ns.exitgamescloud.com` + AppID | `NetworkingPeer.cs` (firstpass), `ClientConnectionPun`/`ServerConnectionPun` | только онлайн-режим | в офлайне не используется |
| Photon Chat / Voice | Photon Cloud, отдельные AppID | `Game.Chat\ChatAutoConnect.cs` и др. | ❓ проверить в мире | заглушить, если мешает |
| Определение публичного IP | `http://checkip.dyndns.org/` | `Requests.Local\FetchIPRequest.cs` | нет: `Execute()` не делает запрос, метод с WWW не вызывается | — |
| FTP-телеметрия | `ftp://ftp.drivehq.com/...` (логин и пароль зашиты в коде, в документацию не переносятся) | `Requests.Local\Send{Craft,Playtime,Feedback,CardygonData}Request.cs` | нет (отдельный поток, try/catch) | **отключить в плагине**: `SendCraftRequest` отправляет JPG нарисованного предмета после крафта (`CraftingToolPresenter.PostAnalytics`) |
| Steamworks | локальный Steam-клиент | `SteamManager`, `SteamUser.GetAuthSessionTicket` | нет: без Steam ветка «mail/pass» | — |
| Ссылки в браузере | store.steampowered.com, cardlifegame.com | `BuyOnSteam`, `OpenShopUrlEngine` | нет | — |

---

## 5. Режимы и фабрики запросов (кратко, детали — этап 1)

| Компонент | Онлайн | `-offline` |
|---|---|---|
| Авторизация, клиент (`FrontEnd\MainFrontEnd.SetupContainer`) | `AuthRequestFactory` → HTTP | `LocalAuthRequestFactoryClient` → `OfflineDataStore` |
| Лобби, сервер (`GameServer.GameFramework\MainGameServer`) | `ServerLobbyRequestFactory` → HTTP | `OfflineServerLobbyRequestFactory` (только `OfflineValidatePlayerRequestServer`) |
| Сохранения, сервер | `ServerSavingRequestFactory` → `inventory/*` | `LocalSinglePlayerServerSavingRequestFactory` → SQLite `OffLineDB_<id>.db` |
| Сохранения, клиент (`GameFramework\MainLevel.SetupRequestFactories`) | `ClientSavingRequestFactory` → `inventoryclient/*` | `LocalSinglePlayerClientSavingRequestFactory` → тот же SQLite |
| Сеть клиент ↔ сервер | PUN (Photon Cloud), комнаты по имени | UNet, `localhost:5055`, каналы ReliableFragmented + UnreliableFragmented |
| EAC | клиент через лаунчер, сервер с `-EAC` | клиент без лаунчера неактивен, сервер без `-EAC` |

---

## 6. Офлайн-авторизация (предварительно)

- Файл: `Path.Combine(Application.persistentDataPath, "data")` →
  `%USERPROFILE%\AppData\LocalLow\CardLife\CardLife\data` (company и product из `app.info`).
  На этой машине папки нет: онлайн-вход здесь ни разу не выполнялся.
- Содержимое: `JsonUtility.ToJson(OfflineData{ lastLoggedPublicIdKey, lastLoggedDisplayName,
  lastLoggedUserFlags, lastLoggedPurchases, demo })`, шифрование `OfflineSinglePlayer\ReversibleCipher`:
  base64(salt[32] ‖ iv[32] ‖ Rijndael(BlockSize = 256, CBC, PKCS7, key = PBKDF2-SHA1(passphrase, salt, 1000) → 32 байта)),
  passphrase = `SystemInfo.deviceUniqueIdentifier`.
- Подписи и сверки с сервером нет. Привязки к SteamID нет, только к машине через
  deviceUniqueIdentifier. publicId — любой GUID, от него зависят имена файлов `OffLineDB_<id>.db`.
- Тонкость: Rijndael с блоком 256 бит не поддерживается в .NET Core / .NET 10
  (`Aes` = блок 128 бит). Поэтому внешний генератор на .NET 10 потребует BouncyCastle.
  Проще генерировать файл из BepInEx-плагина штатным `OfflineDataStore` (Mono, `RijndaelManaged` есть).

---

## 7. Состояние окружения

| Что | Состояние |
|---|---|
| .NET SDK | 9.0.318. **.NET 10 SDK не установлен**: договорились поставить перед этапом 2 |
| ilspycmd | 9.1.0.7988 в `tools\ilspy\` (новые версии требуют SDK новее 9) |
| Декомпиляция | `decompiled\{client,server}\Assembly-CSharp[-firstpass]`, `decompiled\client\Svelto.*` |
| git | репозиторий инициализирован, `.gitignore` исключает `game/`, `decompiled/`, бинарники, `tools/ilspy/` |
| Steam | запущен; тестовый запуск прошёл SteamAPI.Init |

---

## 8. Риски и открытые вопросы

1. **LAN-кооп (этап 2C).** Офлайн-клиент жёстко подключается к `localhost:5055`. Офлайн-сервер
   выдаёт **каждому** подключившемуся личность из своего файла `data`
   (`OfflineValidatePlayerRequestServer` игнорирует присланный publicId). Два игрока получат один
   publicId. Вероятно, нужен патч: адрес хоста, локальная проверка игроков, а в UI — ввод
   IP вместо списка серверов Photon. Альтернатива — онлайн-ветка с эмулятором Lobby/Inventory/Auth
   плюс собственный Photon-сервер; это сложнее и требует стороннего ПО.
2. **Проверка хэша GameData (`hgdb`).** ❓ Блокирует ли что-нибудь при изменённых файлах.
3. **Photon Chat/Voice в офлайне.** ❓ Не мешают ли загрузке мира: проверю после обхода офлайн-проверки.
4. **Локаль ru-RU** ломает разбор чисел (подтверждено для рецептов). Возможны скрытые
   игровые баги: прогрессия по «возрасту» рецептов.
5. Онлайн-сохранения на live-save утеряны вместе с серверами Freejam. Восстановить можно
   только локальные `OffLineDB_*.db` (если у пользователя они были).

---

## 9. Следующий шаг (этап 1, после подтверждения)

- ARCHITECTURE.md: путь запуска фронтенд → MainLevel → сервер; полный поток авторизации;
  UNet-протокол офлайна (сообщения, `NetMessageServerSender`/`Listener`); схема SQLite
  (колонки по `LocalSinglePlayer*SavingRequestFactory`); Svelto.ECS (engines, группы);
  проверка `hgdb`; что именно делает клиент при входе в офлайн-мир.
- Решить, как обходить офлайн-проверку (генерация файла или патч) — это будет предложение
  к плану этапа 2.
