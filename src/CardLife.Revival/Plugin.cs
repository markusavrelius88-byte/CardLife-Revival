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

        private Harmony _harmony;

        private void Awake()
        {
            Log = Logger;
            IsServer = string.Equals(Process.GetCurrentProcess().ProcessName, "CardlifeGameServer", StringComparison.OrdinalIgnoreCase);
            Log.LogInfo($"{Name} {Version} loaded in {(IsServer ? "SERVER" : "CLIENT")} process");

            BindConfig();

            if (!IsServer)
                DoorstopEnv.ClearForChildProcesses();

            if (InvariantCulture.Value)
                CultureFix.Apply();

            _harmony = new Harmony(Guid);
            Patches.ApplyAll(_harmony);

            if (!IsServer && ManageOfflineIdentity.Value)
                OfflineIdentity.Ensure();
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
        }
    }
}
