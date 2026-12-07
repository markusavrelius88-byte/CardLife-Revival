using System;
using System.Collections;
using System.Collections.Generic;

namespace CardLife.Revival
{
    /// <summary>
    /// Unity Doorstop (winhttp.dll) после инициализации ставит в окружение процесса
    /// DOORSTOP_INITIALIZED и другие DOORSTOP_*. Клиент запускает CardlifeGameServer.exe
    /// (FrontEnd.StartGameServerCommand), и сервер наследует окружение: doorstop в нём видит
    /// DOORSTOP_INITIALIZED и не загружает BepInEx. Плагин не работает в сервере
    /// (наблюдалось: ошибки локали и SQL в serverOutputLog при отсутствии логов BepInEx).
    /// Очищаем переменные в клиенте: BepInEx уже загружен, а дочерний сервер пройдёт свою
    /// инициализацию doorstop.
    /// </summary>
    internal static class DoorstopEnv
    {
        public static void ClearForChildProcesses()
        {
            var cleared = new List<string>();
            foreach (DictionaryEntry e in Environment.GetEnvironmentVariables())
            {
                var key = (string)e.Key;
                if (key.StartsWith("DOORSTOP_", StringComparison.OrdinalIgnoreCase))
                {
                    Environment.SetEnvironmentVariable(key, null);
                    cleared.Add(key);
                }
            }
            Plugin.Log.LogInfo(cleared.Count == 0
                ? "Doorstop env: nothing to clear"
                : "Doorstop env cleared for child processes: " + string.Join(", ", cleared.ToArray()));
        }
    }
}
