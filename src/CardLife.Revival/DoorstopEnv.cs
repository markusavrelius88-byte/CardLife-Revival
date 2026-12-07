using System;
using System.Collections;
using System.Collections.Generic;

namespace CardLife.Revival
{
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
