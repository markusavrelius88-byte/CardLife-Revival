using System;
using System.IO;
using System.Linq;
using Mono.Data.Sqlite;
using UnityEngine;

namespace CardLife.Revival
{
    /// <summary>
    /// Этап 3: бэкапы офлайн-мира с ротацией.
    ///
    /// Игра сама пишет изменения в OffLineDB_&lt;id&gt;.db по ходу игры (сервер, Requests.Offline.Server.*),
    /// отдельной кнопки «сохранить» нет. Поэтому «ручное сохранение» здесь — снимок базы по клавише.
    /// Снимок: своё соединение Mono.Data.Sqlite, BEGIN IMMEDIATE (RESERVED-блокировка: игра в это время
    /// не может закоммитить запись, читать может), копия файла, ROLLBACK. В SQLite 3.19.3 игры нет
    /// VACUUM INTO, а в Mono.Data.Sqlite игры нет BackupDatabase (проверено), поэтому так.
    /// Режим журнала по умолчанию (rollback journal): пока держим RESERVED, файл базы не меняется.
    ///
    /// Куда: %LocalLow%\CardLife\CardLife\Backups\&lt;имя базы&gt;\&lt;yyyyMMdd-HHmmss&gt;[-метка].db (+ data).
    /// Когда: при старте сервера (до загрузки мира), каждые N минут на сервере, при выходе сервера,
    /// по клавише в клиенте хоста.
    /// </summary>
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
            // MainGameServer: _sqlCaller = new SQLiteAsync(SQLiteUtility.GetOfflineDataDbPath(id))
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

        /// <summary>Из Plugin.Update.</summary>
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

        /// <summary>Клиент хоста: база на этой же машине; имя — по публичному id из файла data.</summary>
        private static bool BackupFromClient(string label)
        {
            var store = new OfflineSinglePlayer.OfflineDataStore();
            store.Load();
            string path = Path.Combine(DataDir, "OffLineDB_" + store.GetLastLoggedInPlayerId() + ".db");
            return BackupFile(path, label) != null;
        }

        /// <summary>
        /// Клиент завершает свой сервер через Process.Kill (FrontEnd.GameServerProcess, сеттер
        /// gameServerProcess), поэтому OnApplicationQuit на сервере не вызывается. Снимок «exit» делаем
        /// в клиенте прямо перед этим.
        /// </summary>
        private static void BeforeServerKillPrefix()
        {
            if (!Plugin.BackupEnabled.Value || Lan.IsJoining) return;
            var field = HarmonyLib.AccessTools.Field(HarmonyLib.AccessTools.TypeByName("FrontEnd.GameServerProcess"), "_gameServerProcess");
            var process = field?.GetValue(null) as System.Diagnostics.Process;
            if (process == null) return;
            try { if (process.HasExited) return; } catch { return; }
            BackupFromClient("exit");
        }

        /// <summary>
        /// «Сохранить и выйти» закрывает клиент через Application.Quit, а сервер завершается вместе с ним
        /// без своего OnApplicationQuit (проверено логами). Поэтому снимок «exit» делает клиент хоста.
        /// </summary>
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

        /// <summary>Клиент: был ли игрок в мире в этой сессии (персонаж с тегом LocalPlayer).</summary>
        private static void TrackPlaying()
        {
            if (_playedThisSession || Time.frameCount % 300 != 0) return;
            if (GameObject.FindWithTag("LocalPlayer") != null) _playedThisSession = true;
        }

        private static void Backup(string label) => BackupFile(_dbPath, label);

        private static string BackupFile(string dbPath, string label)
        {
            if (!File.Exists(dbPath)) return null; // новая игра: базы ещё нет, не создаём пустую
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
