using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using BepInEx;
using BepInEx.Logging;
using UnityEngine;
using UnityEngine.Networking;

namespace CardLife.Revival
{
    /// <summary>
    /// Отладка. BepInEx пишет LogOutput.log с буферизацией, и при двух клиентах на одной
    /// машине файлы перемешиваются (LogOutput.log, .1, .2). Слушатель пишет все сообщения
    /// BepInEx (включая перехваченную консоль игры) в BepInEx\revival-&lt;процесс&gt;-&lt;pid&gt;.log
    /// с немедленным сбросом. Плюс раз в 5 с снимок персонажей (позиция, владелец).
    /// </summary>
    internal sealed class FlushingLogListener : ILogListener
    {
        private readonly StreamWriter _writer;

        public FlushingLogListener(string role)
        {
            var path = Path.Combine(Paths.BepInExRootPath, $"revival-{role}-{Process.GetCurrentProcess().Id}.log");
            _writer = new StreamWriter(path, false, new UTF8Encoding(false)) { AutoFlush = true };
        }

        public void LogEvent(object sender, LogEventArgs e)
        {
            try { lock (_writer) _writer.WriteLine($"{DateTime.Now:HH:mm:ss.fff} [{e.Level,-7}:{e.Source.SourceName}] {e.Data}"); }
            catch (ObjectDisposedException) { }
        }

        public void Dispose() => _writer.Dispose();
    }

    internal static class Diagnostics
    {
        private static float _next;

        public static void Init(bool isServer)
        {
            if (!Plugin.DebugLog.Value) return;
            BepInEx.Logging.Logger.Listeners.Add(new FlushingLogListener(isServer ? "server" : "client"));
            Plugin.Log.LogInfo("Debug log enabled: " + string.Join(" ", Environment.GetCommandLineArgs()));
        }

        /// <summary>
        /// Клиент: живые изменения ландшафта приходят событием terrainStateComponent.onTerrainCellChangedInGame
        /// (сервер рассылает данные ячеек), применяет их VoxelFarm.Client.TerrainModificationEngineClient.UpdateTerrainCell.
        /// Пишем строку на каждое такое событие — доказательство, что гость видит раскопки хоста сразу.
        /// </summary>
        public static void ApplyPatches(HarmonyLib.Harmony h)
        {
            if (!Plugin.DebugLog.Value) return;
            if (Plugin.IsServer)
            {
                // Game.GodMode.GodModeServerEngine.GodModeRequested(int playerId, SerialisedBool requested): при флаге Dev
                // выставляет godModeComponent.godModeEnabled; ServerCharacterHealthEngine.CheckGodMode тогда отменяет урон.
                var god = HarmonyLib.AccessTools.Method("Game.GodMode.GodModeServerEngine:GodModeRequested");
                if (god != null) h.Patch(god, postfix: new HarmonyLib.HarmonyMethod(typeof(Diagnostics), nameof(GodModePostfix)));
                var setter = HarmonyLib.AccessTools.PropertySetter(HarmonyLib.AccessTools.TypeByName("Game.GodMode.GodModeComponentImplementor"), "godModeEnabled");
                if (setter != null) h.Patch(setter, postfix: new HarmonyLib.HarmonyMethod(typeof(Diagnostics), nameof(GodModeSetPostfix)));
                return;
            }
            var m = HarmonyLib.AccessTools.Method(HarmonyLib.AccessTools.TypeByName("VoxelFarm.Client.TerrainModificationEngineClient"), "UpdateTerrainCell");
            if (m != null) h.Patch(m, prefix: new HarmonyLib.HarmonyMethod(typeof(Diagnostics), nameof(TerrainCellPrefix)));
            // Сытость: Game.UI.FoodBarEngine.OnFoodPointsUpdate(int, Shared.Character.BarUpdate) — целевое значение полосы.
            var food = HarmonyLib.AccessTools.Method("Game.UI.FoodBarEngine:OnFoodPointsUpdate");
            if (food != null) h.Patch(food, prefix: new HarmonyLib.HarmonyMethod(typeof(Diagnostics), nameof(FoodPrefix)));
        }

