using System;
using System.IO;
using HarmonyLib;

namespace CardLife.Revival
{
    internal static class DataDir
    {
        public const string EnvName = "REVIVAL_DATADIR";
        public static string Override;
        public static bool Active => Override != null;

        public static void Init()
        {
            string dir = Environment.GetEnvironmentVariable(EnvName);
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], "-revival-datadir", StringComparison.OrdinalIgnoreCase))
                    dir = args[i + 1];
            if (string.IsNullOrEmpty(dir)) return;

            if (!Path.IsPathRooted(dir)) dir = Path.Combine(BepInEx.Paths.GameRootPath, dir);
            Override = Path.GetFullPath(dir).Replace('\\', '/');
            Directory.CreateDirectory(Override);
            Environment.SetEnvironmentVariable(EnvName, Override);
            Plugin.Log.LogInfo("Data directory override: " + Override);
        }

        public static void Apply(Harmony h)
        {
            if (!Active) return;
            var getter = AccessTools.PropertyGetter(typeof(UnityEngine.Application), nameof(UnityEngine.Application.persistentDataPath));
            h.Patch(getter, postfix: new HarmonyMethod(typeof(DataDir), nameof(PersistentDataPathPostfix)));
            Plugin.Log.LogInfo("persistentDataPath -> " + UnityEngine.Application.persistentDataPath);
        }

        private static void PersistentDataPathPostfix(ref string __result) => __result = Override;
    }
}
