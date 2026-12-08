using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;

namespace CardLife.Installer
{
    internal sealed class Installer
    {
        public const string Version = "0.6.0";
        private const string StateFile = "revival-install.txt";
        private static readonly string[] Log4NetFiles = { "Log4NetClient.config", "Log4NetServer.config" };
        private static readonly string[] BepInExRootFiles = { "winhttp.dll", "doorstop_config.ini", ".doorstop_version", "changelog.txt" };

        private readonly string _game;
        private readonly Action<string> _log;

        public Installer(string gameDir, Action<string> log)
        {
            _game = Path.GetFullPath(gameDir.Trim().Trim('"'));
            _log = log ?? (_ => { });
        }

        public static bool IsGameFolder(string dir) =>
            !string.IsNullOrEmpty(dir) && File.Exists(Path.Combine(dir, "Cardlife.exe"))
            && File.Exists(Path.Combine(dir, "Cardlife_Data", "Managed", "Assembly-CSharp.dll"));

        private string PluginDir => Path.Combine(_game, "BepInEx", "plugins", "CardLife.Revival");
        private string StatePath => Path.Combine(PluginDir, StateFile);

        public string InstalledVersion => ReadState().TryGetValue("version", out var v) ? v : null;
        public bool IsInstalled => File.Exists(Path.Combine(PluginDir, "CardLife.Revival.dll"));

        public string Validate()
        {
            if (!IsGameFolder(_game)) return "В этой папке нет CardLife (нужны Cardlife.exe и Cardlife_Data).";
            if (GameRunning()) return "Игра запущена — закройте CardLife и повторите.";
            if (!CanWrite()) return "Нет прав на запись в папку игры.";
            return null;
        }

        public static bool NeedsElevation(string dir)
        {
            try
            {
                string probe = Path.Combine(dir, ".revival-write-test");
                File.WriteAllText(probe, "");
                File.Delete(probe);
                return false;
            }
            catch (UnauthorizedAccessException) { return true; }
            catch (IOException) { return false; }
        }

        private bool CanWrite() => !NeedsElevation(_game);

        private bool GameRunning()
        {
            foreach (var name in new[] { "Cardlife", "CardlifeGameServer" })
                foreach (var p in Process.GetProcessesByName(name))
                {
                    try
                    {
                        string exe = p.MainModule?.FileName;
                        if (exe == null || exe.StartsWith(_game, StringComparison.OrdinalIgnoreCase)) return true;
                    }
                    catch { return true; }
                }
            return false;
        }

        public void Install()
        {
            string error = Validate();
            if (error != null) throw new InvalidOperationException(error);
            var state = ReadState();

            string core = Path.Combine(_game, "BepInEx", "core", "BepInEx.dll");
            if (!File.Exists(core))
            {
                _log("Распаковываю BepInEx 5.4.23.6…");
                ExtractZip(Resource("payload/BepInEx.zip"), _game);
                state["bepinex_by_us"] = "true";
            }
            else
            {
                _log("BepInEx уже установлен — оставляю как есть.");
                if (!state.ContainsKey("bepinex_by_us")) state["bepinex_by_us"] = "false";
            }

            Directory.CreateDirectory(PluginDir);
            foreach (var old in new[] { "CardLife.Revival.pdb" })
            {
                string p = Path.Combine(PluginDir, old);
                if (File.Exists(p)) File.Delete(p);
            }
            WriteResource("payload/CardLife.Revival.dll", Path.Combine(PluginDir, "CardLife.Revival.dll"));
            _log("Плагин CardLife Revival " + Version + " → BepInEx\\plugins\\CardLife.Revival");

            foreach (var f in Log4NetFiles)
            {
                string dst = Path.Combine(_game, f);
                if (File.Exists(dst) && !File.Exists(dst + ".orig")) File.Copy(dst, dst + ".orig");
                WriteResource("payload/" + f, dst);
            }
            Directory.CreateDirectory(Path.Combine(_game, "Logs"));
            _log("Логи игры пишутся в папку Logs (оригинал отправлял их по UDP на сервер Freejam; копии — *.config.orig).");

            if (CreateShortcut) { try { MakeShortcut(); } catch (Exception e) { _log("Ярлык не создан: " + e.Message); } }

            state["version"] = Version;
            state["installed"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            WriteState(state);
            _log("Готово. Запускайте игру ярлыком «CardLife Revival» или Cardlife.exe из папки игры (Steam должен быть открыт). Чтобы работала и кнопка «Играть» в Steam — «Запуск из Steam…».");
        }

        public void Uninstall()
        {
            string error = Validate();
            if (error != null) throw new InvalidOperationException(error);
            var state = ReadState();
            bool bepByUs = state.TryGetValue("bepinex_by_us", out var b) && b == "true";

            if (Directory.Exists(PluginDir)) { Directory.Delete(PluginDir, true); _log("Плагин удалён."); }
            if (CreateShortcut) RemoveShortcut();

            foreach (var f in Log4NetFiles)
            {
                string dst = Path.Combine(_game, f);
                if (File.Exists(dst + ".orig")) { File.Copy(dst + ".orig", dst, true); File.Delete(dst + ".orig"); }
            }
            _log("Конфиги логов игры восстановлены.");

            string world = Path.Combine(_game, "Mods", "RevivalWorld");
            if (File.Exists(Path.Combine(world, "_generated_by_cardlife_revival.txt"))) { Directory.Delete(world, true); _log("Мод Mods\\RevivalWorld удалён."); }

            string bepDir = Path.Combine(_game, "BepInEx");
            if (bepByUs)
            {
                string plugins = Path.Combine(bepDir, "plugins");
                bool otherPlugins = Directory.Exists(plugins) && Directory.EnumerateFileSystemEntries(plugins).Any();
                if (otherPlugins) _log("В BepInEx\\plugins есть другие моды — BepInEx оставлен.");
                else
                {
                    foreach (var f in BepInExRootFiles) { string p = Path.Combine(_game, f); if (File.Exists(p)) File.Delete(p); }
                    if (Directory.Exists(bepDir)) Directory.Delete(bepDir, true);
                    _log("BepInEx удалён (его ставил этот установщик).");
                }
            }
            else _log("BepInEx стоял до установки мода — оставлен.");
            _log("Игра возвращена к исходному виду. Сохранения (%USERPROFILE%\\AppData\\LocalLow\\CardLife) не тронуты.");
        }

        public bool CreateShortcut { get; set; } = true;
        private static string ShortcutPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "CardLife Revival.lnk");

