using System;
using System.IO;
using UnityEngine;

namespace CardLife.Revival
{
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
