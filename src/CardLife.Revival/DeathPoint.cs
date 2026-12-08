using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace CardLife.Revival
{
    internal static class DeathPoint
    {
        private const string FileName = "revival-deathpoint.txt";
        private static Vector3? _point;
        private static bool _loaded;
        private static bool _armed;

        public static void Apply(Harmony h)
        {
            if (Plugin.IsServer)
            {
                var drop = AccessTools.Method(AccessTools.TypeByName("GameServer.Inventory.ServerDeathDropCrateEngine"), "OnDeathPositionDetermined");
                if (drop == null) Plugin.Log.LogError("KeepInventoryOnDeath: ServerDeathDropCrateEngine.OnDeathPositionDetermined not found");
                else h.Patch(drop, prefix: new HarmonyMethod(typeof(DeathPoint), nameof(DropPrefix)));
                var health = AccessTools.TypeByName("GameServer.Character.ServerCharacterHealthEngine");
                _die = AccessTools.Method(health, "Die");
                var add = health == null ? null : AccessTools.GetDeclaredMethods(health)
                    .FirstOrDefault(m => m.Name == "Add" && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType.Name == "ServerCharacterHealthNode");
                if (_die != null && add != null) h.Patch(add, postfix: new HarmonyMethod(typeof(DeathPoint), nameof(HealthAddPostfix)));
            }
            else
            {
                var respawn = AccessTools.Method(AccessTools.TypeByName("Game.Character.CharacterDeathEngine"), "SendRespawnRequest");
                if (respawn == null) Plugin.Log.LogError("DeathMarker: CharacterDeathEngine.SendRespawnRequest not found");
                else h.Patch(respawn, prefix: new HarmonyMethod(typeof(DeathPoint), nameof(RespawnPrefix)));
            }
        }

        private static bool DropPrefix(int playerId)
        {
            if (!Plugin.KeepInventoryOnDeath.Value) return true;
            Plugin.Log.LogInfo($"KeepInventoryOnDeath: death crate skipped for player {playerId} (also called at login, harmless)");
            return false;
        }

        private static void RespawnPrefix()
        {
            try
            {
                if (Plugin.KeepInventoryOnDeath.Value) return;
                var player = Hud.Player != null ? Hud.Player : GameObject.FindWithTag("LocalPlayer");
                Vector3? pos = player != null ? player.transform.position : Camera.main != null ? Camera.main.transform.position : (Vector3?)null;
                if (pos == null) return;
                Set(pos.Value);
                Plugin.Log.LogInfo($"DeathMarker: died at {pos.Value}");
            }
            catch (Exception e) { Plugin.Log.LogWarning("DeathMarker: " + e.Message); }
        }

        public const string TestDieFlag = "revival-test-die";
        private static MethodInfo _die;
        private static object _healthEngine, _healthNode;
        private static float _nextCheck;

        private static void HealthAddPostfix(object __instance, object __0) { _healthEngine = __instance; _healthNode = __0; }

        public static void TickServer()
        {
            if (_die == null || Time.unscaledTime < _nextCheck) return;
            _nextCheck = Time.unscaledTime + 1f;
            var flag = Path.Combine(BepInEx.Paths.BepInExRootPath, TestDieFlag);
            if (!File.Exists(flag)) return;
            try { File.Delete(flag); } catch { }
            if (_healthNode == null) { Plugin.Log.LogWarning("test die: no player health node"); return; }
            var state = Enum.Parse(_die.GetParameters()[1].ParameterType, "diedPvE");
            _die.Invoke(_healthEngine, new[] { _healthNode, state, (object)(-1) });
            Plugin.Log.LogInfo("test die: player killed by autotest flag");
        }

        public static void Set(Vector3 p, bool armed = false)
        {
            _point = p; _loaded = true; _armed = armed;
            try { File.WriteAllText(PathOf(), string.Format(CultureInfo.InvariantCulture, "{0} {1} {2}", p.x, p.y, p.z)); } catch { }
        }

        public static void Clear()
        {
            _point = null; _loaded = true;
            try { File.Delete(PathOf()); } catch { }
        }

        private static string PathOf() => Path.Combine(Application.persistentDataPath, FileName);

        public static string HudLine(Vector3 player, float yaw)
        {
            if (!Plugin.HudDeathMarker.Value) return null;
            if (!_loaded)
            {
                _loaded = true;
                try
                {
                    var parts = File.ReadAllText(PathOf()).Split(' ');
                    _point = new Vector3(float.Parse(parts[0], CultureInfo.InvariantCulture), float.Parse(parts[1], CultureInfo.InvariantCulture), float.Parse(parts[2], CultureInfo.InvariantCulture));
                }
                catch { _point = null; }
            }
            if (_point == null) return null;
            var d = _point.Value - player;
            float flat = new Vector2(d.x, d.z).magnitude;
            if (flat > 8f) _armed = true;
            if (flat < 4f) { if (_armed) Clear(); return null; }
            float bearing = (Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg + 360f) % 360f;
            float rel = (bearing - yaw + 360f) % 360f;
            return $"Вещи после смерти: {Mathf.RoundToInt(flat)} м {Arrows[Mathf.RoundToInt(rel / 45f) % 8]}";
        }

        private static readonly string[] Arrows = { "↑", "↗", "→", "↘", "↓", "↙", "←", "↖" };
    }
}
