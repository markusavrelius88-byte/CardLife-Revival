using System;
using System.IO;
using System.Linq;
using Mono.Data.Sqlite;
using UnityEngine;

namespace CardLife.Revival
{
    internal static class SaveBackups
    {
        private static string _dbPath;
        private static float _nextAuto = -1f;

        private static string DataDir => Application.persistentDataPath;
        public static string BackupRoot => Path.Combine(DataDir, "Backups");

        public static void Apply(HarmonyLib.Harmony h)
        {
            if (!Plugin.BackupEnabled.Value) return;
            if (!Plugin.IsServer)
            {
                var setter = HarmonyLib.AccessTools.PropertySetter(HarmonyLib.AccessTools.TypeByName("FrontEnd.GameServerProcess"), "gameServerProcess");
                if (setter != null) h.Patch(setter, prefix: new HarmonyLib.HarmonyMethod(typeof(SaveBackups), nameof(BeforeServerKillPrefix)));
                else Plugin.Log.LogError("GameServerProcess.gameServerProcess not found: no exit backup");
                return;
            }
            var ctor = HarmonyLib.AccessTools.Constructor(HarmonyLib.AccessTools.TypeByName("SQL.SQLite.SQLiteAsync"), new[] { typeof(string) });
            if (ctor == null) { Plugin.Log.LogError("SQLiteAsync(string) not found: backups disabled"); return; }
            h.Patch(ctor, postfix: new HarmonyLib.HarmonyMethod(typeof(SaveBackups), nameof(SqlCtorPostfix)));
        }

        private static void SqlCtorPostfix(string connectionString)
        {
            if (connectionString != null && connectionString.Contains("/OffLineDB_")) OnServerDbOpened(connectionString);
        }

        private static void OnServerDbOpened(string connectionString)
        {
            string path = PathFromConnectionString(connectionString);
            if (path == null || _dbPath == path) return;
            _dbPath = path;
            Backup("start");
            _nextAuto = Time.realtimeSinceStartup + Plugin.BackupIntervalMinutes.Value * 60f;
        }

        public static void Tick()
        {
            if (!Plugin.BackupEnabled.Value) return;
            if (Plugin.IsServer)
            {
                if (_dbPath != null && Plugin.BackupIntervalMinutes.Value > 0 && _nextAuto > 0 && Time.realtimeSinceStartup >= _nextAuto)
                {
                    _nextAuto = Time.realtimeSinceStartup + Plugin.BackupIntervalMinutes.Value * 60f;
                    Backup("auto");
                }
            }
            else if (TrackPlayingAndCheckHotkey())
            {
                bool ok = BackupFromClient("manual");
                Plugin.Log.LogInfo(ok ? "Backup: manual snapshot saved" : "Backup: manual snapshot failed (no world database yet?)");
            }
        }

        private static bool BackupFromClient(string label)
        {
            var store = new OfflineSinglePlayer.OfflineDataStore();
            store.Load();
            string path = Path.Combine(DataDir, "OffLineDB_" + store.GetLastLoggedInPlayerId() + ".db");
            return BackupFile(path, label) != null;
        }

        private static void BeforeServerKillPrefix()
        {
            if (!Plugin.BackupEnabled.Value || Lan.IsJoining) return;
            var field = HarmonyLib.AccessTools.Field(HarmonyLib.AccessTools.TypeByName("FrontEnd.GameServerProcess"), "_gameServerProcess");
            var process = field?.GetValue(null) as System.Diagnostics.Process;
            if (process == null) return;
            try { if (process.HasExited) return; } catch { return; }
            BackupFromClient("exit");
        }

        public static void OnQuit()
        {
            if (!Plugin.BackupEnabled.Value) return;
            if (Plugin.IsServer) { if (_dbPath != null) Backup("exit"); }
            else if (!Lan.IsJoining && _playedThisSession && !_clientExitDone) { _clientExitDone = true; BackupFromClient("exit"); }
        }

        private static bool _clientExitDone, _playedThisSession;

        private static bool TrackPlayingAndCheckHotkey()
        {
            TrackPlaying();
            return Plugin.BackupHotkey.Value.IsDown() && !Lan.IsJoining;
        }

        private static void TrackPlaying()
        {
            if (_playedThisSession || Time.frameCount % 300 != 0) return;
            if (GameObject.FindWithTag("LocalPlayer") != null) _playedThisSession = true;
        }

        private static void Backup(string label) => BackupFile(_dbPath, label);

        private static string BackupFile(string dbPath, string label)
        {
            if (!File.Exists(dbPath)) return null;
            try
            {
                string dir = Path.Combine(BackupRoot, Path.GetFileNameWithoutExtension(dbPath));
                Directory.CreateDirectory(dir);
                string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
                string target = Path.Combine(dir, stamp + "-" + label + ".db");

                using (var conn = new SqliteConnection("URI=file:" + dbPath))
                {
                    conn.Open();
                    using (var cmd = conn.CreateCommand())
                    {
                        cmd.CommandText = "BEGIN IMMEDIATE";
                        cmd.ExecuteNonQuery();
                        try { File.Copy(dbPath, target, true); }
                        finally { cmd.CommandText = "ROLLBACK"; cmd.ExecuteNonQuery(); }
                    }
                }

                string data = Path.Combine(DataDir, "data");
                if (File.Exists(data)) File.Copy(data, Path.Combine(dir, stamp + "-" + label + ".data"), true);

                Rotate(dir);
                Plugin.Log.LogInfo($"Backup ({label}): {target}");
                return target;
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"Backup ({label}) failed: {e.Message}");
                return null;
            }
        }

        private static void Rotate(string dir)
        {
            int keep = Math.Max(1, Plugin.BackupKeep.Value);
            var old = new DirectoryInfo(dir).GetFiles("*.db").OrderByDescending(f => f.Name).Skip(keep).ToList();
            foreach (var f in old)
            {
                f.Delete();
                var data = Path.ChangeExtension(f.FullName, ".data");
                if (File.Exists(data)) File.Delete(data);
            }
        }

        private static string PathFromConnectionString(string cs)
        {
            const string prefix = "URI=file:";
            if (cs == null || !cs.StartsWith(prefix)) return null;
            return Path.GetFullPath(cs.Substring(prefix.Length));
        }
    }
}
