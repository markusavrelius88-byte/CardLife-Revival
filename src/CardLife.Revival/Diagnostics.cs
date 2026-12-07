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

        public static void Tick()
        {
            if (!Plugin.DebugLog.Value || Time.realtimeSinceStartup < _next) return;
            _next = Time.realtimeSinceStartup + 5f;
            var sb = new StringBuilder("Snapshot:");
            var cam = Camera.main;
            sb.Append(cam != null ? $" camera={cam.transform.position} fov={cam.fieldOfView:F1}" : " camera=none");
            foreach (var c in Camera.allCameras) sb.Append($" [{c.name} fov={c.fieldOfView:F1} depth={c.depth}]");
            sb.Append($" fps={1f / Mathf.Max(Time.smoothDeltaTime, 0.0001f):F0} target={Application.targetFrameRate} shadows={QualitySettings.shadowDistance:F0}");
            foreach (var id in UnityEngine.Object.FindObjectsOfType<NetworkIdentity>())
            {
                if (!id.gameObject.name.StartsWith("PC_offline")) continue;
                sb.Append($" | {id.gameObject.name} netId={id.netId.Value} local={id.isLocalPlayer} auth={id.hasAuthority} pos={id.transform.position} tag={id.gameObject.tag}");
            }
            var artTools = HarmonyLib.AccessTools.TypeByName("TEMP_ArtDebugTools");
            if (artTools != null && UnityEngine.Object.FindObjectOfType(artTools) != null) sb.Append(" TEMP_ArtDebugTools=present");
            Plugin.Log.LogInfo(sb.ToString());
        }
    }
}
