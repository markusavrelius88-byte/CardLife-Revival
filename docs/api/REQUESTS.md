# Каталог HTTP-запросов CardLife (сгенерировано)

Источник: `decompiled\client\Assembly-CSharp`, скрипт `tools/Export-ApiCatalog.ps1`. Дата: 2026-12-07.

Общие правила (BaseWebRequest): URL = `<ServiceUrl из ServerConfig.json><Route>`; тело = `JsonUtility.ToJson(dependency)` (или строка `fakeBody`, если dependency = null); `Content-Type: application/json`; до 3 попыток; 200 → разбор ответа; 205 → режим техобслуживания; прочие коды → ошибка, если класс не переопределил `AreProcessExceptionValid`. Ответ разбирается `JsonUtility.FromJson<ResponseType>` (Handler = Json) или бинарным форматом GhostSharp (Handler = BinaryResponseHandler). Запросы без ResponseType ждут только код 200, тело ответа игнорируется.

| Сервис | Метод | Route | Класс | Тело | Ответ | Handler |
|---|---|---|---|---|---|---|
| Auth | POST | `auth/getaccountid` | AccountIdFromDisplayNameRequest | GetAccountIdFromDisplayNameDependency | GetAccountIdFromDisplayNameWebResponse | Json |
| Auth | POST | `auth/getownerdisplaynames` | OwnerDisplayNameRequest | GetOwnerDisplayNamesDependency | GetOwnerDisplayNamesDisplayNameWebResponse | Json |
| Auth | POST | `auth/steamauthenticate` | ValidatePlayerRequestSteamClient | SteamValidatePlayerDependency | AuthenticateResponse | Json |
| Auth | POST | `auth/steamchoosedisplayname` | SetDisplayNameForNewSteamUsersRequest | SteamChooseDisplayNameDependecy | AuthenticateResponse | Json |
| Auth | POST | `auth/temporarygetuserid/` | TemporaryMigrationRequest | TempGetUserIdDependency | TempGetUserIdResponse | Json |
| Auth | POST | `auth/token/` | ValidatePlayerRequestClient | ValidatePlayerDependency | AuthenticateResponse | Json |
| Auth | POST | `auth/token/` | ValidatePlayerRequestServer | IVerificationDependency | VerificationResponse | Json |
| Inventory | POST | `inventory/addexclusionzone` | AddExclusionZoneRequest | AddExclusionZoneDependency | — |  |
| Inventory | POST | `inventory/changestructureexclusionzone` | ChangeStructureExclusionZoneRequest | ChangeStructureExclusionZoneDependency | — |  |
| Inventory | POST | `inventory/changestructureowner` | ChangeStructureOwnerRequest | ChangeStructureOwnerDependency | OwnershipModifiedWebResponse | Json |
| Inventory | POST | `inventory/deletedurabilityitem` | DeleteDurabilityItemRequest | DurabilityItemDeleteRequestMessage | — |  |
| Inventory | POST | `inventory/deletegamedata` | DeleteGameDataRequest | DeleteGameDataDependency | — |  |
| Inventory | POST | `inventory/deleteinventoryobject` | DeleteInventoryRequest | DeleteInventoryDependency | — |  |
| Inventory | POST | `inventory/deleteitemfromstoragechest` | DeleteStorageChestItemRequest | StorageChestItemDeleteRequestMessage | — |  |
| Inventory | POST | `inventory/deletespawnpoint` | DeletePlayerSpawnPointRequest | DeletePlayerSpawnPointDependency | — |  |
| Inventory | POST | `inventory/getcreatorfeedback` | GetAllCreatorFeedbackRequest | GetCreatorFeedbackRequestDependency | GetCreatorFeedbackResponse | Json |
| Inventory | POST | `inventory/getexclusionzones` | LoadExclusionZonesRequest | LoadStructuresDependency | LoadExclusionZonesContainer | Json |
| Inventory | POST | `inventory/getinventory` | LoadInventoryRequest | LoadInventoryDependency | LoadInventoryWebResponse | Json |
| Inventory | POST | `inventory/getitemversion` | LoadVersionOutlineRequest | LoadItemVersionDependency | LoadItemVersionResponse | Json |
| Inventory | POST | `inventory/getitemversiondefinition` | LoadMultipleItemVersionDefinitionRequest | LoadMultipleItemVersionDependency | LoadMultipleVersionsWebResponse | Json |
| Inventory | POST | `inventory/getmodifiedflora` | LoadModifiedFloraRequest | LoadModifiedFloraDependency | LoadModifiedFloraWebResponse | Json |
| Inventory | POST | `inventory/getmultiplecreatorfeedback` | GetMultipleCreatorFeedbackRequest | GetMultipleFeedbackRequestDependency | GetMultipleCreatorFeedbackResponse | Json |
| Inventory | POST | `inventory/getspawnpoints` | LoadPlayerSpawnPointRequest | LoadPlayerSpawnPointDependency | PlayerSpawnPointTupleContainer | Json |
| Inventory | POST | `inventory/getstructures` | LoadStructuresRequest | LoadStructuresDependency | LoadStructuresContainer | BinaryResponseHandler |
| Inventory | POST | `inventory/getterraincells` | LoadTerrainRequest | LoadTerrainDependency | CellDataContainer | BinaryResponseHandler |
| Inventory | POST | `inventory/getterrainoreseed` | LoadTerrainOreSeedServerRequest | LoadTerrainDependency | OreSeedResponse | Json |
| Inventory | POST | `inventory/getuniqueids` | LoadUniqueIdsRequest | LoadUniqueIdsDependency | LoadUniqueIdsWebResponse | Json |
| Inventory | POST | `inventory/getuserslogintime` | LoadUsersLoginDateRequest | LoadUsersLoginTimeDependency | UsersLoginDataContainer | Json |
| Inventory | POST | `inventory/getuservote` | GetSingleCreatorFeedbackRequest | GetSingleCreatorFeedbackRequestDependency | GetSingleCreatorFeedbackResponse | Json |
| Inventory | POST | `inventory/loadDurability` | LoadDurabilityRequest | LoadDurabilityDependency | DurabilityDataContainer | Json |
| Inventory | POST | `inventory/loadenchantments` | LoadEnchantmentRequest | LoadEnchantmentDependency | EnchantmentDataContainer | Json |
| Inventory | POST | `inventory/loadPinPoints` | WorldMapPinPointLoadRequest | LoadPinPointsDependency | LoadPinPointAnswer | Json |
| Inventory | POST | `inventory/loadquestprogress` | LoadQuestProgressRequest | LoadQuestProgressDependency | ExistingQuestProgressDataContainer | Json |
| Inventory | POST | `inventory/loadservergametime` | LoadServerGameTimeRequest | LoadServerGameTimeDependency | LoadServerGameTimeResponse | Json |
| Inventory | POST | `inventory/loadstoragechest` | LoadStorageChestsRequest | StorageChestLoadRequestMessage | StorageChestLoadResponseMessage | Json |
| Inventory | POST | `inventory/removeallcreatorfeedback` | RemoveAllCreatorFeedbackRequest | RemoveAllCreatorFeedbackRequestDependency | — |  |
| Inventory | POST | `inventory/removeexclusionzone` | RemoveExclusionZoneRequest | RemoveExclusionZoneDependency | — |  |
| Inventory | POST | `inventory/removemodifiedflora` | RemoveModifiedFloraRequest | RemoveModifiedFloraDependency | — |  |
| Inventory | POST | `inventory/removestructure` | RemoveStructuresRequest | RemoveStructuresDependency | SaveStructuresResponse | Json |
| Inventory | POST | `inventory/removestructurelist` | RemoveStructureListRequest | RemoveStructureListDependency | RemoveStructureListResponse | Json |
| Inventory | POST | `inventory/removestructureowner` | RemoveStructureOwnerRequest | RemoveStructureOwnerDependency | OwnershipModifiedWebResponse | Json |
| Inventory | POST | `inventory/removeterraincells` | ResetTerrainCellsRequest | ResetTerrainCellsDependency | ResetTerrainResponse | Json |
| Inventory | POST | `inventory/removeuservote` | RemoveUserFeedbackRequest | RemoveUserVoteDependency | CreatorFeedbackChange | Json |
| Inventory | POST | `inventory/saveDurability` | SaveDurabilityRequest | SaveDurabilityDependency | — |  |
| Inventory | POST | `inventory/saveenchantment` | SaveEnchantmentRequest | SaveEnchantmentDependency | — |  |
| Inventory | POST | `inventory/saveinventory` | SaveInventoryRequest | SaveInventoryDependency | — |  |
| Inventory | POST | `inventory/saveiteminstoragechest` | SaveStorageChestItemRequest | StorageChestItemSaveRequestMessage | — |  |
| Inventory | POST | `inventory/saveitemversion` | SaveItemVersionRequest | SaveItemVersionDependency | SaveItemVersionResponse | Json |
| Inventory | POST | `inventory/savePinPoints` | WorldMapPinPointsSaveRequest | SavePinPointsDependency | — |  |
| Inventory | POST | `inventory/savequestcondition` | SaveQuestConditionProgressRequest | SaveConditionProgressDataDependency | — |  |
| Inventory | POST | `inventory/savequeststatus` | SaveQuestStatusRequest | SaveQuestStatusDataDependency | — |  |
| Inventory | POST | `inventory/saveservergametime` | SaveServerGameTimeRequest | SaveServerGameTimeRequestDependency | — |  |
| Inventory | POST | `inventory/savespawnpoint` | SavePlayerSpawnPointRequest | SavePlayerSpawnPointDependency | — |  |
| Inventory | POST | `inventory/saveuniqueids` | SaveUniqueIdsRequest | SaveUniqueIdsDependency | — |  |
| Inventory | POST | `inventory/setmodifiedflora` | SaveModifiedFloraRequest | SaveModifiedFloraDependency | — |  |
| Inventory | POST | `inventory/setstructure` | SaveStructuresRequest | SaveStructuresDependency | SaveStructuresResponse | Json |
| Inventory | POST | `inventory/setstructureowner` | AddStructureOwnerRequest | SetStructureOwnerDependency | OwnershipModifiedWebResponse | Json |
| Inventory | POST | `inventory/setterraincell` | SaveTerrainRequest | SaveTerrainDependency | SaveTerrainResponse | Json |
| Inventory | POST | `inventory/setterrainoreseed` | SaveTerrainOreSeedRequest | SaveTerrainOreSeedDependency | SaveTerrainOreSeedResponse | Json |
| Inventory | POST | `inventory/setuserlogintime` | SaveUserLoginDateRequest | SaveUserLoginTimeRequestDependency | — |  |
| Inventory | POST | `inventory/updatemultipleuservote` | UpdateMultipleUserFeedbackRequest | UpdateMultipleFeedbacksDependency | — |  |
| Inventory | POST | `inventory/updateuservote` | UpdateUserFeedbackRequest | UpdateUserFeedbackDependency | CreatorFeedbackChange | Json |
| Inventory | POST | `inventoryclient/getstructuresincell` | LoadStructuresInCellRequest | LoadStructuresInCellDependency | LoadStructuresContainer | BinaryResponseHandler |
| Inventory | POST | `inventoryclient/getterraincellsinboundingbox` | LoadTerrainInBoundingBoxRequest | LoadTerrainInBoundingBoxDependency | CellDataContainer | BinaryResponseHandler |
| Inventory | POST | `inventoryclient/getterrainoreseed` | LoadTerrainOreSeedClientRequest | LoadTerrainOreSeedDependency | OreSeedResponse | Json |
| Inventory | POST | `inventoryclient/loadFogOfWar` | WorldMapFogOfWarLoadRequest | LoadFogOfWarDependency | LoadFogOfWarResponse | Json |
| Inventory | POST | `inventoryclient/saveFogOfWar` | WorldMapFogOfWarSaveRequest | SaveFogOfWarDependency | — |  |
| Lobby | POST | `client/create` | CreateGameRequest | CreateGameRequestData | CreateGameResponse | Json |
| Lobby | POST | `client/entergame` | EnterGameRequest | EnterGameRequestDependency | EnterGameResponse | Json |
| Lobby | POST | `client/enterlocalgame` | EnterLocalGameRequest | EnterLocalGameRequestDependency | EnterGameResponse | Json |
| Lobby | POST | `client/games` | GetGamesListRequestWeb | GetGamesListDependency | ListGamesResponse | Json |
| Lobby | POST | `client/transaction` | ReportTransactionRequest | ReportTransactionRequestDependency | ReportTransactionResponse | Json |
| Lobby | POST | `gameserver/gameserverupdate` | UpdateGameStateRequest | UpdateGameStateRequestData | — |  |
| Lobby | POST | `gameserver/generateId` | GenerateIdLobbyRequest | GenerateIdRequestData | GenerateIdResponse | Json |
| Lobby | POST | `gameserver/getgameserversettings` | GetGameServerSettingsRequest | GetOfficialGameSettingsDependency | GameServerSettings | Json |
| Lobby | POST | `gameserver/offlineccu` | UpdateOfflineCcuRequest | UpdateOfflineCcuRequestData | — |  |
| Lobby | POST | `gameserver/resume` | ResumeGameRequest | ResumeGameRequestData | ResumeGameResponse | Json |
| Lobby | POST | `gameserver/setplayers` | SetPlayersRequest | SetPlayersRequestData | — |  |
| Lobby | GET | `status/devmsg` | GetDevMessageDataRequest | string | DevMessageResponse | Json |

