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
        public const string Version = "0.1.0";

        internal static ManualLogSource Log;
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

        // [Debug]
        internal static ConfigEntry<bool> DebugLog;

        private Harmony _harmony;

        private void Awake()
        {
            Log = Logger;
            IsServer = string.Equals(Process.GetCurrentProcess().ProcessName, "CardlifeGameServer", StringComparison.OrdinalIgnoreCase);
            Log.LogInfo($"{Name} {Version} loaded in {(IsServer ? "SERVER" : "CLIENT")} process");

            BindConfig();
            Diagnostics.Init(IsServer);

            if (!IsServer)
                DoorstopEnv.ClearForChildProcesses();

            if (InvariantCulture.Value)
                CultureFix.Apply();

            Lan.Init();

            _harmony = new Harmony(Guid);
            Patches.ApplyAll(_harmony);

            // Профиль второго клиента живёт только в памяти: общий файл data принадлежит хосту.
            if (!IsServer && ManageOfflineIdentity.Value && !Lan.HasProfile)
                OfflineIdentity.Ensure();
        }

        private void Update()
        {
            if (Lan.Enabled)
            {
                if (IsServer) WorldDataProxy.TickServer();
                else { LanClient.Tick(); WorldDataProxy.TickClient(); }
            }
            Diagnostics.Tick();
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

            DebugLog = Config.Bind("Debug", "DebugLog", false,
                "Писать BepInEx\\revival-<client|server>-<pid>.log без буферизации и раз в 5 с снимок персонажей.");
        }
    }
}