        private void MakeShortcut()
        {
            var shellType = Type.GetTypeFromProgID("WScript.Shell");
            dynamic shell = Activator.CreateInstance(shellType);
            dynamic lnk = shell.CreateShortcut(ShortcutPath);
            lnk.TargetPath = Path.Combine(_game, "Cardlife.exe");
            lnk.WorkingDirectory = _game;
            lnk.IconLocation = Path.Combine(_game, "Cardlife.exe") + ",0";
            lnk.Description = "CardLife с модом CardLife Revival (напрямую, без EAC-лаунчера)";
            lnk.Save();
            _log("Ярлык «CardLife Revival» на рабочем столе — запускает Cardlife.exe напрямую (Steam должен быть открыт).");
        }

        private void RemoveShortcut()
        {
            try
            {
                if (!File.Exists(ShortcutPath)) return;
                var shellType = Type.GetTypeFromProgID("WScript.Shell");
                dynamic shell = Activator.CreateInstance(shellType);
                string target = shell.CreateShortcut(ShortcutPath).TargetPath;
                if (string.Equals(target, Path.Combine(_game, "Cardlife.exe"), StringComparison.OrdinalIgnoreCase)) { File.Delete(ShortcutPath); _log("Ярлык удалён."); }
            }
            catch { }
        }

        private Dictionary<string, string> ReadState()
        {
            var d = new Dictionary<string, string>();
            if (!File.Exists(StatePath)) return d;
            foreach (var line in File.ReadAllLines(StatePath))
            {
                int eq = line.IndexOf('=');
                if (eq > 0) d[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
            }
            return d;
        }

        private void WriteState(Dictionary<string, string> state) =>
            File.WriteAllLines(StatePath, state.Select(kv => kv.Key + "=" + kv.Value));

        private static Stream Resource(string name) =>
            Assembly.GetExecutingAssembly().GetManifestResourceStream(name) ?? throw new InvalidOperationException("Нет ресурса " + name);

        private static void WriteResource(string name, string path)
        {
            using (var s = Resource(name))
            using (var f = File.Create(path)) s.CopyTo(f);
        }

        private static void ExtractZip(Stream zip, string dir)
        {
            using (var archive = new ZipArchive(zip, ZipArchiveMode.Read))
                foreach (var e in archive.Entries)
                {
                    string target = Path.GetFullPath(Path.Combine(dir, e.FullName));
                    if (!target.StartsWith(Path.GetFullPath(dir), StringComparison.OrdinalIgnoreCase)) continue;
                    if (e.FullName.EndsWith("/")) { Directory.CreateDirectory(target); continue; }
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    e.ExtractToFile(target, true);
                }
        }
    }
}