## Поля DTO

### Auth POST `auth/getaccountid`

Класс: `AccountIdFromDisplayNameRequest` (`Requests.ServerSaving\AccountIdFromDisplayNameRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
class GetAccountIdFromDisplayNameDependency [Serializable]  // Requests.Utils.OwnerDisplayName\GetAccountIdFromDisplayNameDependency.cs
  string PublicId
  string token
  string displayName

# ответ
class GetAccountIdFromDisplayNameWebResponse [Serializable]  // Requests.Utils.OwnerDisplayName\GetAccountIdFromDisplayNameWebResponse.cs
  bool usernameFound
  string ID

```

### Auth POST `auth/getownerdisplaynames`

Класс: `OwnerDisplayNameRequest` (`Requests.ServerSaving\OwnerDisplayNameRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
struct GetOwnerDisplayNamesDependency [Serializable]  // Requests.Utils.OwnerDisplayName\GetOwnerDisplayNamesDependency.cs
  string publicId
  string token
  string[] owners

# ответ
class GetOwnerDisplayNamesDisplayNameWebResponse [Serializable]  // Requests.Utils.OwnerDisplayName\GetOwnerDisplayNamesDisplayNameWebResponse.cs
  List<SerializableOwnerDisplayNames> ownerDisplayNames
    class SerializableOwnerDisplayNames [Serializable]  // Requests.Utils.OwnerDisplayName\SerializableOwnerDisplayNames.cs
      string PublicID
      string DisplayName

```

### Auth POST `auth/steamauthenticate`

Класс: `ValidatePlayerRequestSteamClient` (`Requests.Client\ValidatePlayerRequestSteamClient.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
class SteamValidatePlayerDependency   // Requests.Client\SteamValidatePlayerDependency.cs
  string SteamTicket
  bool Demo

# ответ
class AuthenticateResponse [Serializable]  // Requests.Server\AuthenticateResponse.cs
  string PublicId
  string EmailAddress
  string DisplayName
  int[] Purchases
  string[] Flags
  bool Confirmed
  string Token
  string SteamId
  int ID

```

### Auth POST `auth/steamchoosedisplayname`

Класс: `SetDisplayNameForNewSteamUsersRequest` (`Requests.SetDisplayName\SetDisplayNameForNewSteamUsersRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
class SteamChooseDisplayNameDependecy [Serializable]  // Requests.SetDisplayName\SteamChooseDisplayNameDependecy.cs
  string DisplayName
  string User

# ответ
class AuthenticateResponse [Serializable]  // Requests.Server\AuthenticateResponse.cs
  string PublicId
  string EmailAddress
  string DisplayName
  int[] Purchases
  string[] Flags
  bool Confirmed
  string Token
  string SteamId
  int ID

```

### Auth POST `auth/temporarygetuserid/`

Класс: `TemporaryMigrationRequest` (`Requests.Temporary\TemporaryMigrationRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
class TempGetUserIdDependency [Serializable]  // Requests.Temporary\TempGetUserIdDependency.cs
  string publicId
  string token

# ответ
class TempGetUserIdResponse [Serializable]  // Requests.Temporary\TempGetUserIdResponse.cs
  string publicId
  string token
  int userId

```

### Auth POST `auth/token/`

Класс: `ValidatePlayerRequestClient` (`Requests.Client\ValidatePlayerRequestClient.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
class ValidatePlayerDependency [Serializable]  // Requests.Client\ValidatePlayerDependency.cs
  string PublicID
  string Token

# ответ
class AuthenticateResponse [Serializable]  // Requests.Server\AuthenticateResponse.cs
  string PublicId
  string EmailAddress
  string DisplayName
  int[] Purchases
  string[] Flags
  bool Confirmed
  string Token
  string SteamId
  int ID

```

### Auth POST `auth/token/`

Класс: `ValidatePlayerRequestServer` (`Requests.Server\ValidatePlayerRequestServer.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
?? IVerificationDependency не найден
# ответ
class VerificationResponse [Serializable]  // Requests.Server\VerificationResponse.cs
  string PublicId
  string EmailAddress
  string DisplayName
  int[] Purchases
  string[] Flags
  bool Confirmed
  string Token
  string SteamId

```

### Inventory POST `inventory/addexclusionzone`

Класс: `AddExclusionZoneRequest` (`Requests.ServerSaving\AddExclusionZoneRequest.cs`), база `BaseWebRequestAnswerOnFail`.

```text
# тело запроса
struct AddExclusionZoneDependency [Serializable]  // Requests.Utils.ExclusionZone\AddExclusionZoneDependency.cs
  long gameId
  string gameGuid
  uint exclusionZoneId
  string primaryOwner
  string[] coOwnerIds
  string[] landlordIds
  string[] residentIds

```

### Inventory POST `inventory/changestructureexclusionzone`

Класс: `ChangeStructureExclusionZoneRequest` (`Requests.ServerSaving\ChangeStructureExclusionZoneRequest.cs`), база `BaseWebRequestAnswerOnFail`.

```text
# тело запроса
struct ChangeStructureExclusionZoneDependency [Serializable]  // Requests.Utils.ExclusionZone\ChangeStructureExclusionZoneDependency.cs
  long gameId
  string gameGuid
  uint newExclusionZoneId
  uint[] structureIds

```

### Inventory POST `inventory/changestructureowner`

Класс: `ChangeStructureOwnerRequest` (`Requests.ServerSaving\ChangeStructureOwnerRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
struct ChangeStructureOwnerDependency [Serializable]  // Requests.Utils.StructureOwner\ChangeStructureOwnerDependency.cs
  long gameId
  string gameGuid
  uint exclusionZoneId
  string PublicId
  byte prevOwnershipRole
  byte newOwnershipRole

# ответ
class OwnershipModifiedWebResponse [Serializable]  // Requests.Utils.StructureOwner\OwnershipModifiedWebResponse.cs
  int rowsModified

```

### Inventory POST `inventory/deletedurabilityitem`

Класс: `DeleteDurabilityItemRequest` (`Requests.ServerSaving\DeleteDurabilityItemRequest.cs`), база `BaseWebRequestAnswerOnFail`.

```text
# тело запроса
struct DurabilityItemDeleteRequestMessage [Serializable]  // Requests.Utils.Durability\DurabilityItemDeleteRequestMessage.cs
  int uniqueId
  long gameId
  string gameGuid

```

### Inventory POST `inventory/deletegamedata`

Класс: `DeleteGameDataRequest` (`Requests.ServerSaving\DeleteGameDataRequest.cs`), база `BaseWebRequestAnswerOnFail`.

```text
# тело запроса
class DeleteGameDataDependency [Serializable]  // Requests.ServerSaving\DeleteGameDataDependency.cs

```

### Inventory POST `inventory/deleteinventoryobject`

Класс: `DeleteInventoryRequest` (`Requests.ServerSaving\DeleteInventoryRequest.cs`), база `BaseWebRequestAnswerOnFail`.

```text
# тело запроса
class DeleteInventoryDependency [Serializable]  // Requests.Utils.Inventory\DeleteInventoryDependency.cs
  long gameId
  uint uniqueId
  string PublicId
  string token

```

### Inventory POST `inventory/deleteitemfromstoragechest`

Класс: `DeleteStorageChestItemRequest` (`Requests.ServerSaving\DeleteStorageChestItemRequest.cs`), база `BaseWebRequestAnswerOnFail`.

```text
# тело запроса
struct StorageChestItemDeleteRequestMessage [Serializable]  // Requests.Utils.StorageChests\StorageChestItemDeleteRequestMessage.cs
  uint resourceId
  long gameId
  string gameGuid

```

### Inventory POST `inventory/deletespawnpoint`

Класс: `DeletePlayerSpawnPointRequest` (`Requests.ServerSaving\DeletePlayerSpawnPointRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
class DeletePlayerSpawnPointDependency [Serializable]  // Requests.Utils.SpawnPoints\DeletePlayerSpawnPointDependency.cs
  long gameId
  string gameGuid
  int uniqueId

```

### Inventory POST `inventory/getcreatorfeedback`

Класс: `GetAllCreatorFeedbackRequest` (`Game.CreatorFeedback.Server\GetAllCreatorFeedbackRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
struct GetCreatorFeedbackRequestDependency [Serializable]  // Game.CreatorFeedback.Server\GetCreatorFeedbackRequestDependency.cs
  long gameId
  uint exclusionZoneId

# ответ
struct GetCreatorFeedbackResponse [Serializable]  // Game.CreatorFeedback.Server\GetCreatorFeedbackResponse.cs
  uint exclusionZoneId
  List<CreatorFeedback> creatorFeedback
    struct CreatorFeedback [Serializable]  // Game.CreatorFeedback.Server\CreatorFeedback.cs
      string userPublicId
      uint voteType

```

### Inventory POST `inventory/getexclusionzones`

Класс: `LoadExclusionZonesRequest` (`Requests.ServerSaving\LoadExclusionZonesRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
struct LoadStructuresDependency [Serializable]  // Requests.Utils.Structures\LoadStructuresDependency.cs
  long gameId
  string gameGuid

# ответ
struct LoadExclusionZonesContainer [Serializable]  // Requests.Utils.ExclusionZone\LoadExclusionZonesContainer.cs
  List<ExclusionZoneData> exclusionZones
    struct ExclusionZoneData [Serializable]  // Requests.Utils.ExclusionZone\ExclusionZoneData.cs
      uint exclusionZoneId
      string primaryOwnerPublicID
      string coOwnersPublicID
      string landlordsPublicID
      string residentsPublicID

```

### Inventory POST `inventory/getinventory`

Класс: `LoadInventoryRequest` (`Requests.ServerSaving\LoadInventoryRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
class LoadInventoryDependency [Serializable]  // Requests.Utils.Inventory\LoadInventoryDependency.cs
  string PublicId
  long gameId
  string token

# ответ
class LoadInventoryWebResponse [Serializable]  // Requests.Utils.Inventory\LoadInventoryWebResponse.cs
  List<SerializableInventoryItem> Items
    class SerializableInventoryItem [Serializable]  // Requests.Utils.Inventory\SerializableInventoryItem.cs
      string itemHashId
      uint itemCount
      uint uniqueId
      short slotIndex
      string resourcesUsedHashId
      bool hasVersionId
      uint versionId

```

### Inventory POST `inventory/getitemversion`

Класс: `LoadVersionOutlineRequest` (`Requests.ServerSaving.ItemVersions\LoadVersionOutlineRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
struct LoadItemVersionDependency [Serializable]  // Requests.Utils.ItemVersions\LoadItemVersionDependency.cs
  long gameId
  string gameGuid
  uint versionToLoad

# ответ
struct LoadItemVersionResponse [Serializable]  // Requests.Utils.ItemVersions\LoadItemVersionResponse.cs
  uint versionId
  string name
  uint revisionNumber
  byte[] compressedOutlineData
  int compressedOutlineDataSize

```

### Inventory POST `inventory/getitemversiondefinition`

Класс: `LoadMultipleItemVersionDefinitionRequest` (`Requests.ServerSaving.ItemVersions\LoadMultipleItemVersionDefinitionRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
struct LoadMultipleItemVersionDependency [Serializable]  // Requests.Utils.ItemVersions\LoadMultipleItemVersionDependency.cs
  long gameId
  string gameGuid
  uint[] versionsToLoad

# ответ
struct LoadMultipleVersionsWebResponse [Serializable]  // Requests.Utils.ItemVersions\LoadMultipleVersionsWebResponse.cs
  List<LoadMultipleItemVersionSingleDefinition> versions
    struct LoadMultipleItemVersionSingleDefinition [Serializable]  // Requests.Utils.ItemVersions\LoadMultipleItemVersionSingleDefinition.cs
      uint versionId
      string name
      uint revisionNumber

```

### Inventory POST `inventory/getmodifiedflora`

Класс: `LoadModifiedFloraRequest` (`Requests.ServerSaving\LoadModifiedFloraRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
class LoadModifiedFloraDependency [Serializable]  // Requests.Utils.ModifiedFlora\LoadModifiedFloraDependency.cs
  long gameId
  string gameGuid

# ответ
class LoadModifiedFloraWebResponse [Serializable]  // Requests.Utils.ModifiedFlora\LoadModifiedFloraWebResponse.cs
  List<SerializableModifiedFloraData> modifiedFlora
    struct SerializableModifiedFloraData [Serializable]  // Requests.Utils.ModifiedFlora\SerializableModifiedFloraData.cs
      int worldCellIdX
      int worldCellIdY
      int worldCellIdZ
      int idInCell
      float xPos
      float yPos
      float zPos

```

### Inventory POST `inventory/getmultiplecreatorfeedback`

Класс: `GetMultipleCreatorFeedbackRequest` (`Game.CreatorFeedback.Server\GetMultipleCreatorFeedbackRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
struct GetMultipleFeedbackRequestDependency [Serializable]  // Game.CreatorFeedback.Server\GetMultipleFeedbackRequestDependency.cs
  long gameId
  uint baseExclusionZoneId
  uint[] exclusionZoneIds

# ответ
struct GetMultipleCreatorFeedbackResponse [Serializable]  // Game.CreatorFeedback.Server\GetMultipleCreatorFeedbackResponse.cs
  uint baseExclusionZoneId
  uint[] exclusionZoneIds
  List<MultipleCreatorFeedback> creatorFeedback
    struct MultipleCreatorFeedback [Serializable]  // Game.CreatorFeedback.Server\MultipleCreatorFeedback.cs
      string userPublicId
      uint voteType

```

### Inventory POST `inventory/getspawnpoints`

Класс: `LoadPlayerSpawnPointRequest` (`Requests.ServerSaving\LoadPlayerSpawnPointRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
struct LoadPlayerSpawnPointDependency [Serializable]  // Requests.Utils.SpawnPoints\LoadPlayerSpawnPointDependency.cs
  long gameId
  string gameGuid
  string PublicId

# ответ
struct PlayerSpawnPointTupleContainer [Serializable]  // Requests.Utils.SpawnPoints\PlayerSpawnPointTupleContainer.cs
  List<PlayerSpawnPointDBData> playerSpawnPoints
    struct PlayerSpawnPointDBData [Serializable]  // Requests.Utils.SpawnPoints\PlayerSpawnPointDBData.cs
      int uniqueId
      string PublicID
      float x
      float y
      float z
      bool selected

```

### Inventory POST `inventory/getstructures`

Класс: `LoadStructuresRequest` (`Requests.ServerSaving\LoadStructuresRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
struct LoadStructuresDependency [Serializable]  // Requests.Utils.Structures\LoadStructuresDependency.cs
  long gameId
  string gameGuid

# ответ
struct LoadStructuresContainer [Serializable]  // Requests.Utils.Structures\LoadStructuresContainer.cs
  List<StructurePlacementDataCompressed> structures
    struct StructurePlacementDataCompressed [Serializable]  // Requests.Utils.Structures\StructurePlacementDataCompressed.cs
      long gameId
      uint structureId
      string itemHashId
      string resourcesUsedHashId
      string placedByPublicId
      byte[] compressedData
      int outlineDataSize
      uint exclusionZoneId

```

### Inventory POST `inventory/getterraincells`

Класс: `LoadTerrainRequest` (`Requests.ServerSaving\LoadTerrainRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
struct LoadTerrainDependency [Serializable]  // Requests.Utils.Terrain\LoadTerrainDependency.cs
  long gameId
  string gameGuid

# ответ
struct CellDataContainer [Serializable]  // Requests.Utils.Terrain\CellDataContainer.cs
  List<CellData> cellData
    struct CellData [Serializable]  // Requests.Utils.Terrain\CellData.cs
      long cellId
      byte[] binaryData
      int size
      ushort modifications
      uint version

```

### Inventory POST `inventory/getterrainoreseed`

Класс: `LoadTerrainOreSeedServerRequest` (`Requests.ServerSaving\LoadTerrainOreSeedServerRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
struct LoadTerrainDependency [Serializable]  // Requests.Utils.Terrain\LoadTerrainDependency.cs
  long gameId
  string gameGuid

# ответ
struct OreSeedResponse [Serializable]  // Requests.Utils.TerrainOreSeed\OreSeedResponse.cs
  int seed

```

### Inventory POST `inventory/getuniqueids`

Класс: `LoadUniqueIdsRequest` (`Requests.ServerSaving\LoadUniqueIdsRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
class LoadUniqueIdsDependency [Serializable]  // Requests.Utils.UniqueIds\LoadUniqueIdsDependency.cs
  string inventoryUIDKey
  string structureUIDKey
  string exclusionzoneUIDKey
  long gameId
  string gameGuid

# ответ
class LoadUniqueIdsWebResponse [Serializable]  // Requests.Utils.UniqueIds\LoadUniqueIdsWebResponse.cs
  List<string> keys
  List<uint> values

```

### Inventory POST `inventory/getuserslogintime`

Класс: `LoadUsersLoginDateRequest` (`Requests.ServerSaving.ServerLoginTime\LoadUsersLoginDateRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
struct LoadUsersLoginTimeDependency [Serializable]  // Requests.Utils.ServerLoginTime\LoadUsersLoginTimeDependency.cs
  long gameId
  string gameGuid

# ответ
struct UsersLoginDataContainer [Serializable]  // Requests.Utils.ServerLoginTime\UsersLoginDataContainer.cs
  List<UserLoginTime> usersData
    struct UserLoginTime [Serializable]  // Requests.Utils.ServerLoginTime\UserLoginTime.cs
      string publicId
      double loginTime

```

### Inventory POST `inventory/getuservote`

Класс: `GetSingleCreatorFeedbackRequest` (`Game.CreatorFeedback.Server\GetSingleCreatorFeedbackRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
struct GetSingleCreatorFeedbackRequestDependency [Serializable]  // Game.CreatorFeedback.Server\GetSingleCreatorFeedbackRequestDependency.cs
  long gameId
  uint exclusionZoneId
  string userPublicId
  int senderPlayerId

# ответ
struct GetSingleCreatorFeedbackResponse [Serializable]  // Game.CreatorFeedback.Server\GetSingleCreatorFeedbackResponse.cs
  uint exclusionZoneId
  string publicId
  uint voteType
  int senderPlayerId

```

### Inventory POST `inventory/loadDurability`

Класс: `LoadDurabilityRequest` (`Requests.ServerSaving\LoadDurabilityRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
class LoadDurabilityDependency [Serializable]  // Requests.Utils.Durability\LoadDurabilityDependency.cs
  long gameId
  string gameGuid
  int[] itemsId
  int requestId

# ответ
class DurabilityDataContainer [Serializable]  // Requests.Utils.Durability\DurabilityDataContainer.cs
  List<DurabilityDataElement> durabilityData
    struct DurabilityDataElement [Serializable]  // Requests.Utils.Durability\DurabilityDataElement.cs
      int itemId
      float durability
  int requestID

```

### Inventory POST `inventory/loadenchantments`

Класс: `LoadEnchantmentRequest` (`Requests.ServerSaving\LoadEnchantmentRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
class LoadEnchantmentDependency [Serializable]  // Requests.Utils.Enchantments\LoadEnchantmentDependency.cs
  long gameId
  string gameGuid
  uint[] itemsId

# ответ
class EnchantmentDataContainer [Serializable]  // Requests.Utils.Enchantments\EnchantmentDataContainer.cs
  List<EnchantmentDataElement> enchantmentData
    struct EnchantmentDataElement [Serializable]  // Requests.Utils.Enchantments\EnchantmentDataElement.cs
      uint itemId
      string stat0
      string stat1
      string stat2
      uint magicEssenceCount
      bool masterwork

```

### Inventory POST `inventory/loadPinPoints`

Класс: `WorldMapPinPointLoadRequest` (`Requests.ServerSaving\WorldMapPinPointLoadRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
class LoadPinPointsDependency [Serializable]  // Requests.Utils.WorldMap\LoadPinPointsDependency.cs
  long gameId
  string PublicId

# ответ
class LoadPinPointAnswer [Serializable]  // Requests.Utils.WorldMap\LoadPinPointAnswer.cs
  long gameId
  string PublicId
  string pinPoints

```

### Inventory POST `inventory/loadquestprogress`

Класс: `LoadQuestProgressRequest` (`Requests.ServerSaving.Quest\LoadQuestProgressRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
class LoadQuestProgressDependency [Serializable]  // Requests.Utils.Quest\LoadQuestProgressDependency.cs
  long gameId
  string gameGuid
  string PublicId

# ответ
class ExistingQuestProgressDataContainer [Serializable]  // Requests.Utils.Quest\ExistingQuestProgressDataContainer.cs
  List<QuestStatusResponseData> questStatusData
    class QuestStatusResponseData [Serializable]  // Requests.Utils.Quest\QuestStatusResponseData.cs
      string questHashId
      bool isCompleted
      int rewardStructureId
      bool isRewardAvailable
      bool isTracked
  List<QuestConditionProgressResponseData> conditionProgressData
    class QuestConditionProgressResponseData [Serializable]  // Requests.Utils.Quest\QuestConditionProgressResponseData.cs
      string conditionHashId
      uint progressCount
  string PublicId

```

### Inventory POST `inventory/loadservergametime`

Класс: `LoadServerGameTimeRequest` (`Requests.ServerSaving.ServerLoginTime\LoadServerGameTimeRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
struct LoadServerGameTimeDependency [Serializable]  // Requests.Utils.ServerLoginTime\LoadServerGameTimeDependency.cs
  long gameId
  string gameGuid

# ответ
struct LoadServerGameTimeResponse [Serializable]  // Requests.Utils.ServerLoginTime\LoadServerGameTimeResponse.cs
  double gameTime

```

### Inventory POST `inventory/loadstoragechest`

Класс: `LoadStorageChestsRequest` (`Requests.ServerSaving\LoadStorageChestsRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
struct StorageChestLoadRequestMessage [Serializable]  // Requests.Utils.StorageChests\StorageChestLoadRequestMessage.cs
  uint[] storageIds
  long gameId
  string gameGuid

# ответ
struct StorageChestLoadResponseMessage [Serializable]  // Requests.Utils.StorageChests\StorageChestLoadResponseMessage.cs
  List<ItemTuple> items
    struct ItemTuple [Serializable]  // Requests.Utils.StorageChests\ItemTuple.cs
      uint storageId
      uint resourceId
      string itemHashId
      uint amount
      string resourcesUsedHashId
      long gameId
      ushort slotIndex
      bool hasVersion
      uint versionId

```

### Inventory POST `inventory/removeallcreatorfeedback`

Класс: `RemoveAllCreatorFeedbackRequest` (`Game.CreatorFeedback.Server\RemoveAllCreatorFeedbackRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
struct RemoveAllCreatorFeedbackRequestDependency [Serializable]  // Game.CreatorFeedback.Server\RemoveAllCreatorFeedbackRequestDependency.cs
  long gameId
  uint exclusionZoneId

```

### Inventory POST `inventory/removeexclusionzone`

Класс: `RemoveExclusionZoneRequest` (`Requests.ServerSaving\RemoveExclusionZoneRequest.cs`), база `BaseWebRequestAnswerOnFail`.

```text
# тело запроса
struct RemoveExclusionZoneDependency [Serializable]  // Requests.Utils.ExclusionZone\RemoveExclusionZoneDependency.cs
  long gameId
  string gameGuid
  uint exclusionZoneId

```

### Inventory POST `inventory/removemodifiedflora`

Класс: `RemoveModifiedFloraRequest` (`Requests.ServerSaving\RemoveModifiedFloraRequest.cs`), база `BaseWebRequestAnswerOnFail`.

```text
# тело запроса
struct RemoveModifiedFloraDependency [Serializable]  // Requests.Utils.ModifiedFlora\RemoveModifiedFloraDependency.cs
  long gameId
  string gameGuid
  int worldCellIdX
  int worldCellIdY
  int worldCellIdZ
  int idInCell

```

### Inventory POST `inventory/removestructure`

Класс: `RemoveStructuresRequest` (`Requests.ServerSaving\RemoveStructuresRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
struct RemoveStructuresDependency [Serializable]  // Requests.Utils.Structures\RemoveStructuresDependency.cs
  long gameId
  string gameGuid
  uint structureId
  int messageId

# ответ
struct SaveStructuresResponse   // Requests.Utils.Structures\SaveStructuresResponse.cs
  int messageId

```

### Inventory POST `inventory/removestructurelist`

Класс: `RemoveStructureListRequest` (`Requests.ServerSaving\RemoveStructureListRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
struct RemoveStructureListDependency [Serializable]  // Requests.Utils.Structures\RemoveStructureListDependency.cs
  long gameId
  string gameGuid
  uint[] structureIds
  int messageId

# ответ
struct RemoveStructureListResponse [Serializable]  // Requests.Utils.Structures\RemoveStructureListResponse.cs
  int rowsModified
  int messageId

```

### Inventory POST `inventory/removestructureowner`

Класс: `RemoveStructureOwnerRequest` (`Requests.ServerSaving\RemoveStructureOwnerRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
struct RemoveStructureOwnerDependency [Serializable]  // Requests.Utils.StructureOwner\RemoveStructureOwnerDependency.cs
  long gameId
  string gameGuid
  uint exclusionZoneId
  string PublicId
  byte ownershipRole

# ответ
class OwnershipModifiedWebResponse [Serializable]  // Requests.Utils.StructureOwner\OwnershipModifiedWebResponse.cs
  int rowsModified

```

### Inventory POST `inventory/removeterraincells`

Класс: `ResetTerrainCellsRequest` (`Requests.ServerSaving\ResetTerrainCellsRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
struct ResetTerrainCellsDependency [Serializable]  // Requests.Utils.Terrain\ResetTerrainCellsDependency.cs
  long gameId
  string gameGuid
  long[] cellIds

# ответ
struct ResetTerrainResponse [Serializable]  // Requests.Utils.Terrain\ResetTerrainResponse.cs
  int rowsModified

```

### Inventory POST `inventory/removeuservote`

Класс: `RemoveUserFeedbackRequest` (`Game.CreatorFeedback.Server\RemoveUserFeedbackRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
struct RemoveUserVoteDependency [Serializable]  // Game.CreatorFeedback.Server\RemoveUserVoteDependency.cs
  long gameId
  string userPublicId
  uint exclusionZoneId

# ответ
struct CreatorFeedbackChange [Serializable]  // Game.CreatorFeedback.Server\CreatorFeedbackChange.cs
  string userPublicId
  uint exclusionZoneId
  uint feedbackType
  uint previousFeedbackType

```

### Inventory POST `inventory/saveDurability`

Класс: `SaveDurabilityRequest` (`Requests.ServerSaving\SaveDurabilityRequest.cs`), база `BaseWebRequestAnswerOnFail`.

```text
# тело запроса
struct SaveDurabilityDependency [Serializable]  // Requests.Utils.Durability\SaveDurabilityDependency.cs
  long gameId
  string gameGuid
  int uniqueId
  float durability

```

### Inventory POST `inventory/saveenchantment`

Класс: `SaveEnchantmentRequest` (`Requests.ServerSaving\SaveEnchantmentRequest.cs`), база `BaseWebRequestAnswerOnFail`.

```text
# тело запроса
struct SaveEnchantmentDependency [Serializable]  // Requests.Utils.Enchantments\SaveEnchantmentDependency.cs
  long gameId
  string gameGuid
  uint uniqueId
  string stat0
  string stat1
  string stat2
  uint magicEssenceCount
  bool masterwork

```

### Inventory POST `inventory/saveinventory`

Класс: `SaveInventoryRequest` (`Requests.ServerSaving\SaveInventoryRequest.cs`), база `BaseWebRequestAnswerOnFail`.

```text
# тело запроса
class SaveInventoryDependency [Serializable]  // Requests.Utils.Inventory\SaveInventoryDependency.cs
  string PublicId
  long gameId
  string itemHashId
  uint resourceAmount
  uint uniqueId
  ushort slotIndex
  string[] resourcesUsedHashId
  string token
  bool hasVersionId
  uint versionId

```

### Inventory POST `inventory/saveiteminstoragechest`

Класс: `SaveStorageChestItemRequest` (`Requests.ServerSaving\SaveStorageChestItemRequest.cs`), база `BaseWebRequestAnswerOnFail`.

```text
# тело запроса
struct StorageChestItemSaveRequestMessage [Serializable]  // Requests.Utils.StorageChests\StorageChestItemSaveRequestMessage.cs
  uint storageId
  uint resourceId
  string itemHashId
  int amount
  string[] resourcesUsedHashId
  long gameId
  string gameGuid
  ushort slotIndex
  bool hasVersion
  uint versionId

```

### Inventory POST `inventory/saveitemversion`

Класс: `SaveItemVersionRequest` (`Requests.ServerSaving.ItemVersions\SaveItemVersionRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
struct SaveItemVersionDependency [Serializable]  // Requests.Utils.ItemVersions\SaveItemVersionDependency.cs
  long gameId
  string gameGuid
  string name
  uint revisionNumber
  byte[] outlineData

# ответ
struct SaveItemVersionResponse [Serializable]  // Requests.Utils.ItemVersions\SaveItemVersionResponse.cs
  uint newVersionId

```

### Inventory POST `inventory/savePinPoints`

Класс: `WorldMapPinPointsSaveRequest` (`Requests.ServerSaving\WorldMapPinPointsSaveRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
class SavePinPointsDependency [Serializable]  // Requests.Utils.WorldMap\SavePinPointsDependency.cs
  long gameId
  string PublicId
  string pinPoints

```

### Inventory POST `inventory/savequestcondition`

Класс: `SaveQuestConditionProgressRequest` (`Requests.ServerSaving.Quest\SaveQuestConditionProgressRequest.cs`), база `BaseWebRequestAnswerOnFail`.

```text
# тело запроса
struct SaveConditionProgressDataDependency [Serializable]  // Requests.Utils.Quest\SaveConditionProgressDataDependency.cs
  string gameGuid
  string PublicId
  long gameId
  string conditionHashId
  uint progressCount

```

### Inventory POST `inventory/savequeststatus`

Класс: `SaveQuestStatusRequest` (`Requests.ServerSaving.Quest\SaveQuestStatusRequest.cs`), база `BaseWebRequestAnswerOnFail`.

```text
# тело запроса
struct SaveQuestStatusDataDependency [Serializable]  // Requests.Utils.Quest\SaveQuestStatusDataDependency.cs
  string gameGuid
  string PublicId
  long gameId
  string questHashId
  bool isCompleted
  int rewardStructureId
  bool isRewardAvailable
  bool isTracked

```

### Inventory POST `inventory/saveservergametime`

Класс: `SaveServerGameTimeRequest` (`Requests.ServerSaving.ServerLoginTime\SaveServerGameTimeRequest.cs`), база `BaseWebRequestAnswerOnFail`.

```text
# тело запроса
struct SaveServerGameTimeRequestDependency [Serializable]  // Requests.Utils.ServerLoginTime\SaveServerGameTimeRequestDependency.cs
  long gameId
  string gameGuid
  double gameTime

```

### Inventory POST `inventory/savespawnpoint`

Класс: `SavePlayerSpawnPointRequest` (`Requests.ServerSaving\SavePlayerSpawnPointRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
class SavePlayerSpawnPointDependency [Serializable]  // Requests.Utils.SpawnPoints\SavePlayerSpawnPointDependency.cs
  long gameId
  string gameGuid
  int uniqueId
  string PublicId
  float x
  float y
  float z
  bool selected

```

### Inventory POST `inventory/saveuniqueids`

Класс: `SaveUniqueIdsRequest` (`Requests.ServerSaving\SaveUniqueIdsRequest.cs`), база `BaseWebRequestAnswerOnFail`.

```text
# тело запроса
class SaveUniqueIdsDependency [Serializable]  // Requests.Utils.UniqueIds\SaveUniqueIdsDependency.cs
  string key
  uint uniqueId
  long gameId
  string gameGuid

```

### Inventory POST `inventory/setmodifiedflora`

Класс: `SaveModifiedFloraRequest` (`Requests.ServerSaving\SaveModifiedFloraRequest.cs`), база `BaseWebRequestAnswerOnFail`.

```text
# тело запроса
struct SaveModifiedFloraDependency [Serializable]  // Requests.Utils.ModifiedFlora\SaveModifiedFloraDependency.cs
  long gameId
  string gameGuid
  int worldCellIdX
  int worldCellIdY
  int worldCellIdZ
  int idInCell
  float xPos
  float yPos
  float zPos

```

### Inventory POST `inventory/setstructure`

Класс: `SaveStructuresRequest` (`Requests.ServerSaving\SaveStructuresRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
struct SaveStructuresDependency [Serializable]  // Requests.Utils.Structures\SaveStructuresDependency.cs
  long gameId
  string gameGuid
  uint structureId
  string structureHashId
  string[] resourcesUsedHashId
  string placedByPublicID
  byte[] positionAndOutlineData
  uint exclusionZoneId
  ulong cellId
  int messageId

# ответ
struct SaveStructuresResponse   // Requests.Utils.Structures\SaveStructuresResponse.cs
  int messageId

```

### Inventory POST `inventory/setstructureowner`

Класс: `AddStructureOwnerRequest` (`Requests.ServerSaving\AddStructureOwnerRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
struct SetStructureOwnerDependency [Serializable]  // Requests.Utils.StructureOwner\SetStructureOwnerDependency.cs
  long gameId
  string gameGuid
  uint exclusionZoneId
  string PublicId
  byte ownershipRole

# ответ
class OwnershipModifiedWebResponse [Serializable]  // Requests.Utils.StructureOwner\OwnershipModifiedWebResponse.cs
  int rowsModified

```

### Inventory POST `inventory/setterraincell`

Класс: `SaveTerrainRequest` (`Requests.ServerSaving\SaveTerrainRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
struct SaveTerrainDependency [Serializable]  // Requests.Utils.Terrain\SaveTerrainDependency.cs
  long gameId
  string gameGuid
  long cellId
  byte[] cellData
  int posX
  int posY
  int posZ
  uint version
  ushort modifications
  int messageId

# ответ
struct SaveTerrainResponse   // Requests.Utils.Terrain\SaveTerrainResponse.cs
  int rowsModified
  int messageId

```

### Inventory POST `inventory/setterrainoreseed`

Класс: `SaveTerrainOreSeedRequest` (`Requests.ServerSaving\SaveTerrainOreSeedRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
struct SaveTerrainOreSeedDependency [Serializable]  // Requests.Utils.TerrainOreSeed\SaveTerrainOreSeedDependency.cs
  long gameId
  string gameGuid
  int seed

# ответ
struct SaveTerrainOreSeedResponse [Serializable]  // Requests.Utils.TerrainOreSeed\SaveTerrainOreSeedResponse.cs
  int rowsModified
  int seed

```

### Inventory POST `inventory/setuserlogintime`

Класс: `SaveUserLoginDateRequest` (`Requests.ServerSaving.ServerLoginTime\SaveUserLoginDateRequest.cs`), база `BaseWebRequestAnswerOnFail`.

```text
# тело запроса
struct SaveUserLoginTimeRequestDependency [Serializable]  // Requests.Utils.ServerLoginTime\SaveUserLoginTimeRequestDependency.cs
  long gameId
  string gameGuid
  string publicId
  double loginTime

```

### Inventory POST `inventory/updatemultipleuservote`

Класс: `UpdateMultipleUserFeedbackRequest` (`Game.CreatorFeedback.Server\UpdateMultipleUserFeedbackRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
struct UpdateMultipleFeedbacksDependency [Serializable]  // Game.CreatorFeedback.Server\UpdateMultipleFeedbacksDependency.cs
  long gameId
  uint exclusionZoneId
  List<MultipleCreatorFeedback> creatorFeedbacks
    struct MultipleCreatorFeedback [Serializable]  // Game.CreatorFeedback.Server\MultipleCreatorFeedback.cs
      string userPublicId
      uint voteType

```

### Inventory POST `inventory/updateuservote`

Класс: `UpdateUserFeedbackRequest` (`Game.CreatorFeedback.Server\UpdateUserFeedbackRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
struct UpdateUserFeedbackDependency [Serializable]  // Game.CreatorFeedback.Server\UpdateUserFeedbackDependency.cs
  long gameId
  string userPublicId
  uint exclusionZoneId
  uint voteType

# ответ
struct CreatorFeedbackChange [Serializable]  // Game.CreatorFeedback.Server\CreatorFeedbackChange.cs
  string userPublicId
  uint exclusionZoneId
  uint feedbackType
  uint previousFeedbackType

```

### Inventory POST `inventoryclient/getstructuresincell`

Класс: `LoadStructuresInCellRequest` (`Requests.ClientSaving\LoadStructuresInCellRequest.cs`), база `BaseWebRequestAnswerOnCompleteAsync`.

```text
# тело запроса
struct LoadStructuresInCellDependency [Serializable]  // Requests.Utils.Structures\LoadStructuresInCellDependency.cs
  string PublicId
  string Token
  long GameId
  ulong CellId

# ответ
struct LoadStructuresContainer [Serializable]  // Requests.Utils.Structures\LoadStructuresContainer.cs
  List<StructurePlacementDataCompressed> structures
    struct StructurePlacementDataCompressed [Serializable]  // Requests.Utils.Structures\StructurePlacementDataCompressed.cs
      long gameId
      uint structureId
      string itemHashId
      string resourcesUsedHashId
      string placedByPublicId
      byte[] compressedData
      int outlineDataSize
      uint exclusionZoneId

```

### Inventory POST `inventoryclient/getterraincellsinboundingbox`

Класс: `LoadTerrainInBoundingBoxRequest` (`Requests.ClientSaving\LoadTerrainInBoundingBoxRequest.cs`), база `BaseWebRequestAnswerOnCompleteAsync`.

```text
# тело запроса
struct LoadTerrainInBoundingBoxDependency [Serializable]  // Requests.Utils.Terrain\LoadTerrainInBoundingBoxDependency.cs
  string PublicId
  string Token
  long GameId
  int MinX
  int MinY
  int MinZ
  int MaxX
  int MaxY
  int MaxZ
  ushort MinModifications
  ushort MaxModifications

# ответ
struct CellDataContainer [Serializable]  // Requests.Utils.Terrain\CellDataContainer.cs
  List<CellData> cellData
    struct CellData [Serializable]  // Requests.Utils.Terrain\CellData.cs
      long cellId
      byte[] binaryData
      int size
      ushort modifications
      uint version

```

### Inventory POST `inventoryclient/getterrainoreseed`

Класс: `LoadTerrainOreSeedClientRequest` (`Requests.ClientLoading\LoadTerrainOreSeedClientRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
struct LoadTerrainOreSeedDependency [Serializable]  // Requests.Utils.TerrainOreSeed\LoadTerrainOreSeedDependency.cs
  string PublicId
  string Token
  long GameId

# ответ
struct OreSeedResponse [Serializable]  // Requests.Utils.TerrainOreSeed\OreSeedResponse.cs
  int seed

```

### Inventory POST `inventoryclient/loadFogOfWar`

Класс: `WorldMapFogOfWarLoadRequest` (`Requests.ServerSaving\WorldMapFogOfWarLoadRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
class LoadFogOfWarDependency [Serializable]  // Requests.Utils.WorldMap\LoadFogOfWarDependency.cs
  long gameId
  string PublicId
  string token

# ответ
class LoadFogOfWarResponse [Serializable]  // Requests.Utils.WorldMap\LoadFogOfWarResponse.cs
  long gameId
  string PublicID
  string bitField

```

### Inventory POST `inventoryclient/saveFogOfWar`

Класс: `WorldMapFogOfWarSaveRequest` (`Requests.ServerSaving\WorldMapFogOfWarSaveRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
class SaveFogOfWarDependency [Serializable]  // Requests.Utils.WorldMap\SaveFogOfWarDependency.cs
  long gameId
  string publicId
  byte[] bitField
  string token

```

### Lobby POST `client/create`

Класс: `CreateGameRequest` (`Requests.Lobby\CreateGameRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
class CreateGameRequestData [Serializable]  // Requests.Lobby\CreateGameRequestData.cs
  string PublicId
  string Token
  char Bucket

# ответ
class CreateGameResponse [Serializable]  // Requests.Lobby\CreateGameResponse.cs
  long GameId
  string GameGuid

```

### Lobby POST `client/entergame`

Класс: `EnterGameRequest` (`Requests.Lobby\EnterGameRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
class EnterGameRequestDependency [Serializable]  // Requests.Lobby\EnterGameRequestDependency.cs
  string PublicId
  string Token
  long GameId
  string GameVersion
  string ServerPassword

# ответ
class EnterGameResponse [Serializable]  // Requests.Lobby\EnterGameResponse.cs
  LobbyErrorCode ErrorCode
    enum LobbyErrorCode   // Requests.Lobby\LobbyErrorCode.cs
      { OK, IncompatibleServer, FullServer, IncorrectPassword, ServerUnavailable, Disconnected, OutOfDate }
  string RoomName
  long GameId
  string Region
  int Ping

```

### Lobby POST `client/enterlocalgame`

Класс: `EnterLocalGameRequest` (`Requests.Lobby\EnterLocalGameRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
class EnterLocalGameRequestDependency [Serializable]  // Requests.Lobby\EnterLocalGameRequestDependency.cs
  string PublicId
  string Token
  long GameId
  string GameVersion

# ответ
class EnterGameResponse [Serializable]  // Requests.Lobby\EnterGameResponse.cs
  LobbyErrorCode ErrorCode
    enum LobbyErrorCode   // Requests.Lobby\LobbyErrorCode.cs
      { OK, IncompatibleServer, FullServer, IncorrectPassword, ServerUnavailable, Disconnected, OutOfDate }
  string RoomName
  long GameId
  string Region
  int Ping

```

### Lobby POST `client/games`

Класс: `GetGamesListRequestWeb` (`Requests.Lobby\GetGamesListRequestWeb.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
class GetGamesListDependency [Serializable]  // Requests.Lobby\GetGamesListDependency.cs
  string PublicId
  string Token
  char ABBucket

# ответ
class ListGamesResponse [Serializable]  // Requests.Lobby\ListGamesResponse.cs
  List<AvailableGameInfo> Games
    class AvailableGameInfo [Serializable]  // Requests.Lobby\AvailableGameInfo.cs
      long Id
      string WorldName
      int MaxPlayers
      int CurrentPlayers
      string GameVersion
      int Ping
      bool HasPlayed
      bool HasPassword
      bool IsPvp
      bool IsAntiCheatEnabled
      bool IsOfficial
      string ModInfo
      string Region

```

### Lobby POST `client/transaction`

Класс: `ReportTransactionRequest` (`Requests.Lobby\ReportTransactionRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
struct ReportTransactionRequestDependency [Serializable]  // Requests.Lobby\ReportTransactionRequestDependency.cs
  string PublicId
  string Token

# ответ
class ReportTransactionResponse [Serializable]  // Requests.Lobby\ReportTransactionResponse.cs

```

### Lobby POST `gameserver/gameserverupdate`

Класс: `UpdateGameStateRequest` (`Requests.Lobby.Web.GameServer\UpdateGameStateRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
class UpdateGameStateRequestData [Serializable]  // Requests.Lobby.Web.GameServer\UpdateGameStateRequestData.cs
  string ServerId
  string Token
  long GameId
  string Region
  string RoomName
  int PlayerCount
  int Ping

```

### Lobby POST `gameserver/generateId`

Класс: `GenerateIdLobbyRequest` (`Requests.Lobby.Web.GameServer\GenerateIdLobbyRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
class GenerateIdRequestData [Serializable]  // Requests.Lobby.Web.GameServer\GenerateIdRequestData.cs

# ответ
class GenerateIdResponse [Serializable]  // Requests.Lobby.Web.GameServer\GenerateIdResponse.cs
  string ServerId

```

### Lobby POST `gameserver/getgameserversettings`

Класс: `GetGameServerSettingsRequest` (`Requests.Lobby.Web.GameServer\GetGameServerSettingsRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
class GetOfficialGameSettingsDependency [Serializable]  // Requests.Lobby.Web.GameServer\GetOfficialGameSettingsDependency.cs
  string Token

# ответ
class GameServerSettings [Serializable]  // GameServer\GameServerSettings.cs
  int MaxPlayers
  long GameId
  string GameGuid
  string WorldName
  GameHostType GameHostType
    enum GameHostType   // FrontEnd\GameHostType.cs
      { SinglePlayer, Multiplayer, OfflineSinglePlayer }
  bool PvP
  string PhotonRegionOverride
  string ServerPassword
  string AdminPassword

```

### Lobby POST `gameserver/offlineccu`

Класс: `UpdateOfflineCcuRequest` (`Requests.Lobby.Web.GameServer\UpdateOfflineCcuRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
class UpdateOfflineCcuRequestData [Serializable]  // Requests.Lobby.Web.GameServer\UpdateOfflineCcuRequestData.cs
  string ServerId
  bool Demo

```

### Lobby POST `gameserver/resume`

Класс: `ResumeGameRequest` (`Requests.Lobby.Web.GameServer\ResumeGameRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
class ResumeGameRequestData [Serializable]  // Requests.Lobby.Web.GameServer\ResumeGameRequestData.cs
  string GameServerId
  string Token
  string GameVersion
  long GameId
  string GameGuid
  int MaxPlayers
  string WorldName
  string ServerPassword
  GameHostType GameHostType
    enum GameHostType   // FrontEnd\GameHostType.cs
      { SinglePlayer, Multiplayer, OfflineSinglePlayer }
  bool IsPvp
  bool IsAntiCheatEnabled
  string ModInfo
  string Region

# ответ
class ResumeGameResponse [Serializable]  // Requests.Lobby.Web.GameServer\ResumeGameResponse.cs
  string RoomName
  int ABBucket
  bool IsOfficial

```

### Lobby POST `gameserver/setplayers`

Класс: `SetPlayersRequest` (`Requests.Lobby.Web.GameServer\SetPlayersRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
class SetPlayersRequestData [Serializable]  // Requests.Lobby.Web.GameServer\SetPlayersRequestData.cs
  string ServerId
  string Token
  int PlayerCount
  long GameId

```

### Lobby GET `status/devmsg`

Класс: `GetDevMessageDataRequest` (`Requests.Lobby\GetDevMessageDataRequest.cs`), база `BaseWebRequestAnswerOnComplete`.

```text
# тело запроса
?? string не найден
# ответ
class DevMessageResponse   // Requests.Lobby\DevMessageResponse.cs
  string message

```
