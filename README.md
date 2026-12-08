<p align="center">
  <img src="docs/assets/banner.svg" alt="CardLife Revival" width="100%">
</p>

<p align="center">
  <a href="../../releases/latest"><img alt="Последний релиз" src="https://img.shields.io/github/v/release/markusavrelius88-byte/CardLife-Revival?label=%D1%80%D0%B5%D0%BB%D0%B8%D0%B7&color=b8874d&style=for-the-badge"></a>
  <a href="../../releases"><img alt="Загрузки" src="https://img.shields.io/github/downloads/markusavrelius88-byte/CardLife-Revival/total?label=%D0%B7%D0%B0%D0%B3%D1%80%D1%83%D0%B7%D0%BA%D0%B8&color=9c6f3b&style=for-the-badge"></a>
  <img alt="Windows" src="https://img.shields.io/badge/Windows-10%20%7C%2011-5a3a1a?style=for-the-badge&logo=windows&logoColor=white">
  <img alt="BepInEx 5" src="https://img.shields.io/badge/BepInEx-5.4.23-5a3a1a?style=for-the-badge">
  <img alt="CardLife 1.0.62.02" src="https://img.shields.io/badge/CardLife-1.0.62.02-5a3a1a?style=for-the-badge&logo=steam&logoColor=white">
  <a href="LICENSE"><img alt="MIT" src="https://img.shields.io/badge/license-MIT-5a3a1a?style=for-the-badge"></a>
</p>

<p align="center">
  <b><a href="../../releases/latest">⬇ Скачать установщик</a></b> ·
  <a href="#-установка">Установка</a> ·
  <a href="#-возможности">Возможности</a> ·
  <a href="#-кооператив">Кооператив</a> ·
  <a href="#-вопросы-и-проблемы">Проблемы</a> ·
  <a href="docs/MOD_INTERNALS.md">Как устроен мод</a>
</p>

---

**CardLife: Cardboard Survival** (Freejam, 2019) перестала запускаться в январе 2025 года. Freejam закрылась,
серверы отключили, и клиент перестал пускать даже в одиночную игру: он не проходил проверку пользователя.

**CardLife Revival** — неофициальный мод, который возвращает игру к жизни **без интернета и без серверов Freejam**,
а заодно исправляет ошибки оригинала и добавляет то, чего в нём не хватало.

<details>
<summary>🇬🇧 <b>English</b></summary>

**CardLife Revival** is an unofficial mod that makes **CardLife: Cardboard Survival** (Freejam, 2019) playable again
after Freejam shut down in January 2025 and the game stopped letting anyone in, even into single player.

