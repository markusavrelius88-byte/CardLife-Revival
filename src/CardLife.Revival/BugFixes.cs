using System;
using System.Collections.Generic;
using HarmonyLib;

namespace CardLife.Revival
{
    /// <summary>Исправления ошибок оригинала, найденных в логах (каждое отключается в [Fixes]).</summary>
    internal static class BugFixes
    {
        private static int _creatureRemoveSwallowed;

        public static void Apply(Harmony h)
        {
            if (Plugin.CreatureRemoveFix.Value)
            {
                // Game.Fauna.CreatureAudioEngine.Remove: отписки StopNotify идут до dataDB.GetValue<CreatureData>(creatureKey);
                // при неизвестном ключе GetValue бросает KeyNotFoundException внутри колбэка удаления Svelto
                // ("Code crashed inside Remove callback"). Гасим только это исключение — пропускается лишь остановка
                // звука блуждания у существа без данных.
                var m = AccessTools.Method("Game.Fauna.CreatureAudioEngine:Remove");
                if (m == null) Plugin.Log.LogError("CreatureAudioEngine.Remove not found");
                else h.Patch(m, finalizer: new HarmonyMethod(typeof(BugFixes), nameof(CreatureRemoveFinalizer)));
            }
        }

        private static Exception CreatureRemoveFinalizer(Exception __exception)
        {
            if (__exception is KeyNotFoundException)
            {
                if (_creatureRemoveSwallowed++ < 3)
                    Plugin.Log.LogInfo("CreatureAudioEngine.Remove: creature without data, audio stop skipped (original bug)");
                return null;
            }
            return __exception;
        }
    }
}
