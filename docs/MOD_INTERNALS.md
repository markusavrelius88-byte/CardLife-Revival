# CardLife Revival: как устроен мод

Документ для тех, кто хочет понять код плагина `src/CardLife.Revival` и установщика `src/CardLife.Installer`.
В исходниках ветки `main` комментариев нет: все пояснения собраны здесь.
**Та же версия кода с подробными комментариями к каждому классу и методу лежит в ветке
[`annotated-source`](../../tree/annotated-source).** Её можно читать вместе с этим документом.

Ниже названия вида `Namespace.Class.Method` — это классы и методы игры (`Cardlife_Data\Managed\Assembly-CSharp.dll`),
которые патчит мод. Они найдены декомпиляцией (ILSpy). Код игры в репозиторий не входит.

---

## 1. Как мод попадает в игру

```
Cardlife.exe ─► winhttp.dll (Unity Doorstop, часть BepInEx) ─► BepInEx 5 ─► BepInEx\plugins\CardLife.Revival\CardLife.Revival.dll
                                                                             └─► Harmony-патчи методов игры в памяти
```

* Файлы игры на диске **не меняются** (кроме двух конфигов log4net, см. §3.2). Все изменения делаются в памяти
  через [HarmonyX](https://github.com/BepInEx/HarmonyX): префикс выполняется до метода игры и может его
  пропустить, постфикс выполняется после, финализатор перехватывает исключения.
* Игра запускает выделенный сервер `CardlifeGameServer.exe` как дочерний процесс, даже в одиночной игре.
  Плагин загружается **и в клиент, и в сервер** (`Plugin.IsServer`). Часть модулей работает только на одной стороне.
* Цели патчей ищутся по имени (`AccessTools.TypeByName`/`Method`): многие классы игры `internal`.
  Если цель не найдена (другая версия игры), этот патч пропускается с ошибкой в логе, остальные работают.

## 2. Точка входа: `Plugin.cs`

`[BepInPlugin("cardlife.revival", "CardLife Revival", "0.6.0")]`.

| Метод | Что делает |
|---|---|
| `Awake` | Читает конфиг `BepInEx\config\cardlife.revival.cfg` (`BindConfig`), запускает наблюдение за файлом, инициализирует модули, ставит все Harmony-патчи (`Patches.ApplyAll`), создаёт офлайн-личность. |
| `Update` | Вызывает тики модулей. Каждый тик обёрнут в `Safe(action, slot)`: исключение в одном модуле пишется в лог один раз и не ломает остальные. |
| `LateUpdate` | Курсор для консоли, приближение (после того, как камера игры уже выставлена). |
| `OnGUI` | Окно настроек F11, панель HUD, счётчик FPS (IMGUI). |

Слоты `Safe()`: 0 ввод, 1 графика, 2 консоль, 3 мир, 4 QoL, 5 бэкапы, 6 диагностика, 7 консоль (Late),
8–9 окна, 10 конфиг, 11 улучшенная графика, 12–13 HUD, 14 приближение.

Разделы конфига: `[Offline]`, `[Fixes]`, `[Privacy]`, `[LAN]`, `[Graphics]`, `[Enhanced]`, `[HUD]`, `[QoL]`, `[Saves]`,
`[World]`, `[Console]`, `[Debug]`. Полный список ключей и описания есть в самом cfg-файле, он создаётся при первом запуске.

## 3. Возвращение игры без серверов Freejam

### 3.1 `Patches.cs`: офлайн-режим и приватность
* `Game.Utilities.Account.AccountUtility.IsOffLineModeEnabled` → всегда `true`. Игра идёт по своей штатной
  офлайн-ветке: авторизация из файла, миры в SQLite, сеть UNet вместо Photon. Аргумент `-offline` не нужен.
* `[Privacy]`: пропускаются отправка аналитики (`Framework.Analytics.DeltaDNAAnalyticsEvent`), отчёт
  о «живых» игроках (`Game.Offline.ReportOfflineCCUEngine.CCUReporter`) и выгрузки `Requests.Local.*.Upload`.
  Серверов уже нет, и без этого игра тратит время на тайм-ауты.
* Общие помощники `Prefix`/`Postfix`/`Finalizer`, тела `Skip` (пропустить void-метод) и `ReturnTrue`.

### 3.2 Логи
Оригинальные `Log4NetClient.config`/`Log4NetServer.config` отправляли логи по UDP на `logs.freejamgames.com`.
Установщик заменяет их конфигами, которые пишут в папку `Logs\` игры. Оригиналы сохраняются как `*.config.orig`
и возвращаются при удалении.

### 3.3 `OfflineIdentity.cs`: файл учётной записи
Офлайн-режиму нужен файл `%LocalLow%\CardLife\CardLife\data`. Раньше он создавался только после онлайн-входа
(`Requests.Client.ValidatePlayerRequestSteamClient`), поэтому без серверов игра писала «Offline User Verification Failed».
Мод создаёт этот файл **штатным кодом игры** `OfflineSinglePlayer.OfflineDataStore`: формат, шифр
(RijndaelManaged) и ключ (`SystemInfo.deviceUniqueIdentifier` этого ПК) те же. Если файл уже есть (вы когда-то
входили онлайн), его `publicId` сохраняется, и старые миры `OffLineDB_<publicId>.db` остаются доступны.
Имя игрока и флаги учётной записи берутся из `[Offline]` (`UserFlags` открывает консоль разработчиков, см. §6.3).

### 3.4 `CultureFix.cs`
Игра разбирает числа из JSON через `float.Parse` с текущей культурой (`Game.DataLoader.RecipeData.PostInjectionProcessing`
и др.). На русской Windows строка `"1.0"` не разбиралась: отсюда ошибки рецептов, возраста и SQL. Для форматирования
чисел ставится инвариантная культура, язык интерфейса не меняется.

### 3.5 `DoorstopEnv.cs`
Doorstop ставит в окружение `DOORSTOP_INITIALIZED`. Дочерний сервер наследовал эту переменную и не загружал BepInEx.
Клиент очищает переменные `DOORSTOP_*`, и плагин работает в сервере тоже.

### 3.6 `TerrainGuard.cs`
Защита от вылета в нативной `voxelfarm.dll` (`cell_ray_test`). `Game.Env.TerrainCollisionChecker` пускает лучи
по ландшафту раньше, чем `VoxelFarm.Client.TerrainModelClient.Initialise` его загрузит. Флаг `Ready` выставляется
постфиксом `Initialise` и сбрасывается в `Shutdown`; до этого лучи пропускаются.

### 3.7 `InputFocus.cs`
Rewired читает Raw Input и в свёрнутом окне: после Alt+Tab персонаж реагировал на нажатия в другой программе.
Пока окно не в фокусе, контроллеры клавиатуры и мыши отключены (`[Fixes] IgnoreUnfocusedInput`).

### 3.8 `DataDir.cs`
Аргумент `-revival-datadir <папка>` (или переменная `REVIVAL_DATADIR`) подменяет `Application.persistentDataPath`.
Все миры, учётная запись и бэкапы уходят в другую папку. Нужен для тестов и второго клиента на одном ПК.
Сервер наследует переменную от клиента.

## 4. Кооператив по сети (LAN)

Офлайн-транспорт игры (UNet) рассчитан на одного игрока. Подробный разбор есть в `docs/ARCHITECTURE.md §4` и `docs/NOTES.md`.

| Файл | Что исправляет |
|---|---|
| `Lan.cs` | Настройки: `[LAN]` и аргументы `-revival-join <хост[:порт]>`, `-revival-profile <имя>`. Номер своего UNet-сообщения OwnerMap. Стабильный GUID из имени профиля. |
| `LanServer.cs` | В `CardlifeGameServer.exe`: 1) `ServerConnectionUNet.StartServer`: больше одного подключения, порт 5055; 2) `NetworkServerEventListenerUNet.OnMessageReceived`: отправитель — игрок своего соединения, а не всегда 0; 3) `NetworkEventDispatcherServerUNet.RaiseEvent*`: адресная рассылка; 4–5) `PlayerConnectedCallbackUNet.OnSpawnPlayer`/`RemoteCharacterInstantiationUNet`: персонаж создаётся для нужного соединения, владельцы рассылаются сообщением OwnerMap; 6) `OfflineValidatePlayerRequestServer.Execute`: каждый гость получает свою личность. Объекты ушедшего игрока удаляются. |
| `LanClient.cs` | `ClientConnectionUNet.Connect`: адрес хоста вместо `localhost:5055`. `FrontEnd.StartGameServerCommand`: при присоединении свой сервер не запускается. Имя игрока передаётся в `SerializedUserInfo.securityToken` (в офлайне игра его не проверяет). «Свой/чужой» персонаж определяется по OwnerMap; с чужого снимается тег `LocalPlayer`. Профиль второго клиента: личность в памяти, файл `data` не трогается. |
| `CharacterOwnership.cs` | Префаб `PC_offline` содержит зашитые `isLocalPlayer = true`, `photonId = 1` (`OwnerLocalComponentImplementor`). Мод подставляет реальные значения каждому персонажу. |
| `WorldDataProxy.cs` | Офлайн-клиент сам читает ландшафт и постройки из своей базы (`Requests.Offline.Client.OfflineLoadTerrainInBoundingBoxRequest`, `OfflineLoadStructuresInCellRequest`). У гостя с другого ПК базы хоста нет, поэтому запрос уходит хосту: сообщение 1101 `id\|T\|…` или `id\|S\|…` (только числа), ответ 1102 приходит частями. Сервер выполняет тот же SELECT, а ответ разбирает оригинальный `OnComplete(IDataReader)`. |

## 5. Исправления ошибок: `BugFixes.cs`
Все исправления найдены по логам игры (`Logs\client.log`) и отключаются в `[Fixes]`.
* `CreatureRemoveFix`: финализаторы на `CreatureAudioEngine.Remove` (KeyNotFound) и
  `AIClientSpawningEngine.Remove(AIClientAgentNode)` (NRE) при удалении существ.
* `ShapeDrawFix`: финализатор `TryBuildShape`. NRE при рисовании формы превращается в «форма не построена».
* `DurabilitySyncFix`: `DurabilityGUIEngineClient.OnServerNotifyChange` падал, если у клиента ещё нет записи
  `DurabilityClientNode`. Запись создаётся только сообщением `DurabilityNewItem`, которое могло прийти раньше подписки (гипотеза).
  Если записи нет, мод создаёт её штатным `DurabilityEngineClient.OnServerNotifyNewItem` из тех же данных.

## 6. Удобства

### 6.1 `Qol.cs`
* Скриншот (F12, `[QoL] ScreenshotSuperSize`): `ScreenCapture` → `Screenshots\CardLife_<дата>.png`.
* Скрыть интерфейс (F8): выключает все `Canvas` игры и окна мода, повторное нажатие возвращает.
* Счётчик FPS (F7), заглушение звука в фоне (`AudioListener.volume`), режим окна `[Graphics] FullscreenMode`
  (Borderless/Exclusive).
* Самотест `-revival-selftest-qol`: снимки окна настроек и HUD для проверки без ручного управления.

### 6.1a `DurabilityNumbers.cs`: прочность числом (`[QoL] DurabilityNumbers`)
* Постфикс `Game.Durability.Client.DurabilityGUIEngineClient.SetBarAndColors(DurabilityClientNode, DragAndDropCellNode)`.
  Это то место, где игра считает долю прочности `durability.value / durabilityMax` для полосы. Мод берёт те же
  значения и пишет `87%` (или `130/150` при `DurabilityAbsolute`) в свой `Text` поверх ячейки (`DragAndDropCell`).
  Шрифт берётся у счётчика предметов `Counter`, размер — от высоты ячейки (170 единиц у панели быстрого доступа).
  Ниже 15 % текст становится красным.
* Видимость текста привязана к постфиксу сеттера `DragAndDropCell.durabilityCanvasActivator`: игра скрывает полосу,
  и число скрывается вместе с ней.
* **Исправление оригинала:** полосы на панели быстрого доступа игра обновляла только в
  `OnScreenWasOpened(_, GuiScreenId.InventoryScreen)` (открытие инвентаря) и при перетаскивании. Новый инструмент
  оставался без полосы. Мод захватывает экземпляр движка (постфикс конструктора) и раз в 2 с вызывает тот же метод.

### 6.1b Автопродолжение (`[QoL] AutoContinue`, `-revival-continue`, в `AutoTest.cs`)
Один раз за запуск ждёт в главном меню кнопку `ButtonNEW_Continue` (ищется по имени объекта, а не по тексту, чтобы
не зависеть от языка) и вызывает её `onClick`, как если бы игрок нажал «Продолжить». Если в момент появления меню зажат Shift,
автопродолжение отменяется. Если мира ещё нет, кнопки нет, и ничего не происходит.

### 6.1c `DamageNumbers.cs`: числа урона (`[QoL] DamageNumbers`)
Сервер при уроне по существу (`ObsoleteAIAgentDamageEngine`) рассылает `FaunaHealthUpdate` с `BarUpdate`
(`ownerId`, новое здоровье в `snapTarget`). Клиент принимает его в `Game.UI.WorldHealthBarEngine.OnHealthUpdate`.
Префикс считает урон как разницу с прошлым значением для этого существа (в первый раз берётся показанное значение
полосы `currentShowedAmount`), лечение не показывает. Число рисуется IMGUI в `worldPosition` полосы, всплывает и гаснет
за 1,2 с, смертельный удар выделен красным. Атакующего в сообщении нет, поэтому в кооперативе видны и чужие удары.
Отрисовка проверена автотестом (`dmgnum`); в настоящем бою — гипотеза: в песочнице автотест не подводит персонажа к существам.

### 6.1d `DeathPoint.cs`: смерть (`[HUD] DeathMarker`, `[World] KeepInventoryOnDeath`)
* Цепочка игры: клиент `CharacterDeathEngine.OnDeathStateChange` → `SendRespawnRequest` (позиция смерти уходит
  серверу) → сервер `ServerDeathDropCrateEngine.OnDeathPositionDetermined` переносит инвентарь и надетое (кроме душ)
  в ящик рядом.
* **Метка**: префикс `SendRespawnRequest` запоминает ту же позицию (из кэша HUD: к этому моменту тег персонажа уже
  `DEAD_PLAYER`, и `FindWithTag("LocalPlayer")` его не находит) и пишет её в `revival-deathpoint.txt` в папке данных
  игры. Панель HUD показывает «Вещи после смерти: N м ↗» (стрелка относительно взгляда). Метка снимается, когда игрок подходит ближе 4 м, но только после того, как он хоть раз отошёл дальше 8 м: сразу после смерти он стоит в этой же точке.
* **Сохранять вещи**: префикс `OnDeathPositionDetermined` на сервере возвращает false, ящика нет. Метод вызывается и
  при входе в мир; оригинал там ничего не делает, пока игрок жив, так что пропуск безвреден. Действует по cfg хоста,
  сервер перечитывает его после «Сохранить» в F11.
* Тестовый хук: автотест `die` создаёт `BepInEx\revival-test-die`, сервер раз в секунду проверяет флаг и вызывает
  свой приватный `ServerCharacterHealthEngine.Die(узел, DeathState.diedPvE)`. Проверено: экран смерти, «ОЖИТЬ»,
  пустой хотбар по умолчанию и полный с `KeepInventoryOnDeath`, в том числе после переключения во время игры.

### 6.2 `Hud.cs`: панель в правом верхнем углу (F6)
* День/ночь: `Game.Env.VFX.SkyDomeTextures_Controler.animationAmount` (0–1, день < 0.5). Скорость хода
  измеряется по ходу игры (у дня и ночи разная длина), отсюда «До ночи M:SS».
* Координаты и направление по компасу: позиция и поворот персонажа с тегом `LocalPlayer`.
* Сытость: постфикс `Game.UI.FoodBarEngine.OnFoodPointsUpdate`, поле `BarUpdate.targetValue` (очки 0–100).
  У здоровья и выносливости число в игре уже есть.
* Часы реального времени (`[HUD] Clock`). Панель скрывается, когда открыт курсор (инвентарь, меню).

### 6.3 `DevConsole.cs`: консоль разработчиков (F10)
В игре остался SRDebugger с командами `DevTools.ConsoleInterface`: режим бога, выдача ресурсов, инструментов,
оружия, брони и верстаков, перезагрузка GameData. Кнопки вызова в релизе нет, мод открывает панель клавишей и
освобождает курсор, пока она открыта. `EventSystemCL.MockNotInFocus` пропускается, иначе UI не принимает клики.
Права проверяет сервер по флагам учётной записи: режим бога требует `Dev`, выдача — `Dev` или `GiveInv`
(`[Offline] UserFlags`). У гостей LAN флаги `None`.

### 6.4 `SaveBackups.cs`: бэкапы мира
Отдельной кнопки «сохранить» в игре нет: сервер сам пишет изменения в `OffLineDB_<id>.db`. Снимок делается так:
своё соединение SQLite → `BEGIN IMMEDIATE` (игра не может записать, но может читать) → копия файла → `ROLLBACK`.
`VACUUM INTO` и `BackupDatabase` в версиях SQLite/Mono игры нет (проверено).
Когда: при старте сервера, каждые N минут, при выходе (делает клиент перед `Process.Kill` сервера:
`FrontEnd.GameServerProcess`), по клавише. Куда: `…\CardLife\Backups\<база>\<дата>[-метка].db`. Старые удаляются
по `[Saves]`.

### 6.5 `WorldSettings.cs`: окно настроек (F11)
Три вкладки:
* **Мир**: множители урона, голода, ресурсов, скорости крафта, размер стопки. Применить = сгенерировать мод
  `Mods\RevivalWorld` (файл-маркер `_generated_by_cardlife_revival.txt`). Мод правит JSON из `GameData\` регулярными
  выражениями и подключается штатной системой модов игры. Включается в списке модов при создании игры.
  Значения, которые проверяет сервер (`CraftTime` в `ContinuousServerCraftingEngine`, `InventoryResourceCountCap`),
  меняются именно в данных, а не в клиенте.
* **Графика**: всё из `[Graphics]` и `[Enhanced]`, действует сразу.
* **Интерфейс**: HUD, FPS, скриншоты, приближение, прочность и числа урона, метка смерти, автопродолжение.
* На вкладке «Мир» также «Сохранять вещи при смерти»: это не данные мода, а патч сервера, действует сразу после «Сохранить».
Сохранение записывает cfg (`ConfigWatcher.SaveOwn`).

### 6.6 `ConfigWatcher.cs`
FileSystemWatcher на cfg. Правка файла во время игры перечитывается через 0,5 с в основном потоке. Свою запись
мод игнорирует 1,5 с.

### 6.7 `Diagnostics.cs` (`[Debug]`)
Лог без буферизации `BepInEx\revival-<процесс>-<pid>.log`, снимки персонажей, события изменения ландшафта,
режим бога и сытость. Нужен для разбора ошибок, по умолчанию выключен.

## 7. Графика

### 7.1 `GraphicsTweaks.cs`
* Поле зрения (`[Graphics] FieldOfView` или из настроек игры), лимит FPS (`Application.targetFrameRate`),
  масштаб интерфейса (постфикс `CanvasScaler.OnEnable`: умножает `scaleFactor`/`referenceResolution`),
  дальность теней, LOD bias.
* Приближение (Z): в `LateUpdate` уменьшает `fieldOfView` камеры в `ZoomFactor` раз и плавно возвращает. Пока открыт курсор, не работает.

### 7.2 `GraphicsEnhance.cs` (`[Enhanced]`)
Игра использует Post Processing Stack v2 и deferred-рендер. Пресет качества
`Game.QualitySettings.CameraSettingsEngine.UpdateSettings` (из `GameData\QualityWorldSettings.json`) везде ставит FXAA
и тени до 100 м. Мод после каждого применения пресета (постфикс) и при смене `[Enhanced]`:
* сглаживание SMAA/TAA (`PostProcessLayer.antialiasingMode`);
* SSAO Multi-Scale Volumetric (`AmbientOcclusion`), качество High/Ultra;
* тени VeryHigh, 4 каскада, StableFit; анизотропия 16x;
* дальность прорисовки: `Camera.layerCullDistances` × `DrawDistanceScale`;
* отражения SSR (если в профиле их нет, добавляет `ScreenSpaceReflections`);
* цветовые пресеты Vivid, Warm, Cinematic (`ColorGrading`), сила bloom;
* яркость ночи `NightBrightness`: плавная добавка `postExposure`, пока `SkyDomeTextures_Controler.IsDay == false`.
Исходные значения игры запоминаются и возвращаются при `Enabled = false`.

## 8. Автотест: `AutoTest.cs`
`Cardlife.exe -revival-datadir Sandbox/test -revival-autotest <сценарий.txt>` выполняет сценарий построчно в корутине и
пишет `BepInEx\autotest.log`. Команды:

| Команда | Действие |
|---|---|
| `wait N` | пауза N секунд |
| `waitfor ТЕКСТ` | ждать кнопку с текстом (до 180 с) |
| `waitworld` | ждать персонажа `LocalPlayer` и готовый ландшафт (до 400 с) |
| `click ТЕКСТ` | нажать кнопку (`Button.onClick.Invoke`, точное совпадение важнее частичного, 5 попыток) |
| `dump` | список видимых кнопок с текстом |
| `shot ИМЯ` | скриншот `Screenshots\autotest_ИМЯ_*.png` |
| `set Раздел.Ключ значение` | изменить конфиг (как правка в окне F11) |
| `hud` | записать текст панели HUD в лог |
| `invoke ИМЯ` | метод панели разработчиков `SROptions.Current` (`GiveTools`, `GiveWeapons`…). Сервер требует `[Offline] UserFlags = 1` |
| `forcenight 0\|1` | считать, что сейчас ночь (проверка `NightBrightness` без ожидания заката) |
| `save` | записать cfg, как кнопка «Сохранить» (`set` сам файл не пишет) |
| `die` | убить своего персонажа через сервер (тестовый хук `DeathPoint`) |
| `deathmark DX DZ`, `dmgnum N [kill]` | метка смерти в DX/DZ м от игрока; число урона перед камерой |
| `zoom 0..1`, `hidehud`, `settings N\|close`, `log ТЕКСТ`, `quit` | — |

Сценарии лежат в `tools/autotest/`: `new-world.txt` (создать персонажа и мир), `world-graphics.txt` (переключение графики,
приближение, HUD), `qol-durability-night.txt` (выдать инструменты, прочность на панели, яркость ночи),
`death-damage.txt` (метка смерти, числа урона, настоящая смерть и возрождение).

## 9. Установщик: `src/CardLife.Installer`

WinForms, .NET Framework 4.7.2 (есть в Windows 10/11). Один exe, внутрь вшиты:
`BepInEx_win_x64_5.4.23.6.zip` (официальный релиз, SHA-256 проверяется при сборке), `CardLife.Revival.dll`, 2 конфига log4net.

| Файл | Роль |
|---|---|
| `SteamLocator.cs` | Ищет игру: реестр `HKCU\Software\Valve\Steam\SteamPath` (и HKLM) → `steamapps\libraryfolders.vdf` (все библиотеки) → `appmanifest_920690.acf` → `installdir`. |
| `Installer.cs` | Установка: BepInEx (только если его ещё нет; факт записывается в `BepInEx\plugins\CardLife.Revival\revival-install.txt`), плагин, конфиги log4net (+`.orig`), папка `Logs`, ярлык. Удаление — в обратном порядке. BepInEx удаляется, только если его ставил установщик и других плагинов нет. Сгенерированный `Mods\RevivalWorld` удаляется по файлу-маркеру. Проверяет, что игра не запущена и есть права на запись. |
| `SetupForm.cs` | Окно: путь (найден автоматически или «Обзор…»), статус (не установлен / версия / можно обновить), кнопки «Установить/Обновить», «Удалить», «Запустить игру» и «Запуск из Steam…». Последняя копирует параметр запуска `"<папка>\Cardlife.exe" %command%`: по «Играть» Steam запускает `launcher.exe -steam` (EAC, см. `appinfo.vdf`), а с этим параметром — сразу игру. Steam-конфиг установщик сам не правит. Если папка игры защищена от записи, предлагает перезапуск с правами администратора. |
| `Program.cs` | Без аргументов открывается окно. Тихий режим: `CardLife-Revival-Setup.exe /install [/path <папка>] [/log <файл>] [/noshortcut]`, `/uninstall`. Код возврата: 0 — успех. |

Сборка: `tools\New-Setup.ps1 -GamePath <папка игры>` (папка нужна только для компиляции и только читается) →
`dist\CardLife-Revival-Setup-<версия>.exe`. Скрипт проверяет, что ни одна сборка игры не попала внутрь exe.
