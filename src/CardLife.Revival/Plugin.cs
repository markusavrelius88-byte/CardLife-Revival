using System;
using System.Diagnostics;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace CardLife.Revival
{
    /// <summary>
    /// Точка входа. Загружается BepInEx и в клиент (Cardlife.exe), и в сервер
    /// (CardlifeGameServer.exe): doorstop (winhttp.dll) лежит в общем корне игры.
    /// Каждая функция включается и выключается в BepInEx\config\cardlife.revival.cfg.
    /// </summary>
    [BepInPlugin(Guid, Name, Version)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Guid = "cardlife.revival";
        public const string Name = "CardLife Revival";
        public const string Version = "0.7.0";

        internal static ManualLogSource Log;
        internal static Plugin Instance;
        internal static bool IsServer;

        // [Offline]
        internal static ConfigEntry<bool> ForceOfflineMode;
        internal static ConfigEntry<bool> ManageOfflineIdentity;
        internal static ConfigEntry<string> PlayerId;
        internal static ConfigEntry<string> DisplayName;
        internal static ConfigEntry<int> UserFlagsValue;
        internal static ConfigEntry<int> PurchasesValue;

        // [Fixes]
        internal static ConfigEntry<bool> InvariantCulture;

        // [Privacy]
        internal static ConfigEntry<bool> DisableFtpTelemetry;
        internal static ConfigEntry<bool> DisableDeltaDna;
        internal static ConfigEntry<bool> DisableOfflineCcu;

        // [LAN]
        internal static ConfigEntry<bool> LanEnabled;
        internal static ConfigEntry<int> LanMaxPlayers;
        internal static ConfigEntry<int> LanPort;
        internal static ConfigEntry<string> LanJoinHost;
        internal static ConfigEntry<bool> LanRemoteWorldData;

        // [Graphics]
        internal static ConfigEntry<bool> FovFromSettings;
        internal static ConfigEntry<int> FieldOfView;
        internal static ConfigEntry<int> FrameRateLimit;
        internal static ConfigEntry<float> UiScale;
        internal static ConfigEntry<float> ShadowDistance;
        internal static ConfigEntry<float> LodBias;

        // [Saves]
        internal static ConfigEntry<bool> BackupEnabled;
        internal static ConfigEntry<int> BackupIntervalMinutes;
        internal static ConfigEntry<int> BackupKeep;
        internal static ConfigEntry<KeyboardShortcut> BackupHotkey;

        // [World]
        internal static ConfigEntry<bool> WorldSettingsEnabled;
        internal static ConfigEntry<KeyboardShortcut> WorldHotkey;
        internal static ConfigEntry<int> DayLengthMinutes;
        internal static ConfigEntry<int> NightLengthMinutes;
        internal static ConfigEntry<float> HungerRate;
        internal static ConfigEntry<float> CreatureDamage;
        internal static ConfigEntry<float> CreatureHealth;
        internal static ConfigEntry<float> PlayerDamage;
        internal static ConfigEntry<float> GatherSpeed;

        internal static ConfigEntry<FullscreenKind> FullscreenMode;
        internal static ConfigEntry<float> CraftSpeed;
        internal static ConfigEntry<int> StackSize;

        // [Enhanced]
        internal static ConfigEntry<bool> EnhancedEnabled;
        internal static ConfigEntry<GraphicsEnhance.AaMode> EnhancedAa;
        internal static ConfigEntry<float> TaaSharpness;
        internal static ConfigEntry<GraphicsEnhance.AoMode> EnhancedAo;
        internal static ConfigEntry<bool> EnhancedShadows;
        internal static ConfigEntry<bool> Anisotropic;
        internal static ConfigEntry<float> DrawDistanceScale;
        internal static ConfigEntry<bool> Reflections;
        internal static ConfigEntry<GraphicsEnhance.ColorPreset> Color;
        internal static ConfigEntry<float> BloomIntensity;
        internal static ConfigEntry<float> NightBrightness;

        internal static ConfigEntry<bool> ZoomEnabled;
        internal static ConfigEntry<KeyboardShortcut> ZoomHotkey;
        internal static ConfigEntry<float> ZoomFactor;
        internal static ConfigEntry<bool> DurabilityNumbers, DurabilityAbsolute, AutoContinue, DamageNumbers, KeepInventoryOnDeath, HudDeathMarker;

        // [HUD]
        internal static ConfigEntry<bool> HudEnabled;
        internal static ConfigEntry<KeyboardShortcut> HudHotkey;
        internal static ConfigEntry<bool> HudDayNight;
        internal static ConfigEntry<bool> HudCoordinates;
        internal static ConfigEntry<bool> HudHunger;
        internal static ConfigEntry<bool> HudClock;

        // [QoL]
        internal static ConfigEntry<KeyboardShortcut> ScreenshotHotkey;
        internal static ConfigEntry<int> ScreenshotSuperSize;
        internal static ConfigEntry<KeyboardShortcut> HideHudHotkey;
        internal static ConfigEntry<bool> ShowFps;
        internal static ConfigEntry<KeyboardShortcut> FpsHotkey;
        internal static ConfigEntry<bool> MuteWhenUnfocused;

        // [Console]
        internal static ConfigEntry<bool> ConsoleEnabled;
        internal static ConfigEntry<KeyboardShortcut> ConsoleHotkey;

        // [Debug]
        internal static ConfigEntry<bool> DebugLog;
        internal static ConfigEntry<bool> IgnoreUnfocusedInput;
        internal static ConfigEntry<bool> CreatureRemoveFix;
        internal static ConfigEntry<bool> ShapeDrawFix;
        internal static ConfigEntry<bool> DurabilitySyncFix;

        private Harmony _harmony;

        private void Awake()
        {
            Log = Logger;
            IsServer = string.Equals(Process.GetCurrentProcess().ProcessName, "CardlifeGameServer", StringComparison.OrdinalIgnoreCase);
            Log.LogInfo($"{Name} {Version} loaded in {(IsServer ? "SERVER" : "CLIENT")} process");

            Instance = this;
            BindConfig();
            // Ползунки окна настроек меняют значения каждый кадр: сохраняем файл только кнопкой.
            Config.SaveOnConfigSet = false;
            Config.Save();
            ConfigWatcher.Init();
            Diagnostics.Init(IsServer);
            WorldSettings.Init();
            Qol.Init();

            if (!IsServer)
                DoorstopEnv.ClearForChildProcesses();

            if (InvariantCulture.Value)
                CultureFix.Apply();

            Lan.Init();
            DataDir.Init();

            _harmony = new Harmony(Guid);
            try { DataDir.Apply(_harmony); }
            catch (Exception e) { Log.LogError("Data directory override failed: " + e); }
            Patches.ApplyAll(_harmony);

            // Профиль второго клиента живёт только в памяти: общий файл data принадлежит хосту.
            if (!IsServer && ManageOfflineIdentity.Value && !Lan.HasProfile)
                OfflineIdentity.Ensure();
            if (!IsServer) AutoTest.Init();
        }

        private void Update()
        {
            if (Lan.Enabled)
            {
                if (IsServer) { WorldDataProxy.TickServer(); DeathPoint.TickServer(); }
                else { LanClient.Tick(); WorldDataProxy.TickClient(); }
            }
            if (!IsServer)
            {
                Safe(TInput, 0); Safe(TGraphics, 1); Safe(TConsole, 2); Safe(TWorld, 3); Safe(TQol, 4); Safe(TEnhance, 11); Safe(THud, 12); Safe(TDurability, 15);
            }
            Safe(TConfig, 10);
            Safe(TBackups, 5);
            Safe(TDiag, 6);
        }

        private void LateUpdate()
        {
            if (!IsServer) { Safe(TConsoleLate, 7); Safe(TZoom, 14); }
        }

        private void OnApplicationQuit() => SaveBackups.OnQuit();

        private void OnGUI()
        {
            if (IsServer) return;
            Safe(GWorld, 8);
            Safe(GQol, 9);
            Safe(GHud, 13);
            Safe(GDamage, 16);
        }

        /// <summary>
        /// Исключение одной функции не должно останавливать остальные каждый кадр (раньше всё шло одним
        /// методом Update). Ошибка пишется в лог один раз на функцию, функция продолжает вызываться.
        /// </summary>
        private static readonly bool[] Failed = new bool[24];
        // Делегаты один раз: группа методов в вызове создаёт новый объект каждый кадр (C# 7.3).
        private static readonly Action TInput = InputFocus.Tick, TGraphics = GraphicsTweaks.Tick, TConsole = DevConsole.Tick,
            TWorld = WorldSettings.Tick, TQol = Qol.Tick, TBackups = SaveBackups.Tick, TDiag = Diagnostics.Tick,
            TConsoleLate = DevConsole.LateTick, TConfig = ConfigWatcher.Tick, TEnhance = GraphicsEnhance.Tick, THud = Hud.Tick, TDurability = CardLife.Revival.DurabilityNumbers.Tick, TZoom = GraphicsTweaks.LateTick, GHud = Hud.OnGUI, GDamage = CardLife.Revival.DamageNumbers.OnGUI, GWorld = WorldSettings.OnGUI, GQol = Qol.OnGUI;
        private static void Safe(Action tick, int slot)
        {
            try { tick(); }
            catch (Exception e)
            {
                if (Failed[slot]) return;
                Failed[slot] = true;
                Log.LogError($"{tick.Method.DeclaringType?.Name}.{tick.Method.Name} failed (further errors suppressed): {e}");
            }
        }

        private void BindConfig()
        {
            ForceOfflineMode = Config.Bind("Offline", "ForceOfflineMode", true,
                "Всегда включать офлайн-режим игры (как аргумент -offline). Онлайн-сервисы Freejam отключены.");
            ManageOfflineIdentity = Config.Bind("Offline", "ManageOfflineIdentity", true,
                "Создавать и поддерживать офлайн-файл учётной записи (%LocalLow%\\CardLife\\CardLife\\data).");
            PlayerId = Config.Bind("Offline", "PlayerId", "",
                "GUID игрока (publicId). Пусто: взять из существующего файла data или сгенерировать новый. " +
                "От него зависит имя сохранения OffLineDB_<PlayerId>.db.");
            DisplayName = Config.Bind("Offline", "DisplayName", "Player", "Имя игрока.");
            UserFlagsValue = Config.Bind("Offline", "UserFlags", 0,
                "Флаги игры (битовая маска): 1 = Dev (консоль, режим бога, dev-рецепты), 2 = GiveInv, 4 = NoDrop, 8 = DelStruct. 0 = обычный игрок.");
            PurchasesValue = Config.Bind("Offline", "Purchases", 2,
                "Покупки (как их кодировала игра): 2 = базовая игра; 3 = игра + наборы fdr/vgd (косметические рецепты).");

            InvariantCulture = Config.Bind("Fixes", "InvariantCulture", true,
                "Разбирать числа в JSON с точкой независимо от языка Windows (исправляет 'Cannot parse Age 1.0' на ru-RU и др.).");

            DisableFtpTelemetry = Config.Bind("Privacy", "DisableFtpTelemetry", true,
                "Не отправлять на FTP Freejam картинки крафта, время игры, отзывы и рисунки.");
            DisableDeltaDna = Config.Bind("Privacy", "DisableDeltaDna", true,
                "Отключить аналитику DeltaDNA.");
            DisableOfflineCcu = Config.Bind("Privacy", "DisableOfflineCcu", true,
                "Не слать gameserver/offlineccu на мёртвый сервер лобби раз в минуту.");

            LanEnabled = Config.Bind("LAN", "Enabled", true,
                "Кооператив по локальной сети поверх офлайн-сервера (UNet). Выключено: строго один игрок, как в оригинале.");
            LanMaxPlayers = Config.Bind("LAN", "MaxPlayers", 4,
                "Хост: максимум одновременных подключений к серверу (1–32).");
            LanPort = Config.Bind("LAN", "Port", 5055,
                "UDP-порт сервера (оригинал: 5055). Должен совпадать у хоста и гостей.");
            LanJoinHost = Config.Bind("LAN", "JoinHost", "",
                "Гость: IP-адрес хоста (можно host:port). Пусто: играть на своём сервере (одиночная игра / хост). " +
                "Аргумент командной строки -revival-join <host> важнее этого значения.");

            LanRemoteWorldData = Config.Bind("LAN", "RemoteWorldData", true,
                "Гость: изменённый ландшафт и постройки читать с сервера хоста по сети, а не из своей OffLineDB " +
                "(нужно, когда хост на другой машине). Выключено: как в оригинале, из локальной базы.");

            FovFromSettings = Config.Bind("Graphics", "FovFromSettings", true,
                "Применять ползунок «Поле зрения» из настроек игры (в оригинале он ни на что не влиял). " +
                "Значение считается горизонтальным углом: 90 ≈ исходный вид при 16:9.");
            FieldOfView = Config.Bind("Graphics", "FieldOfView", 0,
                "Горизонтальное поле зрения в градусах (40–150), важнее ползунка. 0 = брать из ползунка.");
            FrameRateLimit = Config.Bind("Graphics", "FrameRateLimit", 0,
                "Точный лимит кадров (например 144 или 165), важнее выпадающего списка игры; при этом vSync " +
                "выключается (иначе Unity лимит не соблюдает). 0 = как в игре.");
            UiScale = Config.Bind("Graphics", "UiScale", 1.0f,
                "Масштаб интерфейса (0.5–3.0). 1.0 = как в оригинале. Больше 1 увеличивает только HUD (панель быстрого " +
                "доступа, полосы, компас, чат); меню и инвентарь не увеличиваются, иначе не помещаются в экран. Меньше 1 уменьшает всё.");
            ShadowDistance = Config.Bind("Graphics", "ShadowDistance", 0f,
                "Дальность теней в метрах, важнее пресета качества. 0 = как в игре.");
            LodBias = Config.Bind("Graphics", "LodBias", 0f,
                "LOD bias Unity: больше = детальнее вдали (например 2.0). 0 = как в игре.");

            BackupEnabled = Config.Bind("Saves", "BackupEnabled", true,
                "Снимки мира (OffLineDB) в %LocalLow%\\CardLife\\CardLife\\Backups: при запуске сервера, " +
                "по таймеру, при выходе и по клавише.");
            BackupIntervalMinutes = Config.Bind("Saves", "BackupIntervalMinutes", 15,
                "Автоснимок каждые N минут игры. 0 = только при запуске, выходе и по клавише.");
            BackupKeep = Config.Bind("Saves", "BackupKeep", 20,
                "Сколько последних снимков хранить для каждого мира (старые удаляются).");
            BackupHotkey = Config.Bind("Saves", "BackupHotkey", new KeyboardShortcut(UnityEngine.KeyCode.F9),
                "Клавиша ручного снимка (у хоста / в одиночной игре).");

            WorldSettingsEnabled = Config.Bind("World", "Enabled", true,
                "Генерировать мод Mods\\RevivalWorld из значений ниже (при запуске игры и кнопкой в окне). " +
                "Мод нужно выбрать в игре при создании или запуске мира.");
            WorldHotkey = Config.Bind("World", "Hotkey", new KeyboardShortcut(UnityEngine.KeyCode.F11),
                "Клавиша окна настроек мира.");
            DayLengthMinutes = Config.Bind("World", "DayLengthMinutes", 0, "Длина дня в минутах. 0 = как в игре (16).");
            NightLengthMinutes = Config.Bind("World", "NightLengthMinutes", 0, "Длина ночи в минутах. 0 = как в игре (8).");
            HungerRate = Config.Bind("World", "HungerRate", 1f, "Множитель расхода сытости (0 = голода нет).");
            CreatureDamage = Config.Bind("World", "CreatureDamage", 1f, "Множитель урона существ.");
            CreatureHealth = Config.Bind("World", "CreatureHealth", 1f, "Множитель здоровья существ.");
            PlayerDamage = Config.Bind("World", "PlayerDamage", 1f, "Множитель урона оружия игрока.");
            GatherSpeed = Config.Bind("World", "GatherSpeed", 1f, "Множитель скорости добычи инструментами.");

            FullscreenMode = Config.Bind("Graphics", "FullscreenMode", FullscreenKind.Default,
                "Режим полного экрана: Default — как в игре; Borderless — окно без рамки на весь экран (быстрый Alt+Tab, " +
                "удобно для двух клиентов); Exclusive — эксклюзивный. Оконный режим, выбранный в игре, не меняется.");
            CraftSpeed = Config.Bind("World", "CraftSpeed", 1f,
                "Множитель скорости крафта на станках и улучшения (CraftTime в *Recipes.json и EnchantingRecipes.json).");
            StackSize = Config.Bind("World", "StackSize", 0,
                "Размер стопки ресурсов в единицах (InventoryResourceCountCap). 0 = как в игре (99); допустимо 99–9999. " +
                "Меньше 99 не разрешено: предметы сверх предела в сохранённых стопках могли бы потеряться.");

            EnhancedEnabled = Config.Bind("Enhanced", "Enabled", true,
                "Улучшенная графика поверх пресета игры (Post Processing v2 и настройки Unity). Выключено — как в оригинале.");
            EnhancedAa = Config.Bind("Enhanced", "Antialiasing", GraphicsEnhance.AaMode.SMAA,
                "Сглаживание: Game — как в пресете (FXAA), FXAA, SMAA — чётче FXAA, TAA — лучше всего убирает лесенки на листве, но слегка мылит.");
            TaaSharpness = Config.Bind("Enhanced", "TaaSharpness", 0.5f, "Резкость TAA (0–1).");
            EnhancedAo = Config.Bind("Enhanced", "AmbientOcclusion", GraphicsEnhance.AoMode.High,
                "Затенение (SSAO) там, где его включает пресет игры: Game — как в игре, Off — выключить, High/Ultra — Multi-scale Volumetric Obscurance.");
            EnhancedShadows = Config.Bind("Enhanced", "HighQualityShadows", true, "Тени: разрешение VeryHigh и 4 каскада (меньше «лесенки» и мерцания).");
            Anisotropic = Config.Bind("Enhanced", "AnisotropicFiltering", true, "Анизотропная фильтрация 16× — чёткие текстуры земли под углом.");
            DrawDistanceScale = Config.Bind("Enhanced", "DrawDistanceScale", 1.5f,
                "Множитель дальности прорисовки объектов (деревья, постройки, существа) от пресета игры, 0.5–4. Ландшафт не меняется.");
            Reflections = Config.Bind("Enhanced", "ScreenSpaceReflections", false, "Отражения в экранном пространстве (SSR). Заметно на воде; дорого.");
            Color = Config.Bind("Enhanced", "ColorPreset", GraphicsEnhance.ColorPreset.Game,
                "Цветокоррекция поверх игры: Game, Vivid (сочнее), Warm (теплее), Cinematic (контраст и тонмаппинг ACES).");
            BloomIntensity = Config.Bind("Enhanced", "BloomIntensity", 1f, "Множитель свечения (bloom), 0–3.");
            NightBrightness = Config.Bind("Enhanced", "NightBrightness", 0f, "Ночью светлее на столько ступеней экспозиции (0–2, 0 = как в игре). Плавно включается с закатом и выключается с рассветом.");

            HudEnabled = Config.Bind("HUD", "Enabled", true, "Информационная панель в правом верхнем углу (только в мире, скрывается при открытых окнах).");
            HudHotkey = Config.Bind("HUD", "Hotkey", new KeyboardShortcut(UnityEngine.KeyCode.F6), "Показать/скрыть панель.");
            HudDayNight = Config.Bind("HUD", "DayNight", true, "День или ночь и сколько минут осталось до смены.");
            HudCoordinates = Config.Bind("HUD", "Coordinates", true, "Координаты и направление взгляда.");
            HudHunger = Config.Bind("HUD", "Hunger", true, "Сытость числом (у здоровья и выносливости число есть в игре).");
            HudClock = Config.Bind("HUD", "Clock", false, "Реальное время.");
            HudDeathMarker = Config.Bind("HUD", "DeathMarker", true, "После смерти — расстояние и направление до ящика с вещами (исчезает, когда вы вернётесь к ящику).");
            DamageNumbers = Config.Bind("QoL", "DamageNumbers", true, "Всплывающие числа урона над существами.");
            KeepInventoryOnDeath = Config.Bind("World", "KeepInventoryOnDeath", false, "Не выбрасывать вещи в ящик при смерти — инвентарь и надетое остаются у игрока. Действует по настройке хоста (сервера).");

            ZoomEnabled = Config.Bind("QoL", "Zoom", true, "Приближение, пока зажата клавиша (как в OptiFine).");
            ZoomHotkey = Config.Bind("QoL", "ZoomHotkey", new KeyboardShortcut(UnityEngine.KeyCode.Z),
                "Клавиша приближения. Если Z занята в ваших настройках управления игры — поменяйте (например Mouse3 — боковая кнопка мыши).");
            ZoomFactor = Config.Bind("QoL", "ZoomFactor", 3f, "Во сколько раз приближать (1.5–8).");
            DurabilityNumbers = Config.Bind("QoL", "DurabilityNumbers", true, "Прочность числом на ячейках инвентаря и панели быстрого доступа.");
            DurabilityAbsolute = Config.Bind("QoL", "DurabilityAbsolute", false, "Показывать прочность как «осталось/всего» вместо процентов.");
            AutoContinue = Config.Bind("QoL", "AutoContinue", false, "Сразу продолжать последний мир при запуске (как кнопка «Продолжить»). Shift при появлении меню — отмена. То же — аргумент -revival-continue.");

            ScreenshotHotkey = Config.Bind("QoL", "ScreenshotHotkey", new KeyboardShortcut(UnityEngine.KeyCode.F12),
                "Снимок экрана в папку Screenshots в корне игры.");
            ScreenshotSuperSize = Config.Bind("QoL", "ScreenshotSuperSize", 1,
                "Увеличение разрешения снимка (1–4). 2 = вдвое больше экрана.");
            HideHudHotkey = Config.Bind("QoL", "HideHudHotkey", new KeyboardShortcut(UnityEngine.KeyCode.F8),
                "Скрыть весь интерфейс (для скриншотов); повторное нажатие возвращает. Пока интерфейс скрыт, меню тоже не видно.");
            ShowFps = Config.Bind("QoL", "ShowFps", false, "Показывать счётчик кадров в правом верхнем углу.");
            FpsHotkey = Config.Bind("QoL", "FpsHotkey", new KeyboardShortcut(UnityEngine.KeyCode.F7), "Клавиша счётчика кадров.");
            MuteWhenUnfocused = Config.Bind("QoL", "MuteWhenUnfocused", true,
                "Выключать звук, пока окно игры не активно (громкость возвращается при возврате в игру).");

            ConsoleEnabled = Config.Bind("Console", "Enabled", true,
                "Открывать отладочную панель разработчиков (SRDebugger) по клавише. Вкладка Options: режим бога, " +
                "выдача ресурсов и предметов, перезагрузка данных. Сервер разрешает режим бога только с флагом " +
                "Dev, выдачу — с Dev или GiveInv: см. [Offline] UserFlags.");
            ConsoleHotkey = Config.Bind("Console", "Hotkey", new KeyboardShortcut(UnityEngine.KeyCode.F10),
                "Клавиша панели разработчиков.");

            IgnoreUnfocusedInput = Config.Bind("Fixes", "IgnoreUnfocusedInput", true,
                "Не принимать клавиатуру и мышь, пока окно игры не активно (в оригинале Rewired читает их и после Alt+Tab; " +
                "два клиента на одном ПК двигались вместе).");
            CreatureRemoveFix = Config.Bind("Fixes", "CreatureRemoveFix", true,
                "Не падать в CreatureAudioEngine.Remove (нет данных существа) и AIClientSpawningEngine.Remove (объект уже уничтожен) — " +
                "при выходе из мира и отключении гостя (ошибки оригинала прерывали удаление сущностей Svelto).");
            ShapeDrawFix = Config.Bind("Fixes", "ShapeDrawFix", true,
                "Не падать в инструменте рисования формы (крафт), если нарисованная фигура слишком мала (NRE в " +
                "GuiCraftingToolDrawingSpaceView.TryBuildShape — ошибка оригинала).");
            DurabilitySyncFix = Config.Bind("Fixes", "DurabilitySyncFix", true,
                "Создавать запись прочности предмета на клиенте по обновлению с сервера, если сообщение о новом предмете " +
                "потерялось (в оригинале полоса прочности таких инструментов не менялась, в логе «no durabilityNode on client»).");
            DebugLog = Config.Bind("Debug", "DebugLog", false,
                "Писать BepInEx\\revival-<client|server>-<pid>.log без буферизации и раз в 5 с снимок персонажей.");
        }
    }
}