- **Offline single player** without Freejam servers: character and world creation, saves, Continue.
- **LAN / VPN co-op** (Radmin VPN, ZeroTier, Hamachi) through the game's own dedicated server.
- **Bug fixes**: lost spawn points and saves on non-English Windows locales, broken field-of-view slider, input after Alt+Tab, hotbar durability bars.
- **Enhanced graphics**: SMAA/TAA, SSAO, high-resolution shadows, draw distance, SSR, color presets, night brightness.
- **QoL**: HUD (time to night, coordinates, hunger, where your items were dropped on death), durability numbers, damage numbers, zoom, screenshots, automatic world backups, in-game world settings (day length, hunger, damage, stack size, keep inventory on death).
- `Mods\` folder mods keep working. Game files are not modified; the installer removes everything cleanly.

**Install:** download `CardLife-Revival-Setup.exe` from [Releases](../../releases/latest), run it, click *Install*
(it finds the Steam copy of the game automatically), then start the game with the desktop shortcut. You need your
own copy of CardLife from Steam (AppID 920690, version 1.0.62.02). The in-game texts of the mod are in Russian for now.

</details>

> [!NOTE]
> Файлы игры здесь не распространяются. Нужна своя купленная **CardLife из Steam** (AppID 920690, последняя версия
> 1.0.62.02). Мод ничего не меняет в файлах игры и полностью удаляется тем же установщиком.

## ✨ Возможности

<table>
<tr>
<td width="50%" valign="top">

### 🎮 Игра снова работает
- одиночная игра: персонаж, мир, сохранения, «Продолжить»
- **кооператив** по локальной сети или VPN (Radmin VPN, ZeroTier, Hamachi)
- моды из папки `Mods\` работают как раньше
- автобэкапы мира с ротацией, снимок по **F9**

</td>
<td width="50%" valign="top">

### 🛠 Исправления оригинала
- русская Windows больше не теряет точки возрождения и сохранения
- рабочий ползунок «Поле зрения»
- после Alt+Tab игра не реагирует на клавиши
- полосы прочности на хотбаре видны сразу
- без падений при удалении существ и в рисовании формы

</td>
</tr>
<tr>
<td valign="top">

### 🌄 Графика
- **SMAA / TAA** вместо FXAA, качественный **SSAO**
- тени высокого разрешения, анизотропия 16×
- дальность прорисовки до ×4, отражения SSR
- цветовые пресеты, **яркость ночи**, окно без рамки
- точный лимит FPS, масштаб HUD

</td>
<td valign="top">

### 🧭 Удобство
- панель HUD: время до ночи, координаты, сытость
- **где остались вещи после смерти** — расстояние и стрелка
- **прочность числом** на ячейках, **числа урона**
- приближение (Z), скриншоты, скрытие интерфейса
- автопродолжение последнего мира

</td>
</tr>
<tr>
<td colspan="2" valign="top">

### 🌍 Настройки мира прямо в игре (F11)
Длина дня и ночи, голод, урон и здоровье существ, урон оружия, скорость добычи и крафта, размер стопки до 9999,
**сохранение вещей при смерти**. Всё меняется ползунками, без правки файлов.

</td>
</tr>
</table>

## 📦 Установка

1. Скачайте **`CardLife-Revival-Setup.exe`** со страницы [Releases](../../releases/latest).
2. Закройте игру и запустите установщик. Он сам найдёт CardLife в библиотеках Steam (или укажите папку через «Обзор…»).
3. Нажмите **«Установить»**. На рабочем столе появится ярлык **CardLife Revival**.
4. Откройте Steam и запускайте игру ярлыком.

> [!TIP]
> **Чтобы работала кнопка «Играть» в Steam**, нажмите в установщике **«Запуск из Steam…»** и вставьте скопированную
> строку в Steam → CardLife → Свойства → **Параметры запуска**. Без неё Steam запускает лаунчер античита
> EasyAntiCheat (`launcher.exe -steam`), который после закрытия Freejam может не работать.

**Обновление** — установщик новой версии → «Обновить» (настройки сохраняются).
**Удаление** — тот же установщик → «Удалить»: после него все файлы игры совпадают с оригиналом (проверено по SHA-256).

<details>
<summary><b>Что именно установщик кладёт в папку игры</b></summary>

| Что | Куда | Зачем |
|---|---|---|
| BepInEx 5.4.23.6 (официальный релиз, вшит в установщик) | `winhttp.dll`, `doorstop_config.ini`, `BepInEx\core\` | Загрузчик модов для Unity. Ставится, только если его ещё нет |
| Плагин | `BepInEx\plugins\CardLife.Revival\CardLife.Revival.dll` | Сам мод |
| Конфиги логов | `Log4NetClient.config`, `Log4NetServer.config` (оригиналы → `*.config.orig`) | Логи пишутся в `Logs\`, а не отправляются по UDP на мёртвый сервер Freejam |
| Ярлык | Рабочий стол → `Cardlife.exe` | Прямой запуск без EAC-лаунчера |

Файлы игры (`Cardlife.exe`, `Assembly-CSharp.dll`, `GameData` и т. д.) **не изменяются**. Сохранения
(`%USERPROFILE%\AppData\LocalLow\CardLife`) установщик не трогает.

- При удалении убираются плагин, ярлык и сгенерированный мод `Mods\RevivalWorld`, конфиги логов возвращаются из `.orig`.
  BepInEx удаляется, только если его ставил установщик и других модов BepInEx нет.
- Без окна (для скриптов): `CardLife-Revival-Setup.exe /install [/path "<папка игры>"] [/log файл.txt] [/noshortcut]`
  или `/uninstall`. Код возврата 0 — успех.
- Если Steam «проверит целостность файлов», он вернёт оригинальные конфиги логов. Мод продолжит работать; чтобы логи
  снова писались в `Logs\`, запустите установщик ещё раз.
- Windows SmartScreen может предупредить о неизвестном издателе: exe не подписан. «Подробнее» → «Выполнить в любом
  случае». Контрольная сумма SHA-256 указана в описании каждого релиза.

</details>

## ⌨ Клавиши

| Клавиша | Действие |
|:---:|---|
| **F11** | Окно настроек мода: «Мир», «Графика», «Интерфейс» |
| **F6** | Панель HUD |
| **Z** | Приближение (держать) |
| **F12** | Скриншот в папку `Screenshots\` игры |
| **F8** | Скрыть весь интерфейс |
| **F7** | Счётчик FPS |
| **F9** | Бэкап мира прямо сейчас |
| **F10** | Консоль разработчиков из игры (выдача предметов и режим бога — при `[Offline] UserFlags = 1`) |

Все клавиши и функции настраиваются в `BepInEx\config\cardlife.revival.cfg` (файл появляется после первого запуска).
Правки файла подхватываются без перезапуска игры, кроме разделов `[Fixes]`, `[Privacy]` и `[LAN]`.

<details>
<summary><b>Все разделы настроек</b></summary>

| Раздел | Что делает |
|---|---|
| `[Offline]` | Офлайн-режим без серверов Freejam: учётная запись создаётся локально. Имя игрока, `UserFlags` (1 = Dev: режим бога и выдача предметов в консоли) |
| `[Fixes]` | Числа с точкой при любой локали Windows (на русской Windows оригинал терял точки возрождения и часть сохранений). `IgnoreUnfocusedInput`: после Alt+Tab игра не реагирует на клавиатуру и мышь. `CreatureRemoveFix`, `ShapeDrawFix`: без исключений при удалении существ и в рисовании формы. `DurabilitySyncFix`: полоса прочности обновляется всегда |
| `[Privacy]` | Отключены телеметрия, аналитика DeltaDNA и пинги мёртвого лобби |
| `[LAN]` | Кооператив: порт, число игроков, адрес хоста, передача мира хоста гостю |
| `[Graphics]` | Рабочее «Поле зрения», точный лимит FPS, тени, LOD, масштаб HUD, `FullscreenMode = Borderless` |
| `[Enhanced]` | Графика поверх пресета игры на её же Post Processing v2: SMAA/TAA, SSAO, тени высокого разрешения с 4 каскадами, анизотропия 16×, дальность прорисовки, SSR, цветовые пресеты Vivid / Warm / Cinematic, свечение, яркость ночи |
| `[HUD]` | Панель F6: день/ночь и время до смены, координаты и направление, сытость, часы, метка «Вещи после смерти: 120 м ↗» |
| `[QoL]` | Скриншоты (в т. ч. в увеличенном разрешении), скрытие интерфейса, FPS, приближение, тишина в свёрнутой игре, прочность числом (`100%` или `осталось/всего`), числа урона, автопродолжение (`AutoContinue` или `-revival-continue`; Shift при появлении меню отменяет) |
| `[Saves]` | Автобэкапы мира: при запуске, каждые 15 минут, при выходе, по F9; хранятся 20 последних |
| `[World]` | Окно F11 «Мир»: создаёт мод `Mods\RevivalWorld` (отметьте его в списке модов при создании мира). `KeepInventoryOnDeath` — патч сервера: действует сразу после «Сохранить», в кооперативе по настройке хоста |
| `[Console]` | F10: панель разработчиков, оставшаяся в игре |
| `[Debug]` | Подробный лог для отчётов об ошибках |

Что проверено и как — в [docs/MOD_CHECKLIST.md](docs/MOD_CHECKLIST.md).

</details>

## 💾 Сохранения

Отдельной кнопки сохранения в игре нет: сервер записывает мир по ходу игры. Файлы лежат в
`%USERPROFILE%\AppData\LocalLow\CardLife\CardLife\`:

| Файл | Что это |
|---|---|
| `OffLineDB_<PlayerId>.db` | Мир (SQLite) |
| `user_<PlayerId>.db` | Список игр |
| `data` | Офлайн-учётная запись (зашифрована ключом этого ПК, создаётся модом) |
| `Backups\OffLineDB_<id>\*.db` | Бэкапы, которые делает мод |

**Восстановить бэкап:** закройте игру и скопируйте нужный `*.db` поверх `OffLineDB_<id>.db` — или воспользуйтесь
окном «Сохранения» (см. [Утилиты](#-утилиты)). Формат базы и перенос мира на другой ПК —
[docs/SAVE_FORMAT.md](docs/SAVE_FORMAT.md).

## 🤝 Кооператив

У всех игроков должна быть своя CardLife с модом одной версии и одинаковыми модами в `Mods\`.

| | Что сделать |
|---|---|
| **Хост** | Запустить игру и войти в мир. Разрешить в брандмауэре входящий **UDP 5055** для `CardlifeGameServer.exe` |
| **Гость** | Указать IP хоста в `[LAN] JoinHost` (или запустить `Cardlife.exe -revival-join <IP>`) и нажать «Продолжить» |

- IP хоста — адрес в локальной сети или в VPN-клиенте. Хост принимает до `[LAN] MaxPlayers` игроков (по умолчанию 4),
  прогресс гостей хранится в мире хоста.
- Когда хост выходит из мира, сервер закрывается, и гостю нужно выйти в главное меню.

<details>
<summary><b>Проверить кооператив на одном ПК</b></summary>

Два клиента, у каждого своя папка данных (`-revival-datadir`, путь от папки игры — основной мир не затрагивается):

```
Cardlife.exe -revival-datadir Sandbox/Host
Cardlife.exe -revival-datadir Sandbox/Guest -revival-join 127.0.0.1
```

</details>

## ⚙ Как это работает

```
Steam-версия CardLife                              этот репозиторий
─────────────────────                              ────────────────
Cardlife.exe ──► winhttp.dll (Doorstop) ──► BepInEx 5 ──► CardLife.Revival.dll
     │                                                     │  Harmony-патчи методов игры в памяти:
     │  запускает                                          │  • офлайн-режим всегда включён, учётная запись создаётся штатным кодом игры
     ▼                                                     │  • LAN: несколько игроков в UNet-транспорте, рассчитанном на одного
