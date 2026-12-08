using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace CardLife.Revival
{
    /// <summary>
    /// Harmony-патчи. Цели находятся по имени: многие классы игры internal.
    /// Если цель не найдена (другая версия игры), патч пропускается с ошибкой в логе.
    /// </summary>
    internal static class Patches
    {
        public static void ApplyAll(Harmony h)
        {
            try { GraphicsTweaks.Apply(h); }
            catch (Exception e) { Plugin.Log.LogError("GraphicsTweaks: " + e); }
            try { Hud.Apply(h); }
            catch (Exception e) { Plugin.Log.LogError("Hud: " + e); }
            try { GraphicsEnhance.Apply(h); }
            catch (Exception e) { Plugin.Log.LogError("GraphicsEnhance: " + e); }
            try { SaveBackups.Apply(h); }
            catch (Exception e) { Plugin.Log.LogError("SaveBackups: " + e); }
            if (!Plugin.IsServer)
            {
                try { DevConsole.Apply(h); }
                catch (Exception e) { Plugin.Log.LogError("DevConsole: " + e); }
            }
            if (!Plugin.IsServer) { try { CardLife.Revival.DurabilityNumbers.Apply(h); } catch (Exception e) { Plugin.Log.LogError("DurabilityNumbers: " + e); } }
            if (!Plugin.IsServer) { try { CardLife.Revival.DamageNumbers.Apply(h); } catch (Exception e) { Plugin.Log.LogError("DamageNumbers: " + e); } }
            try { DeathPoint.Apply(h); } catch (Exception e) { Plugin.Log.LogError("DeathPoint: " + e); }
            try { BugFixes.Apply(h); }
            catch (Exception e) { Plugin.Log.LogError("BugFixes: " + e); }
            try { Diagnostics.ApplyPatches(h); }
            catch (Exception e) { Plugin.Log.LogError("Diagnostics: " + e); }

            if (Plugin.ForceOfflineMode.Value)
                Prefix(h, "Game.Utilities.Account.AccountUtility", "IsOffLineModeEnabled", nameof(ReturnTrue));

            if (Plugin.DisableFtpTelemetry.Value)
            {
                foreach (var t in new[] { "SendCraftRequest", "SendPlaytimeRequest", "SendFeedbackRequest", "SendCardygonDataRequest" })
                    Prefix(h, "Requests.Local." + t, "Upload", nameof(Skip));
            }

            if (Plugin.DisableDeltaDna.Value)
            {
                var type = AccessTools.TypeByName("Framework.Analytics.DeltaDNAAnalyticsEvent");
                if (type == null) Plugin.Log.LogError("DeltaDNAAnalyticsEvent not found");
                else
                {
                    var methods = type.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                        .Where(m => m.ReturnType == typeof(void) && !m.IsSpecialName && !m.IsGenericMethodDefinition);
                    int n = 0;
                    foreach (var m in methods) { Patch(h, m, nameof(Skip)); n++; }
                    Plugin.Log.LogInfo($"DeltaDNA: {n} methods disabled");
                }
            }

            if (Plugin.DisableOfflineCcu.Value)
            {
                var m = AccessTools.Method("Game.Offline.ReportOfflineCCUEngine:CCUReporter");
                if (m == null) Plugin.Log.LogError("ReportOfflineCCUEngine.CCUReporter not found");
                else h.Patch(m, postfix: new HarmonyMethod(typeof(Patches), nameof(EmptyEnumeratorPostfix)));
            }

            if (Lan.Enabled)
            {
                LanClient.ApplyShared(h);
                if (Plugin.IsServer) LanServer.Apply(h);
                else LanClient.Apply(h);
            }
        }

        private static void Prefix(Harmony h, string typeName, string method, string prefixName)
            => Prefix(h, typeName, method, typeof(Patches), prefixName);

        internal static void Prefix(Harmony h, string typeName, string method, Type patchType, string patchName)
            => PatchByName(h, typeName, method, patchType, patchName, postfix: false);

        internal static void Postfix(Harmony h, string typeName, string method, Type patchType, string patchName)
            => PatchByName(h, typeName, method, patchType, patchName, postfix: true);

        private static void PatchByName(Harmony h, string typeName, string method, Type patchType, string patchName, bool postfix)
        {
            var type = AccessTools.TypeByName(typeName);
            var target = type == null ? null : AccessTools.Method(type, method);
            if (target == null)
            {
                Plugin.Log.LogError($"Patch target not found: {typeName}.{method}");
                return;
            }
            try
            {
                var hm = new HarmonyMethod(patchType, patchName);
                if (postfix) h.Patch(target, postfix: hm);
                else h.Patch(target, prefix: hm);
                Plugin.Log.LogDebug($"Patched {typeName}.{method} with {patchType.Name}.{patchName}");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"Failed to patch {typeName}.{method}: {e}");
            }
        }

        private static void Patch(Harmony h, MethodBase target, string prefixName)
        {
            try
            {
                h.Patch(target, prefix: new HarmonyMethod(typeof(Patches), prefixName));
                Plugin.Log.LogDebug($"Patched {target.DeclaringType?.FullName}.{target.Name} with {prefixName}");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"Failed to patch {target.DeclaringType?.FullName}.{target.Name}: {e}");
            }
        }

        // --- тела патчей ---

        /// <summary>Пропустить оригинальный метод (void).</summary>
        private static bool Skip() => false;

        /// <summary>Подменить результат bool-метода на true.</summary>
        private static bool ReturnTrue(ref bool __result)
        {
            __result = true;
            return false;
        }

        private static void EmptyEnumeratorPostfix(ref IEnumerator __result) => __result = Empty();

        private static IEnumerator Empty()
        {
            yield break;
        }
    }
}