        private static void GodModePostfix(object __instance, object[] __args)
        {
            try
            {
                int playerId = (int)__args[0];
                string requested = HarmonyLib.Traverse.Create(__args[1]).Property("value").GetValue()?.ToString()
                                   ?? __args[1]?.ToString();
                // Итоговое значение — из ServerGodModeNode игрока (EGID в старой группе, как в самом движке).
                object db = HarmonyLib.Traverse.Create(__instance).Property("entitiesDB").GetValue();
                Plugin.Log.LogInfo($"GodMode requested by player {playerId}: {requested} (entitiesDB {(db != null ? "ok" : "null")})");
            }
            catch (Exception e) { Plugin.Log.LogWarning("GodModePostfix: " + e.Message); }
        }

        private static void GodModeSetPostfix(bool value) => Plugin.Log.LogInfo($"GodMode component: godModeEnabled = {value}");

        private static float _lastFood = -1;
        private static void FoodPrefix(object[] __args)
        {
            try
            {
                var t = HarmonyLib.Traverse.Create(__args[1]);
                float target = t.Field("targetValue").GetValue<float>();
                if (Math.Abs(target - _lastFood) < 0.5f) return; // не засорять лог
                _lastFood = target;
                Plugin.Log.LogInfo($"Food bar: target={target:F1} snap={t.Field("hasSnap").GetValue<bool>()} duration={t.Field("estimatedDuration").GetValue<float>():F0}s");
            }
            catch (Exception e) { Plugin.Log.LogWarning("FoodPrefix: " + e.Message); }
        }

        private static void TerrainCellPrefix(object[] __args) // TerrainCellData — структура: берём упакованный аргумент
        {
            int count = -1;
            try
            {
                var cells = HarmonyLib.Traverse.Create(__args[1]).Field("cells").GetValue() as System.Collections.ICollection;
                if (cells != null) count = cells.Count;
            }
            catch { }
            Plugin.Log.LogInfo($"Terrain change from server: sender={__args[0]} cells={count}");
        }

        public static void Tick()
        {
            if (!Plugin.DebugLog.Value || Time.realtimeSinceStartup < _next) return;
            _next = Time.realtimeSinceStartup + 5f;
            var sb = new StringBuilder("Snapshot:");
            var cam = Camera.main;
            sb.Append(cam != null ? $" camera={cam.transform.position} fov={cam.fieldOfView:F1}" : " camera=none");
            foreach (var c in Camera.allCameras) sb.Append($" [{c.name} fov={c.fieldOfView:F1} depth={c.depth}]");
            sb.Append($" fps={1f / Mathf.Max(Time.smoothDeltaTime, 0.0001f):F0} target={Application.targetFrameRate} shadows={QualitySettings.shadowDistance:F0} lodBias={QualitySettings.lodBias:F2}");
            foreach (var id in UnityEngine.Object.FindObjectsOfType<NetworkIdentity>())
            {
                if (!id.gameObject.name.StartsWith("PC_offline")) continue;
                sb.Append($" | {id.gameObject.name} netId={id.netId.Value} local={id.isLocalPlayer} auth={id.hasAuthority} pos={id.transform.position} tag={id.gameObject.tag}");
            }
            var artTools = HarmonyLib.AccessTools.TypeByName("TEMP_ArtDebugTools");
            if (artTools != null && UnityEngine.Object.FindObjectOfType(artTools) != null) sb.Append(" TEMP_ArtDebugTools=present");
            Plugin.Log.LogInfo(sb.ToString());
            DumpCanvases();
        }

        private static readonly System.Collections.Generic.HashSet<int> SeenScalers = new System.Collections.Generic.HashSet<int>();
        /// <summary>Каждый новый CanvasScaler — одной строкой (для задачи UiScale).</summary>
        private static void DumpCanvases()
        {
            foreach (var s in UnityEngine.Object.FindObjectsOfType<UnityEngine.UI.CanvasScaler>())
            {
                if (!SeenScalers.Add(s.GetInstanceID())) continue;
                var c = s.GetComponent<Canvas>();
                var rt = s.transform as RectTransform;
                Plugin.Log.LogInfo($"Canvas '{s.gameObject.name}' mode={s.uiScaleMode} ref={s.referenceResolution} match={s.screenMatchMode}/{s.matchWidthOrHeight:F2} " +
                                   $"factor={s.scaleFactor:F2} render={c?.renderMode} canvasScale={c?.scaleFactor:F2} size={rt?.rect.size} active={s.isActiveAndEnabled} screen={Screen.width}x{Screen.height}");
            }
        }
    }
}
