CardLife Revival — неофициальное восстановление CardLife: Cardboard Survival
==========================================================================

Серверы Freejam закрыты с января 2025 года, и без них игра не пускает даже в одиночный режим.
Этот архив возвращает одиночную игру, сохранения, моды и кооператив по локальной сети или VPN.

Файлов игры здесь нет. Нужна своя установленная CardLife версии 1.0.62.02 (Steam).

Установка
---------
1. Желательно сделать копию игры, чтобы Steam её не «чинил»:
     robocopy "C:\Program Files (x86)\Steam\steamapps\common\CardLife" "D:\Games\CardLife" /E
2. Запустите Install.cmd и введите путь к папке игры (или перетащите папку на Install.cmd).
   Нужен интернет один раз: скачивается BepInEx 5.4.23.6 с GitHub, хэш проверяется.
   Ставить прямо в папку Steam: powershell -ExecutionPolicy Bypass -File Install.ps1 -GamePath "<папка>" -AllowSteamFolder
3. Запускайте Cardlife.exe из этой папки. launcher.exe и Steam не нужны.

Кооператив
----------
- У всех игроков одна и та же версия игры и одинаковые моды.
- Хост просто входит в мир. В брандмауэре Windows разрешите входящий UDP 5055 для CardlifeGameServer.exe.
- Гость запускает:  Cardlife.exe -revival-join <IP хоста>   и нажимает «Продолжить» или «Играть».
  IP — адрес хоста в локальной сети или в Radmin VPN / ZeroTier / Hamachi.

Клавиши
-------
F9 — снимок сохранения, F10 — консоль разработчиков, F11 — настройки мира (день и ночь, голод, урон).
Остальное — в BepInEx\config\cardlife.revival.cfg (каждая функция отключается).

Сохранения
----------
%USERPROFILE%\AppData\LocalLow\CardLife\CardLife\OffLineDB_<id>.db, снимки — в папке Backups рядом.
Manager\CardLife.Manager.exe — окно для бэкапов, просмотра и правки инвентаря, переноса вещей между мирами
(нужен .NET 10 Desktop Runtime: https://dotnet.microsoft.com/download/dotnet/10.0). Игра при правке должна быть закрыта.

Удаление
--------
Удалите из папки игры: BepInEx, winhttp.dll, doorstop_config.ini, .doorstop_version, changelog.txt (от BepInEx)
и верните Log4NetClient.config.orig / Log4NetServer.config.orig под прежними именами.

Проект не связан с Freejam. Все права на игру принадлежат правообладателям.
