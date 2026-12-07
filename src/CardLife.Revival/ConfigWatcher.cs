using System;
using System.IO;
using UnityEngine;

namespace CardLife.Revival
{
    /// <summary>
    /// Изменения cardlife.revival.cfg применяются без перезапуска: FileSystemWatcher ставит флаг (его событие
    /// приходит из потока пула), ConfigFile.Reload выполняется в Update основного потока с задержкой 0,5 с
    /// (редакторы пишут файл в несколько приёмов). Запись самого плагина (кнопка «Сохранить» в окне) не
    /// перечитывается: иначе несохранённые ползунки сбрасывались бы.
    /// Что подхватывается сразу: графика, QoL, клавиши, бэкапы. Патчи Harmony ([Fixes], [Privacy], [LAN]) ставятся
    /// при запуске — для них по-прежнему нужен перезапуск; [World] — при следующем создании мода (кнопка в окне).
    /// </summary>
    internal static class ConfigWatcher
    {
        private static FileSystemWatcher _watcher;
        private static volatile bool _changed;
        private static float _reloadAt = -1f, _ignoreUntil;

        public static void Init()
        {
            try
            {
                string path = Plugin.Instance.Config.ConfigFilePath;
                _watcher = new FileSystemWatcher(Path.GetDirectoryName(path), Path.GetFileName(path))
                {
                    NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName,
                };
                _watcher.Changed += (s, e) => _changed = true;
                _watcher.Created += (s, e) => _changed = true;
                _watcher.Renamed += (s, e) => _changed = true;
                _watcher.EnableRaisingEvents = true;
            }
            catch (Exception e) { Plugin.Log.LogWarning("Config watcher not started: " + e.Message); }
        }

        /// <summary>Перед собственной записью файла.</summary>
        public static void SaveOwn()
        {
            _ignoreUntil = Time.realtimeSinceStartup + 1.5f;
            Plugin.Instance.Config.Save();
        }

        public static void Tick()
        {
            if (_changed)
            {
                _changed = false;
                if (Time.realtimeSinceStartup < _ignoreUntil) return;
                _reloadAt = Time.realtimeSinceStartup + 0.5f;
            }
            if (_reloadAt < 0 || Time.realtimeSinceStartup < _reloadAt) return;
            _reloadAt = -1f;
            try
            {
                Plugin.Instance.Config.Reload();
                Plugin.Log.LogInfo("Config reloaded from file (graphics, QoL, hotkeys apply now; [Fixes]/[LAN]/[Privacy] after restart)");
            }
            catch (Exception e) { Plugin.Log.LogWarning("Config reload failed: " + e.Message); }
        }
    }
}