CardlifeGameServer.exe ──► тот же BepInEx и плагин ◄───────┘  • исправления, графика, HUD, окно F11, бэкапы
     │
     └─► SQLite: %LocalLow%\CardLife\CardLife\OffLineDB_<id>.db
```

1. **Почему игра не запускалась.** Офлайн-режим требовал файл учётной записи `data`, который создавался только после
   входа на сервер авторизации Freejam. Мод создаёт его тем же кодом игры (`OfflineSinglePlayer.OfflineDataStore`),
   в том же формате и с тем же шифрованием.
2. **Офлайн без `-offline`.** Патч `AccountUtility.IsOffLineModeEnabled → true`: игра идёт по своей штатной офлайн-ветке
   (миры в SQLite, сеть UNet вместо Photon).
3. **Сервер тоже с модом.** Клиент запускает `CardlifeGameServer.exe` дочерним процессом; мод очищает переменные
   Doorstop, чтобы BepInEx загрузился и в сервере. Так работают серверные исправления и кооператив.
4. **Патчи находятся по имени** (`AccessTools.TypeByName`). Если цели нет, этот патч пропускается, остальные работают.
   Каждая функция в `Update` изолирована: ошибка в одной не ломает другие.

Разбор каждого модуля — какие классы игры патчатся и почему — в **[docs/MOD_INTERNALS.md](docs/MOD_INTERNALS.md)**.
Архитектура игры — [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md), журнал находок и решений — [docs/NOTES.md](docs/NOTES.md).

## 🧰 Утилиты

**Окно «Сохранения»** (`src/CardLife.Manager`, .NET 10 Desktop Runtime): бэкапы, просмотр и правка инвентаря, перенос
вещей между мирами. Пока игра запущена, правка выключена; перед каждой правкой делается снимок `before-edit`.

```powershell
dotnet run --project src\CardLife.Manager
```

<details>
<summary><b>Консольные утилиты</b></summary>

```powershell
dotnet run --project src\CardLife.Tools -- backups | restore <N>          # бэкапы
dotnet run --project src\CardLife.Tools -- inventory                      # инвентарь игроков мира
dotnet run --project src\CardLife.Tools -- give "Деревянная кирка" 1      # выдать предмет (игра закрыта)
dotnet run --project src\CardLife.Tools -- transfer --from <OffLineDB_*.db> --from-player <PublicID>
dotnet run --project src\CardLife.Tools -- sql <база> "SELECT ..."        # только чтение
```

Опции: `--player <PublicID>`, `--game N`, `--datadir <папка>`. Слоты: 0–9 панель, 10–49 рюкзак. Предметы кладутся
только в свободные слоты.

</details>

## ❓ Вопросы и проблемы

<details>
<summary><b>Кнопка «Играть» в Steam не запускает игру</b></summary>

Steam запускает `launcher.exe -steam` (EasyAntiCheat), а не саму игру. Используйте ярлык «CardLife Revival» или
параметр запуска из установщика («Запуск из Steam…»).

</details>

<details>
<summary><b>Игра иногда вылетает в конце загрузки мира</b></summary>

Вылет внутри драйвера NVIDIA (`nvwgf2umx.dll`, в стеке `NVENCODEAPI` — аппаратный кодировщик видео). Мода в стеке нет,
без мода вылет тоже был. Предположительно игру в этот момент начинает записывать другая программа (клипы и оверлей
Discord, NVIDIA Instant Replay, OBS). Отключите запись и оверлеи для CardLife или запустите игру с
`-force-d3d11-singlethreaded`. Мир не повреждается: сервер пишет его по ходу игры, плюс есть бэкапы.

</details>

<details>
<summary><b>Гость не подключается к хосту</b></summary>

Проверьте, что на хосте разрешён входящий UDP 5055 для `CardlifeGameServer.exe`, что у обоих одна версия мода и
одинаковые моды в `Mods\`. Кооператив проверен на одном ПК (в том числе по адресу Radmin VPN); между двумя
физическими ПК пока не проверялся — если получилось или нет, напишите в [Issues](../../issues).

</details>

<details>
<summary><b>Прочее</b></summary>

- Ошибки в логе клиента при выходе из мира (`EnginesRoot.Dispose`) есть и в оригинале, они безвредны.
- Онлайн-функции Freejam (официальные серверы, чат Photon, покупки) недоступны навсегда.
- Первый клик после Alt+Tab только активирует окно: так работает `[Fixes] IgnoreUnfocusedInput`.

</details>

Нашли ошибку? Откройте [issue](../../issues/new/choose) и приложите `BepInEx\LogOutput.log` из папки игры.

## 👩‍💻 Для разработчиков

<details>
<summary><b>Ветки <code>main</code> и <code>annotated-source</code></b></summary>

| Ветка | Что там |
|---|---|
| **`main`** | Код плагина и установщика **без комментариев**: компактный, из него собирается релиз |
| **[`annotated-source`](../../tree/annotated-source)** | **Тот же код с подробными комментариями** к каждому классу и патчу: какой метод игры патчится, почему, как проверено |

Комментарии удаляются автоматически (Roslyn, `tools/Strip-Comments.ps1`), IL собранного плагина в обеих ветках
совпадает построчно (24 433 строки в 0.7.0, проверено `ilspycmd -il`).

</details>

<details>
<summary><b>Структура репозитория</b></summary>

| Путь | Что это |
|---|---|
| `src/CardLife.Revival` | **Плагин** BepInEx 5 (C#, net472, HarmonyX) |
| `src/CardLife.Installer` | **Установщик** `CardLife-Revival-Setup.exe` (WinForms, net472) |
| `src/GameFiles` | Конфиги log4net (логи в `Logs\`) |
| `src/CardLife.Core` | Библиотека .NET 10: игровые данные и моды, модели, чтение и запись сохранений |
| `src/CardLife.Manager` | Окно «Сохранения» (.NET 10) |
| `src/CardLife.Tools` | Консольные утилиты поверх Core |
| `tests/CardLife.Core.Tests` | Тесты, включая сверку с кодом установленной игры |
| `tools/New-Setup.ps1` | Сборка установщика |
| `tools/autotest/` | Сценарии автотеста в игре (`-revival-autotest`) |
| `tools/*.ps1` | Скрипты исследования: каталог HTTP-запросов, схема SQLite, экспорт ассетов |
| `docs/` | `MOD_INTERNALS.md`, `ARCHITECTURE.md`, `INVENTORY.md`, `SAVE_FORMAT.md`, `NOTES.md`, чек-листы |

</details>

<details>
<summary><b>Сборка из исходников</b></summary>

Нужны Windows 10/11, установленная CardLife (только для чтения: из неё берутся ссылки на сборки Unity и игры)
и [.NET SDK 10](https://dotnet.microsoft.com/download).

```powershell
git clone https://github.com/markusavrelius88-byte/CardLife-Revival.git
cd CardLife-Revival
.\tools\New-Setup.ps1 -GamePath "C:\Program Files (x86)\Steam\steamapps\common\CardLife"
# → dist\CardLife-Revival-Setup-<версия>.exe
```

Скрипт скачивает BepInEx 5.4.23.6 с github.com/BepInEx и сверяет SHA-256, собирает плагин и установщик и проверяет,
что ни одна сборка игры не попала внутрь exe. Папка игры при сборке не изменяется.

Для разработки удобнее отдельная копия игры с BepInEx:

```powershell
robocopy "<папка Steam>\steamapps\common\CardLife" game /E /MT:8
.\tools\Install-Revival.ps1 -GamePath game        # BepInEx + конфиги + плагин в game\BepInEx\plugins
dotnet build src\CardLife.Revival                 # пересборка с копированием в game\
```

Автотест в игре (отдельный мир в `game\Sandbox`, ваш мир не затрагивается):

```powershell
cd game
.\Cardlife.exe -revival-datadir Sandbox/autotest -revival-autotest ..\tools\autotest\new-world.txt
# результат: BepInEx\autotest.log и Screenshots\autotest_*.png
```

Остальное: `dotnet build CardLife.sln` (Core, Tools, Manager) и `dotnet test CardLife.sln`. Тесты ищут игру в `game\`
или в переменной `CARDLIFE_GAME`; без игры соответствующие проверки пропускаются.

</details>

## ⚖ Лицензия и правовое

Код этого репозитория распространяется по лицензии **[MIT](LICENSE)**: его можно свободно использовать, менять и
распространять, сохраняя уведомление об авторских правах. Лицензия относится только к коду проекта, а не к игре.

Проект не связан с Freejam и не одобрен ею. CardLife, её код и ресурсы принадлежат правообладателям и в репозиторий
**не входят**. Мод работает только с копией игры, купленной и установленной у пользователя.

Установщик содержит [BepInEx](https://github.com/BepInEx/BepInEx) 5.4.23.6 без изменений (LGPL-2.1; в составе HarmonyX
и MonoMod — MIT, Mono.Cecil — MIT). Подробности — [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
