# Этап 1. Архитектура CardLife 1.0.62.02

Дата: 2026-12-07. Пути к классам — относительно `decompiled\client\Assembly-CSharp\`.
Серверная сборка (`CardlifeGameServer_Data`) содержит тот же код. Какая ветка исполняется,
решают флаги и тип процесса (сцена `MainGameServer`).
Обозначения: ✅ проверено по коду или запуском, ❓ гипотеза (с методом проверки).
Связанные документы: [INVENTORY.md](INVENTORY.md), [api/REQUESTS.md](api/REQUESTS.md),
[SAVE_FORMAT.md](SAVE_FORMAT.md).

---

## 1. Общая картина

```
launcher.exe (EAC, необязателен)
   └─► Cardlife.exe ─ сцена FrontEnd ─ MainFrontEnd (Svelto context)
          │   авторизация: онлайн (Auth API) | офлайн (файл data)
          │   меню: одиночная / хостинг / список серверов
          ├─► пишет GameServerSettings.json, запускает CardlifeGameServer.exe
          │      └─ MainGameServer: мир, ИИ, сохранения (Inventory API | SQLite)
          └─► сцена MainLevel ─ MainLevel (клиентский мир)
                 └─ сеть клиент↔сервер: Photon PUN (онлайн) | UNet localhost:5055 (офлайн)
