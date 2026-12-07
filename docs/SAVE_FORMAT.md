# Формат сохранений CardLife

Источник: декомпилированный код (классы указаны у каждой таблицы). Схема ниже сгенерирована
скриптом `tools\Export-SqliteSchema.ps1` из констант в коде. На реальных файлах пока не
сверена: файлов сохранений на этой машине нет, сверку сделаем на этапе 2 после первого сохранения.

## Где лежат файлы

`%persistentDataPath%` = `%USERPROFILE%\AppData\LocalLow\CardLife\CardLife\`
(company и product из `app.info`; у клиента и сервера они одинаковые, поэтому папка общая).

| Файл | Кто пишет | Что внутри |
|---|---|---|
| `data` | клиент после онлайн-входа (`OfflineDataStore`) | Зашифрованный JSON последнего входа: publicId, displayName, флаги, покупки, demo. Привязан к машине (ключ — `SystemInfo.deviceUniqueIdentifier`) |
| `OffLineDB_<publicId>.db` | офлайн-сервер и офлайн-клиент | **Офлайн-мир**: таблицы «мировые» (ниже). Офлайн-мир один, `gameId = 1` (`HostGameGuiEngine.CreateLocalOfflineGame`) |
| `user_<publicId>.db` | клиент | Локальные настройки клиента: список локальных игр, последняя игра, версии скрафченных предметов, отметка «персонаж создан». Используется и онлайн, и офлайн |
| `server_clinventory_dev.db` | онлайн-сервер (`MainGameServer.SetupContainer`) | Кэш онлайн-сервера (❓ какие таблицы, основное хранилище онлайн-сервера — Inventory API) |
| `GameServerSettings.json` | клиент перед запуском сервера (`CopySettingsToLocalServerRequest`) | Настройки сервера (`GameServerSettings`): MaxPlayers, GameId, GameGuid, WorldName, GameHostType, PvP, PhotonRegionOverride, ServerPassword, AdminPassword. Если есть `CardlifeGameServer_Data\GameServerSettings.json`, сервер берёт его (`GetGameServerSettingsRequestLocal`) |
| `ServerStatus.txt` | клиент и сервер (`ServerStatusUtility`) | Стадия запуска сервера (enum `Utilities.ServerStatus`) |
| `user_<id>/` (папка) | ❓ | Проверяется в `MainFrontEnd.OnTemporaryLocalFilesTested`; при отсутствии онлайн-клиент шлёт `auth/temporarygetuserid/` (миграция старых сохранений) |
| `Cardlife_Data\savedata.bytes` | клиент (`SaveCardygonRequest`) | Рисунки «Cardygon» (контуры, нарисованные в крафте) |
| `Mods\…` | пользователь | JSON-моды, выбор модов на игру хранится через `SaveActiveModsPerGameRequest` (❓ где именно) |

## Кодировка данных

- Числа и строки пишутся SQL-литералами, собранными через `string.Format`/интерполяцию
  (не параметризованно). Миграций схемы нет, только `CREATE TABLE IF NOT EXISTS` и
  `AddColoumnIfDontExist` для `LastPlayedGame.modsInfo`.
- `terrain.binaryData`: BLOB, LZ4-сжатые данные ячейки вокселей (`OfflineSaveTerrainRequest`,
  LZ4Sharp), `size` = длина сжатых данных.
- `buildings.outlineData`: **Base64-строка** от LZ4-сжатых `positionAndOutlineData`
  (`OfflineSaveStructuresRequest` / `OfflineLoadStructuresRequest`).
- `itemVersions.outlineData`: BLOB (❓ сжатие проверить).
- Сохранение = UPDATE, а если затронуто 0 строк — INSERT (`SQLiteAsync.ExecuteSaveQueryInternal`).
  Каждая операция открывает новое соединение.

### ❓ Возможный баг: обновление существующей постройки офлайн
`OfflineSaveStructuresRequest`: UPDATE использует параметр `@data`, но вызывается
`ExecuteSaveQuery(update, insert)` **без** списка параметров. SQLite подставит NULL, а колонка
`outlineData` объявлена `NOT NULL`, поэтому UPDATE существующей строки должен падать с ошибкой
ограничения. INSERT (первое сохранение) пишет Base64 и работает.
Проверка на этапе 2: поставить постройку, изменить её (повернуть или перекрасить, если
это вызывает повторное сохранение), перезапустить и сравнить; смотреть лог на
`constraint failed`.

## Бэкап

Все файлы лежат в `%USERPROFILE%\AppData\LocalLow\CardLife\CardLife`. Копировать при **закрытой**
игре (и закрытом CardlifeGameServer.exe — он держит OffLineDB открытой):
`OffLineDB_<publicId>.db` (мир, инвентари, квесты, точки спавна), `user_<publicId>.db` (список
игр, последняя игра), `data` (офлайн-учётная запись).

Перенос на другой ПК: файл `data` там не расшифруется (другой deviceUniqueIdentifier). Плагин
пересоздаёт его сам: в `BepInEx\config\cardlife.revival.cfg` задать `[Offline] PlayerId = <publicId>`
(GUID из имени файла `OffLineDB_<publicId>.db`) и скопировать обе базы.

LAN: мир, инвентари и квесты гостей хранятся в OffLineDB **хоста** (строки по `PublicID` гостя).
Гость у себя хранит только пустую `OffLineDB_lan_<host>.db`, бэкапить её не нужно.
Автоматические снимки (плагин, `[Saves]`): `%LocalLow%\CardLife\CardLife\Backups\OffLineDB_<id>\`
`<yyyyMMdd-HHmmss>-<start|auto|exit|manual>.db` и `.data` рядом. Снимок делается при запуске сервера
(до загрузки мира), каждые `BackupIntervalMinutes` минут, при выходе сервера и по F9 у хоста; хранятся
`BackupKeep` последних. Восстановление: закрыть игру, скопировать нужный `.db` поверх
`OffLineDB_<id>.db` (а `.data` — поверх `data`, если менялась учётная запись).

## Схема таблиц

Таблицы `buildings` … `usersWorldMaps` создаются в `OffLineDB_<id>.db`
(`SinglePlayerSetupUtility` при каждом входе в офлайн-игру). Таблицы
`GamesWithCreatedCharacter`, `LastCraftedItemVersion`, `LastPlayedGame`, `LocalGames`,
`MaxCraftedItemVersion` создаются в `user_<id>.db` (запросы `GameSettings.Client\*`), и в
списке ниже они повторяются (Get и Set). Для `LastPlayedGame` генератор неверно разобрал
последнюю колонку: на деле это `modsInfo text`.

Константы `playerSpawnPoints` (`Requests.Utils.SpawnPoints\SpawnPointDBUtils`) и
`storageChestsTable` (`Requests.Utils.StorageChests\StorageChestDBUtils`) — ❓ похоже, это
старые имена: офлайн-код создаёт `spawnpoints` и `storagechests`.

### buildings

Источник: `Requests.LocalSinglePlayer\CreateSinglePlayerBuildingsTableRequest.cs`

```sql
CREATE TABLE IF NOT EXISTS buildings (
  structureId unsigned INT(11) NOT NULL,
  gameId BIGINT(20) NOT NULL,
  cellId unsigned zerofill BIGINT(20) NOT NULL,
  itemHashId VARCHAR(32) NOT NULL DEFAULT '-1',
  resourcesUsedHashId VARCHAR(255) NULL DEFAULT NULL,
  placedByPublicID VARCHAR(64) NOT NULL,
  outlineData TEXT NOT NULL,
  outlineDataSize INT(11) NOT NULL,
  exclusionZoneId unsigned INT(11) NULL DEFAULT NULL,
  PRIMARY KEY(structureId, gameId)
);
CREATE INDEX IF NOT EXISTS `GameId` ON buildings (`gameId`);
CREATE INDEX IF NOT EXISTS `CellId` ON buildings (`cellId`, `gameId`);
```

### durability

Источник: `Requests.LocalSinglePlayer\CreateSinglePlayerDurabilityTableRequest.cs`

```sql
CREATE TABLE IF NOT EXISTS durability (
  itemId INT(11) NOT NULL,
  gameId INT(11) NOT NULL,
  durability  unsigned zerofill FLOAT NULL DEFAULT NULL,
  PRIMARY KEY (itemId, gameId)
);
```

### enchantments

Источник: `Requests.LocalSinglePlayer\CreateSinglePlayerEnchantmentsTableRequest.cs`

```sql
CREATE TABLE IF NOT EXISTS enchantments (
  gameId INT(11) NOT NULL,
  itemId INT(11) NOT NULL,
  stat0 TINYTEXT NULL,
  stat1 TINYTEXT NULL,
  stat2 TINYTEXT NULL,
  magicEssenceCount INT(11) NULL DEFAULT NULL,
  masterwork BIT(1) NULL DEFAULT NULL,
  PRIMARY KEY (gameId, itemId)
);
```

### exclusionzones

Источник: `Requests.LocalSinglePlayer\CreateSinglePlayerExclusionZonesTableRequest.cs`

```sql
CREATE TABLE IF NOT EXISTS exclusionzones (
  exclusionZoneId unsigned INT(11) NOT NULL,
  gameId BIGINT(20) NOT NULL,
  primaryOwnerPublicID VARCHAR(64) NOT NULL,
  coOwnersPublicID TEXT NOT NULL,
  landlordsPublicID VARCHAR(64) NOT NULL,
  residentsPublicID VARCHAR(64) NOT NULL,
  PRIMARY KEY (exclusionZoneId, gameId)
);
```

### gametime

Источник: `Requests.LocalSinglePlayer\CreateSinglePlayerGameTimeTableRequest.cs`

```sql
CREATE TABLE IF NOT EXISTS gametime (
  gameId BIGINT(20) NOT NULL,
  gameTime DOUBLE NOT NULL,
  PRIMARY KEY (gameId)
);
```

### globaldata

Источник: `Requests.LocalSinglePlayer\CreateSinglePlayerGlobalDataTableRequest.cs`

```sql
CREATE TABLE IF NOT EXISTS globaldata (
  inventoryCountKey VARCHAR(64) NOT NULL,
  inventoryCountValue INT(11) NOT NULL,
  gameId BIGINT(20) NOT NULL,
  PRIMARY KEY (inventoryCountKey, gameId)
);
```

### inventory

Источник: `Requests.LocalSinglePlayer\CreateSinglePlayerInventoryTableRequest.cs`

```sql
CREATE TABLE IF NOT EXISTS inventory (
  PublicID VARCHAR(64) NOT NULL,
  itemHashId VARCHAR(32) NOT NULL DEFAULT '-1',
  itemCount INT(11) NOT NULL,
  uniqueId INT(11) NOT NULL DEFAULT '-1',
  gameId BIGINT(20) NOT NULL,
  resourcesUsedHashId VARCHAR(255) NULL DEFAULT NULL,
  slotIndex INT(11) NOT NULL DEFAULT '-1',
  versionId unsigned INT(11) NULL DEFAULT NULL,
  PRIMARY KEY (PublicID, itemHashId, gameId, uniqueId)
);
```

### itemVersions

Источник: `Requests.LocalSinglePlayer\CreateSinglePlayerItemVersionsTableRequest.cs`

```sql
CREATE TABLE IF NOT EXISTS itemVersions (
  versionId\tINTEGER PRIMARY KEY  AUTOINCREMENT,
  name VARCHAR(128) NULL DEFAULT NULL,
  revisionNumber unsigned INT(10) NOT NULL,
  outlineData BLOB NOT NULL,
  outlineDataSize INT(11) NOT NULL
);
```

### modifiedflora

Источник: `Requests.LocalSinglePlayer\CreateSinglePlayerModifiedFloraTableRequest.cs`

```sql
CREATE TABLE IF NOT EXISTS modifiedflora (
  gameId BIGINT(20) NOT NULL,
  worldCellIdX INT(11) NOT NULL,
  worldCellIdY INT(11) NOT NULL,
  worldCellIdZ INT(11) NOT NULL,
  idInCell INT(11) NOT NULL,
  xPos FLOAT NOT NULL,
  yPos FLOAT NOT NULL,
  zPos FLOAT NOT NULL,
  PRIMARY KEY (idInCell, worldCellIdX, worldCellIdY, gameId, worldCellIdZ)
);
```

### questconditions

Источник: `Requests.LocalSinglePlayer\CreateSinglePlayerQuestConditionsTableRequest.cs`

```sql
CREATE TABLE IF NOT EXISTS questconditions (
  PublicID VARCHAR(64) NOT NULL,
  gameId BIGINT(20) NOT NULL,
  conditionHashId VARCHAR(32) NOT NULL,
  progressCount unsigned INT(10) NOT NULL,
  PRIMARY KEY (PublicID, gameId, conditionHashId)
);
```

### quests

Источник: `Requests.LocalSinglePlayer\CreateSinglePlayerQuestsTableRequest.cs`

```sql
CREATE TABLE IF NOT EXISTS quests (
  PublicID VARCHAR(64) NOT NULL,
  gameId BIGINT(20) NOT NULL,
  questHashId VARCHAR(32) NOT NULL,
  isCompleted BIT(1) NOT NULL,
  rewardStructureId INT(11) NOT NULL,
  isRewardAvailable BIT(1) NOT NULL,
  isTracked BIT(1) NOT NULL,
  PRIMARY KEY (PublicID, gameId, questHashId)
);
```

### spawnpoints

Источник: `Requests.LocalSinglePlayer\CreateSinglePlayerSpawnPointsTableRequest.cs`

```sql
CREATE TABLE IF NOT EXISTS spawnpoints (
  gameId BIGINT(20) NOT NULL,
  uniqueId INT(11) NOT NULL,
  PublicID VARCHAR(64) NOT NULL,
  x FLOAT NOT NULL,
  y FLOAT NOT NULL,
  z FLOAT NOT NULL,
  selected BIT(1) NOT NULL,
  PRIMARY KEY (gameId, uniqueId, PublicID)
);
```

### storagechests

Источник: `Requests.LocalSinglePlayer\CreateSinglePlayerStorageChestsTableRequest.cs`

```sql
CREATE TABLE IF NOT EXISTS storagechests (
  storageId INT(11) NOT NULL,
  resourceId INT(11) NOT NULL,
  itemHashId VARCHAR(32) NOT NULL,
  amount INT(11) NOT NULL,
  resourcesUsedHashId VARCHAR(255) NULL DEFAULT NULL,
  gameId BIGINT(20) NOT NULL,
  slotIndex INT(10) NOT NULL DEFAULT '-1',
  versionId unsigned INT(11) NULL DEFAULT NULL,
  PRIMARY KEY (resourceId, gameId)
);
```

### terrainoreseed

Источник: `Requests.LocalSinglePlayer\CreateSinglePlayerTerrainOreSeedTableRequest.cs`

```sql
CREATE TABLE IF NOT EXISTS terrainoreseed (
  gameId BIGINT(20) NOT NULL,
  oreSeed INT(10) NOT NULL,
  PRIMARY KEY (gameId)
);
```

### terrain

Источник: `Requests.LocalSinglePlayer\CreateSinglePlayerTerrainTableRequest.cs`

```sql
CREATE TABLE IF NOT EXISTS terrain (
  cellId BIGINT(20) NOT NULL,
  binaryData MEDIUMBLOB NOT NULL,
  size INT(10) NOT NULL,
  gameId BIGINT(20) NOT NULL,
  posX INT(11) NULL DEFAULT '0',
  posY INT(11) NULL DEFAULT '0',
  posZ INT(11) NULL DEFAULT '0',
  version unsigned INT(10) NOT NULL DEFAULT '0',
  modifications unsigned SMALLINT(5) NOT NULL DEFAULT '0',
  PRIMARY KEY (cellId, gameId)
);
CREATE INDEX IF NOT EXISTS `PosIndex` ON terrain (`gameId`, `posX`, `posY`, `posZ`);
CREATE INDEX IF NOT EXISTS `PosAndModificationIndex` ON terrain (`modifications`, `gameId`, `posX`, `posY`, `posZ`);
CREATE INDEX IF NOT EXISTS `PosIndex2` ON terrain (`gameId`);
```

### userlogin

Источник: `Requests.LocalSinglePlayer\CreateSinglePlayerUserLoginTableRequest.cs`

```sql
CREATE TABLE IF NOT EXISTS userlogin (
  gameId BIGINT(20) NOT NULL,
  publicId VARCHAR(64) NOT NULL,
  loginTime DOUBLE NOT NULL,
  PRIMARY KEY (gameId, publicId)
);
```

### usersWorldMaps

Источник: `Requests.LocalSinglePlayer\CreateSinglePlayerUserWorldMapsTableRequest.cs`

```sql
CREATE TABLE IF NOT EXISTS usersWorldMaps (
  gameId BIGINT(20) NULL DEFAULT NULL,
  PublicID VARCHAR(64) NOT NULL,
  bitField BLOB NULL,
  pinPoints VARCHAR(300) NULL DEFAULT NULL
);
```

### GamesWithCreatedCharacter

Источник: `GameSettings.Client\GetIfCharacterCreatedRequest.cs`

```sql
CREATE TABLE IF NOT EXISTS GamesWithCreatedCharacter (
  gameId bigint(20)
);
```

### LastCraftedItemVersion

Источник: `GameSettings.Client\GetLastCraftedItemVersionRequest.cs`

```sql
CREATE TABLE IF NOT EXISTS LastCraftedItemVersion (
  gameId bigint(20),
  item varchar(255),
  version integer,
  versionString varchar(255),
  uniqueId unsigned big integer,
  resourcesUsed varchar(255),
  versionId unsigned integer
);
```

### LastPlayedGame

Источник: `GameSettings.Client\GetLastPlayedGameRequest.cs`

```sql
CREATE TABLE IF NOT EXISTS LastPlayedGame (
  gameId bigint(20),
  gameGuid varchar(36),
  worldname varchar(255),
  gameHostType integer,
  isMine bit,
  hasPassword bit,
  modsInfo,
   ,
  text
);
```

### LocalGames

Источник: `GameSettings.Client\GetLocalGamesRequest.cs`

```sql
CREATE TABLE IF NOT EXISTS LocalGames (
  gameHostType int NOT NULL,
  gameId bigint(20),
  gameGuid varchar(36),
  serverPassword varchar(255),
  adminPassword varchar(255),
  worldname varchar(255)
);
```

### MaxCraftedItemVersion

Источник: `GameSettings.Client\GetMaxCraftedItemVersionRequest.cs`

```sql
CREATE TABLE IF NOT EXISTS MaxCraftedItemVersion (
  item varchar(255),
  name varchar(128) default '',
  version integer
);
```

### GamesWithCreatedCharacter

Источник: `GameSettings.Client\SetCharacterCreatedRequest.cs`

```sql
CREATE TABLE IF NOT EXISTS GamesWithCreatedCharacter (
  gameId bigint(20)
);
```

### LastCraftedItemVersion

Источник: `GameSettings.Client\SetLastCraftedItemVersionRequest.cs`

```sql
CREATE TABLE IF NOT EXISTS LastCraftedItemVersion (
  gameId bigint(20),
  item varchar(255),
  version integer,
  uniqueId unsigned big integer,
  resourcesUsed varchar(255),
  versionString varchar(255),
  versionId unsigned integer
);
```

### LastPlayedGame

Источник: `GameSettings.Client\SetLastPlayedGameRequest.cs`

```sql
CREATE TABLE IF NOT EXISTS LastPlayedGame (
  gameId bigint(20),
  gameGuid varchar(36),
  worldname varchar(255),
  gameHostType integer,
  isMine bit,
  hasPassword bit,
  modsInfo,
   ,
  text
);
```

### MaxCraftedItemVersion

Источник: `GameSettings.Client\SetMaxCraftedItemVerisonRequest.cs`

```sql
CREATE TABLE IF NOT EXISTS MaxCraftedItemVersion (
  item varchar(255),
  version integer,
  name varchar(128) default ''
);
```