```

Три корня композиции Svelto (`ICompositionRoot`): `FrontEnd\MainFrontEnd`,
`GameFramework\MainLevel`, `GameServer.GameFramework\MainGameServer`. Подробнее в §8.

Режим выбирается одним признаком `AccountUtility.IsOffLineModeEnabled()` = аргумент
`-offline` **или** Steam запущен без входа в сеть (`!SteamUser.BLoggedOn()`). Сервер получает
`-offline` от клиента (`StartGameServerCommand`).

---

## 2. Путь запуска

### 2.1 Клиент: FrontEnd ✅
`MainFrontEnd.SetupContainer` → `RequestPlayerId` (корутина):

1. Выбор фабрики авторизации: `AuthRequestFactory` (HTTP) или `LocalAuthRequestFactoryClient` (офлайн).
2. Если Steam инициализирован и GUID не передан аргументом → `IValidatePlayerRequestSteamClient`,
   иначе → `IValidatePlayerRequestClient` (publicId/токен из `argv[1]`/`argv[2]`).
3. Успех → `SetAccountDetails` → `SettingUpAccountUtilityAndLoadData`:
   - `OnTemporaryLocalFilesTested`: при отсутствии `user_<id>/` или `user_<id>.db` вызывается
     `ITemporaryMigrationRequest` (онлайн → `auth/temporarygetuserid/`, офлайн →
     `OFflineTemporaryMigrationRequest`);
   - пути SQLite: `user_<id>.db` и `OffLineDB_<id>.db`;
   - `SetupModsTask`: список модов из `Mods\`.
4. Неудача: фатальная ошибка `strErrorOfflineUserVerificationFailed` или
   `strErrorUserVerificationFailed` → выход (✅ воспроизведено запуском).

### 2.2 Создание и выбор мира ✅
`FrontEnd.HostGame\HostGameGuiEngine`:
- **Офлайн-одиночка** (`GameHostType.OfflineSinglePlayer`): `CreateLocalOfflineGame()`
  возвращает фиктивный `CreateGameResponse{GameId = 1, GameGuid = ""}` без сети. Мир один на publicId.
  Кнопка «корзина» удаляет офлайн-данные (`DeleteSinglePlayerGameOfflineDataRequest…`).
- **Онлайн-хостинг** (`SinglePlayer`/`Multiplayer`): `client/create` → GameId + GameGuid.
- Мир записывается в `user_<id>.db` → `LocalGames`.

### 2.3 Вход в игру ✅
`FrontEnd.EnterGameSequence\EnterGameSequenceEngine`:

| Шаг | Офлайн-одиночка (`JoinOfflineSinglePlayerGame`) | Онлайн-хостинг (`JoinLocalHostedOnlineGame`) | Чужой сервер (`JoinRemoteGame`) |
|---|---|---|---|
| 1 | сохранить настройки игры в `user_<id>.db` | то же | ввод пароля при необходимости |
| 2 | `GameServerSettings.json` (MaxPlayers = 2, GameId = 1) | `GameServerSettings.json` (MaxPlayers = 40 или 2) | — |
| 3 | `SinglePlayerSetupUtility`: 17 × `CREATE TABLE IF NOT EXISTS` в `OffLineDB_<id>.db` | — | — |
| 4 | `StartServer(offline: true)` | `StartServer(offline: false)` | — |
| 5 | комната = `"SinglePlayer"`, `offline = true` (в `MockLobbyCache`) | `client/enterlocalgame` (повтор каждые 5 с) → RoomName | `client/entergame` → RoomName, Region; проверка EAC (`strEacNotActve`) |
| 6 | `GetLastCraftedItemVersion`, `GetMaxCraftedItemVersion` (user DB) | то же | то же |
| 7 | ore seed из SQLite (`OfflineLoadTerrainOreSeedClientRequest`) | `inventoryclient/getterrainoreseed` | то же |
| 8 | загрузка сцены `MainLevel` | то же | то же |

### 2.4 Запуск сервера ✅
`FrontEnd\StartGameServerCommand`: `CardlifeGameServer.exe -batchmode -nographics [-offline] -logFile serverOutputLog`,
рабочая папка — корень игры, приоритет AboveNormal. Процесс добавляется в Job Object
(`GameServerJob.AddProcess`) и умирает вместе с клиентом. Стадии пишутся в
`%persistentDataPath%\ServerStatus.txt`.

`MainGameServer`:
- `_offlineMode = AccountUtility.IsOffLineModeEnabled()`.
- Настройки: `GetGameServerSettingsRequestLocal` читает `CardlifeGameServer_Data\GameServerSettings.json`,
  если он есть, иначе `%persistentDataPath%\GameServerSettings.json`.
- **Офлайн** (`SetupContainerOffline`): UNet-слушатель, `OfflineServerLobbyRequestFactory`, publicId из
  файла `data`, SQLite `OffLineDB_<id>.db`, `LocalSinglePlayerServerSavingRequestFactory`.
- **Онлайн** (`SetupContainer` + `MultiplayerServer\NetworkConnection`):
  `gameserver/generateId` → имя комнаты → PUN `ConnectUsingSettings("v1.0")`, сервер входит в комнату
  Photon как игрок (maxPlayers + 1) → `gameserver/resume` (регистрация в лобби: GameId, GameGuid,
  версия, моды, PvP, EAC, регион) → дальше `gameserver/gameserverupdate` и `gameserver/setplayers`.
  При любой ошибке лобби вызывается `QuitApplicationCommand`.
- `-INFINITESERVER`: распад построек и сброс правок ландшафта (официальные серверы).

### 2.5 Клиент: MainLevel ✅
`GameFramework\MainLevel`:
- `_offlineSinglePlayer = dependency.offline` (из `MockLobbyCache`).
- `SetupRequestFactories`: офлайн — `LocalSinglePlayerClientSavingRequestFactory(OffLineDB)`,
  онлайн — `ClientSavingRequestFactory` (`inventoryclient/*`).
- `SetupConnectionPun`: офлайн — `ClientConnectionUNet` + префаб `PC_offline`, онлайн — `ClientConnectionPun`.
- Офлайн добавляет `ReportOfflineCCUEngine` (`gameserver/offlineccu` раз в 60 с, ошибка не мешает),
  **не** добавляет `ChatAutoConnect` (Photon Chat).
- `ConsoleInterface` (`DevTools\`) добавляется, только если у пользователя флаг `UserFlags.Dev`.

---

## 3. Авторизация

### 3.1 Онлайн (Steam) ✅
1. Клиент: `SteamUser.GetAuthSessionTicket` → hex-строка → `POST auth/steamauthenticate`
   `{SteamTicket, Demo}`.
2. Ответ 200 `AuthenticateResponse {PublicId, EmailAddress, DisplayName, Purchases[], Flags[], Confirmed, Token, SteamId, ID}`
   → `VerificationAnswer` (publicId, token, displayName, purchases, userFlags) **и запись файла `data`**.
   Ответ 202: новый Steam-пользователь, тело = токен → экран ника →
   `auth/steamchoosedisplayname {DisplayName, User}`. 205 = техобслуживание.
3. Флаги приходят строками и разбираются `Enum.Parse(UserFlags)`, покупки — числами 1/2/3 →
   `Purchases` (`ValidatePlayerUtilities`).
4. Без Steam: `auth/token/ {PublicID, Token}` → тот же `AuthenticateResponse`.

### 3.2 Проверка на игровом сервере ✅
`User.Server\UserVerificationServer`: клиент шлёт сетевое сообщение `UserVerificationRequest`
(`SerializedUserInfo`: publicId, securityToken, modInfo, gameDataHash). Сервер:
1. сверяет список модов (`ModsUtility.VerifyInstalledContainsRemote`), иначе `ModVerificationFail`;
2. сверяет MD5 папки GameData (`HashcodeUtility.CalculateHashcodeForFolder`: отсортированные `*json`,
   относительные пути + содержимое), иначе `GameDataVerificationFail`;
3. `IValidatePlayerRequestServer`: онлайн → `auth/token/ {PublicId, Token, senderPlayerId}`, офлайн →
   `OfflineValidatePlayerRequestServer` (**берёт личность из своего файла `data`, присланный publicId
   игнорирует**);
4. проверяет двойной вход (`DoubleLoggedIn(publicId)`);
5. онлайн и не Dev → дополнительно EAC (`EACValidateNode`), офлайн или Dev → сразу успех;
6. создаёт сущность игрока и шлёт `UserVerificationSuccess {displayName, userFlags, purchases}`.

### 3.3 Офлайн ✅
- Источник личности — `%persistentDataPath%\data` (`OfflineSinglePlayer\OfflineDataStore`).
  Читают: `OfflineValidatePlayerRequest` и `OfflineValidatePlayerRequestSteamClient` (клиент),
  `OfflineValidatePlayerRequestServer` (сервер). Сервер ещё и берёт publicId для имени БД (`SetupContainerOffline`).
- Формат: `Base64( salt[32] ‖ iv[32] ‖ Rijndael-CBC-PKCS7(BlockSize = 256, Key = PBKDF2-HMACSHA1(passphrase, salt, 1000, 32 байта)) )`,
  passphrase = `SystemInfo.deviceUniqueIdentifier`, открытый текст =
  `JsonUtility.ToJson(OfflineData{ string lastLoggedPublicIdKey; string lastLoggedDisplayName; UserFlags lastLoggedUserFlags; Purchases lastLoggedPurchases; bool demo })`
  (enum сериализуются числом).
- Нет подписи, срока действия и сверки с сервером. Условие успеха — `lastLoggedPublicIdKey != null`
  (дальше `new Guid(...)`, то есть строка должна быть валидным GUID).
- Значения: `UserFlags {None = 0, Dev = 1, GiveInv = 2, NoDrop = 4, DelStruct = 8, BucketA = 16, BucketB = 32, userlogged = 64}`,
  `Purchases {none = 0, fdr = 1, game = 2, vgd = 3}`. Покупки `fdr`/`vgd` открывают рецепты с тегами
  `RecipeTag.fdr/vgd` (`Game.Crafting\CraftingUtility`), флаг `Dev` — dev-рецепты, режим бога
  (`GodModeServerEngine`), выдачу инвентаря (`GiveInvEngine`) и консоль.

**Вывод для этапа 2:** достаточно один раз создать корректный файл `data`. Самый надёжный
способ — из BepInEx-плагина внутри процесса игры вызвать штатные `OfflineDataStore.Set*()` + `Save()`:
используются тот же `RijndaelManaged` из Mono и тот же deviceUniqueIdentifier, свой криптокод не нужен.
Альтернатива — Harmony-патч трёх `Offline*ValidatePlayer*.Execute`.

---

## 4. Сеть клиент ↔ сервер

### 4.1 Уровни ✅
| Уровень | Классы | Содержимое |
|---|---|---|
| Игровые сообщения | `GameNetworkLayer.*` (`NetMessageServerSender/Listener`, `NetMessageClientSender/Listener`) | `NetworkDispatcherCode` (enum short, 218 кодов: ландшафт, хранилища, крафт, бой, ИИ, квесты, верификация…) + структура `ISerializedNetData` с собственными `Serialize()/Deserialize()` в byte[] |
| Обёртка | `GameNetworkLayer.Shared\DispatchObjectSerializer` | `object[]{ (short)code, LZ4(bytes) }`, предупреждение при сжатом размере > 100 000 байт |
| Транспортное событие | `NetworkEventCode` (byte): DispatchOnSetClientToServer = 0, DispatchOnSetServerToClient = 1, DispatchOnChange* = 2/3, NumberOfModifiedCellsToBuild = 4, NetworkMessage = 5 | |
| Транспорт онлайн | `NetworkImplementation.Plugins.Pun.*` | `PhotonNetwork.RaiseEvent` в комнате Photon Cloud; сервер — участник комнаты; аватары — `PhotonNetwork.Instantiate("PC")` |
| Транспорт офлайн | `Multiplayer.NetworkImplementation\*UNet` | UNet LLAPI/HLAPI, порт **5055**, каналы ReliableFragmented + UnreliableFragmented, сообщение `msgType = 1000` (`NetworkMessageUNet {PackedUInt32 eventCode; BytesAndSize content}`), content = **BinaryFormatter**(object[]); аватар — префаб `PC_offline` через `NetworkServer.AddPlayerForConnection` |

### 4.2 Роль Photon ✅
- **PUN** — единственный транспорт онлайн-игры, включая игру на своём хосте («онлайн-хостинг»).
  Без Photon Cloud с AppID Freejam онлайн-ветка не работает при любом эмуляторе HTTP.
  ❓ Активен ли ещё AppID Freejam в Photon Cloud: неизвестно, проверять не планирую (это чужой аккаунт).
- **Photon Chat** — только онлайн (`ChatAutoConnect`, custom auth publicid + token).
- **Photon Voice** — AppID есть в `CardLifePhotonSettings`. ❓ Условия подключения не изучены
  (в офлайне ошибок не ожидаю: Chat отключён по тому же признаку; проверить на этапе 2).
- `ServerConfig.json: PhotonUrl` не используется.

### 4.3 Ограничения офлайн-транспорта (важно для LAN) ✅
1. `ClientConnectionUNet.Connect` всегда подключается к `"localhost", 5055`.
2. `ServerConnectionUNet.StartServer`: `HostTopology(config, maxDefaultConnections: 1)`, то есть одно подключение.
3. `NetworkServerEventListenerUNet.OnMessageReceived` вызывает обработчики с `playerId = 0` для любого отправителя.
4. `NetworkEventDispatcherServerUNet.SendMessage` игнорирует `targetIds` и шлёт только игроку 0.
5. `PlayerConnectedCallbackUNet` хранит одно соединение `_netMessageConn` (спавн аватара).
6. `OfflineValidatePlayerRequestServer` выдаёт всем одну личность из файла `data` → второй игрок
   получит тот же publicId и отказ `DoubleLoggedIn`.

Вывод: офлайн-путь по своему устройству однопользовательский. Для LAN-коопа нужен патч этих
шести мест: адрес хоста, N подключений, карта connectionId ↔ playerId, адресная рассылка,
спавн по соединению, проверка по присланному publicId. Абстракции (`INetworkEventDispatcherServer`
с `targetIds`, `IPlayerIdMap`) уже есть: PUN-реализация их использует. Поэтому патч ограничен
транспортным слоем, игровая логика не трогается. ❓ Остаётся риск: репликация аватаров
`PC_offline` через UNet HLAPI для нескольких клиентов (NetworkIdentity/NetworkTransform на префабе) не проверена.

---

## 5. Сохранения: live-save vs локально ✅

| Данные | Онлайн-игра | Офлайн-одиночка |
|---|---|---|
| Мир: постройки, ландшафт, флора, сундуки, зоны владения, время, ID, ore seed | Inventory API `inventory/*` (live-save) | `OffLineDB_<id>.db` |
| Игрок: инвентарь, квесты, прочность, чары, точки спавна, карта и туман войны, версии предметов | Inventory API | `OffLineDB_<id>.db` |
| Подгрузка ландшафта и построек клиентом | `inventoryclient/*` (бинарный ответ GhostSharp) | SQLite напрямую (`Offline*InCellRequest`) |
| Список миров, последняя игра, версии скрафченного, «персонаж создан» | `user_<id>.db` | `user_<id>.db` |
| Учётная запись, покупки, флаги | Auth API | файл `data` |
| Кэш сервера | `server_clinventory_dev.db` | — |

Онлайн-фабрика сервера `ServerSavingRequestFactory` содержит 56 операций: `inventory/*` плюс
`auth/getaccountid` и `auth/getownerdisplaynames`. Офлайн-фабрика `LocalSinglePlayerServerSavingRequestFactory`
реализует **54 из них**: нет только `UpdateUserFeedback` и `RemoveUserFeedback`
(оценки «creator feedback»). `inventoryclient/*` закрывает клиентская офлайн-фабрика
(`LocalSinglePlayerClientSavingRequestFactory` + `OfflineLoadTerrainOreSeedClientRequest`).
То есть офлайн-код SQLite — готовая спецификация семантики Inventory API.

Схема таблиц, кодировка BLOB и способ бэкапа — в [SAVE_FORMAT.md](SAVE_FORMAT.md).

---

## 6. Зависимости от Steamworks ✅
Используются только `SteamAPI.Init`, `SteamUser.GetAuthSessionTicket`, `SteamUser.BLoggedOn`,
`SteamApps.BIsSubscribedApp(920690)` (демо или нет). `RestartAppIfNecessary(AppId_t.Invalid)` ничего не делает.
Без Steam игра идёт веткой «mail/pass». В офлайне Steam не обязателен: признак демо берётся из файла `data`.
❓ Запуск с `-offline` без Steam проверю на этапе 2.

## 7. EAC ✅
- Клиент: `EAC\EACClientEngine` инициализирует `Runtime`, только если `Runtime.IsActive()`
  (процесс запущен через `launcher.exe`). Иначе сообщения EAC не отправляются.
- Сервер: `EAC\EACServerEngine` включается только аргументом `-EAC`. Клиент сам сервер с ним не запускает.
- Проверка в `UserVerificationServer` пропускается при офлайне или флаге Dev.
- Вывод: EAC не мешает ни офлайну, ни LAN без EAC. Отключать патчем не требуется, достаточно не
  использовать `launcher.exe` и `-EAC`.

## 8. Svelto.ECS ✅ (обзор)
- Версия: старая Svelto.ECS с `EnginesRoot`, `IEntityFactory`, `ExclusiveGroup`, и много
  «Deprecated/Obsolete»-API (`DEPRECATED_GROUP`, `ObsoleteSequencer`, `DeprecatedObserver`,
  `MultiEntityViewsEngine`). Задачи и корутины — Svelto.Tasks (`.Run()`, `TaskRunner`).
- Корни: `MainFrontEnd` (38 `AddEngine`), `MainLevel` (359), `MainGameServer` (134). Всего около 507
  классов `*Engine` и 171 дескриптор сущностей.
- Сервисный слой — `Svelto.ServiceLayer`: интерфейс запроса (`IServiceRequest<TDep>`,
  `IAnswerOnComplete<T>`), фабрика с `AddRelation<IInterface, Impl>()`. **Подмена реализации =
  другая фабрика.** Именно так устроены онлайн и офлайн, и это главная точка для патчей.
- Ключевые группы (`ExclusiveGroup`): ИИ-сервер (`ServerAIExclusiveGroups`: Pooled, Spawning, Idle,
  Patrol, Chase, MeleeAttack, Despawned, Killed…), игроки (`PlayerExclusiveGroups.playersGroup`),
  зоны владения, прочность, квесты, точки интереса, ресурсы в мире.
- Крупные подсистемы (по числу файлов): `Game.*` (≈2800), `Requests.*` (≈490), `GameServer.*` (≈330),
  `FrontEnd.*`, `voxelfarm` (обёртка нативного `voxelfarm.dll`, ландшафт), `TerrainBuilding`,
  `InterestManagement` (рассылка по дальности), `Modding`, `DevTools` (консоль, GiveInv, тестовые сцены).
- Детальная карта engines по подсистемам понадобится на этапе 4 (реимплементация), сейчас не составлялась.

---

## 9. Выводы для этапа 2

1. **Эмулятор HTTP-сервисов для одиночной игры не нужен:** офлайн-ветка не делает
   блокирующих HTTP-запросов (только `offlineccu`, его можно заглушить).
2. **Главное препятствие — файл `data`**, и снимается оно плагином.
3. Онлайн-ветке (хостинг и «Мультиплеер») кроме HTTP-эмулятора нужен Photon-сервер.
   Это стороннее ПО (Photon Server SDK, проприетарная лицензия) либо реимплементация протокола Photon.
   Дорого и рискованно.
4. **LAN-кооп дешевле сделать патчем офлайн-транспорта UNet** (§4.3), чем поднимать онлайн-ветку.
5. Найденные баги для плагина: локаль (`float.TryParse` при ru-RU), ❓ UPDATE построек в SQLite
   (SAVE_FORMAT.md), отправка телеметрии по FTP и в DeltaDNA, UDP-логи.
