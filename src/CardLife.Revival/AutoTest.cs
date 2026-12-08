using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using UnityEngine;
using UnityEngine.UI;

namespace CardLife.Revival
{
    /// <summary>
    /// Сценарий автопроверки: -revival-autotest &lt;файл&gt;. Кнопки меню нажимаются через Button.onClick (без мыши
    /// и фокуса окна), функции плагина вызываются напрямую. Запускать вместе с -revival-datadir &lt;папка&gt;, чтобы
    /// новый мир создавался в отдельной папке данных, а не рядом с миром игрока.
    /// Команды (по одной в строке, # — комментарий):
    ///   wait N · waitfor ТЕКСТ · waitworld · click ТЕКСТ · dump · shot ИМЯ · set Раздел.Ключ значение ·
    ///   hud · zoom 0..1 · hidehud · settings ВКЛАДКА|close · log ТЕКСТ · invoke SROptionsМетод · forcenight 0|1 · quit
    /// </summary>
    internal static class AutoTest
    {
        private static string _file;
        public static bool Active => _file != null;

        public static void Init()
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], "-revival-autotest", StringComparison.OrdinalIgnoreCase)) _file = args[i + 1];
            if (_file == null)
            {
                bool argContinue = args.Any(a => string.Equals(a, "-revival-continue", StringComparison.OrdinalIgnoreCase));
                if (argContinue || Plugin.AutoContinue.Value) Plugin.Instance.StartCoroutine(AutoContinue());
                return;
            }
            if (!Path.IsPathRooted(_file)) _file = Path.Combine(Paths.GameRootPath, _file);
            Plugin.Instance.StartCoroutine(Run());
        }

        /// <summary>
        /// [QoL] AutoContinue / -revival-continue: один раз за запуск нажать «Продолжить» в главном меню
        /// (FrontEnd, кнопка ButtonNEW_Continue — она есть, только если мир уже был).
        /// Shift при появлении меню — отмена. Кнопку ищем по имени объекта, а не по тексту: текст зависит от языка.
        /// </summary>
        private static IEnumerator AutoContinue()
        {
            float until = Time.realtimeSinceStartup + 120f;
            Selectable button = null;
            while (Time.realtimeSinceStartup < until)
            {
                button = Visible().FirstOrDefault(s => s.name == "ButtonNEW_Continue");
                if (button != null) break;
                yield return new WaitForSecondsRealtime(0.5f);
            }
            if (button == null) { Plugin.Log.LogInfo("AutoContinue: no Continue button (no saved world yet?)"); yield break; }
            yield return new WaitForSecondsRealtime(1.5f);
            if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) { Plugin.Log.LogInfo("AutoContinue: cancelled with Shift"); yield break; }
            // Экран меню может ещё дозагружаться — обработчик падает с NRE; до 5 попыток, как у click в автотесте.
            for (int attempt = 0; attempt < 5; attempt++)
            {
                button = Visible().FirstOrDefault(s => s.name == "ButtonNEW_Continue");
                if (button == null) yield break; // игрок уже ушёл с экрана сам
                bool ok = false;
                try { (button as Button)?.onClick.Invoke(); ok = true; }
                catch (Exception e) { Plugin.Log.LogInfo("AutoContinue attempt " + (attempt + 1) + ": " + e.Message); }
                if (ok) { Plugin.Log.LogInfo("AutoContinue: Continue pressed"); yield break; }
                yield return new WaitForSecondsRealtime(2f);
            }
        }

        /// <summary>invoke ИМЯ — метод панели разработчиков SROptions.Current (GiveTools, GiveWeapons, GodMode…).
        /// Права проверяет сервер: нужен [Offline] UserFlags = 1 (Dev).</summary>
        private static void Invoke(string name)
        {
            var type = HarmonyLib.AccessTools.TypeByName("SROptions");
            var current = HarmonyLib.AccessTools.Property(type, "Current")?.GetValue(null, null);
            var m = type == null ? null : HarmonyLib.AccessTools.Method(type, name.Trim(), Type.EmptyTypes);
            if (current == null || m == null) { Log("invoke: no SROptions." + name); return; }
            m.Invoke(current, null);
            Log("invoked SROptions." + name);
        }

        /// <summary>deathmark DX DZ — метка смерти в DX/DZ метрах от игрока (проверка строки HUD без смерти).</summary>
        private static void DeathMark(string arg)
        {
            var p = GameObject.FindWithTag("LocalPlayer");
            if (p == null) { Log("deathmark: no player"); return; }
            var a = arg.Split(' ');
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            DeathPoint.Set(p.transform.position + new Vector3(float.Parse(a[0], inv), 0f, float.Parse(a[1], inv)), armed: true);
        }

        /// <summary>dmgnum N [kill] — число урона в 4 м перед камерой (проверка отрисовки без боя).</summary>
        private static void DamageNum(string arg)
        {
            var cam = Camera.main;
            if (cam == null) { Log("dmgnum: no camera"); return; }
            var a = arg.Split(' ');
            DamageNumbers.Spawn(cam.transform.position + cam.transform.forward * 4f, int.Parse(a[0]), a.Length > 1 && a[1] == "kill");
        }

        private static StreamWriter _out;
        private static void Log(string s)
        {
            Plugin.Log.LogInfo("AUTOTEST " + s);
            try
            {
                if (_out == null) _out = new StreamWriter(Path.Combine(Paths.BepInExRootPath, "autotest.log"), false, new System.Text.UTF8Encoding(false)) { AutoFlush = true };
                _out.WriteLine($"{DateTime.Now:HH:mm:ss} {s}");
            }
            catch { }
        }

        private static IEnumerator Run()
        {
            string[] lines;
            try { lines = File.ReadAllLines(_file); }
            catch (Exception e) { Log("cannot read script: " + e.Message); yield break; }
            Log("start " + _file);
            foreach (var raw in lines)
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                int sp = line.IndexOf(' ');
                string cmd = (sp < 0 ? line : line.Substring(0, sp)).ToLowerInvariant();
                string arg = sp < 0 ? "" : line.Substring(sp + 1).Trim();
                Log("> " + line);
                IEnumerator step = null;
                try { step = Execute(cmd, arg); }
                catch (Exception e) { Log($"error in '{line}': {e.Message}"); }
                if (step != null) while (true)
                {
                    object current;
                    try { if (!step.MoveNext()) break; current = step.Current; }
                    catch (Exception e) { Log($"error in '{line}': {e.Message}"); break; }
                    yield return current;
                }
            }
            Log("done");
        }

        private static IEnumerator Execute(string cmd, string arg)
        {
            switch (cmd)
            {
                case "wait": return Wait(float.Parse(arg, System.Globalization.CultureInfo.InvariantCulture));
                case "waitfor": return WaitFor(arg, 180f);
                case "waitworld": return WaitWorld(400f);
                case "click": return ClickRetry(arg);
                case "dump": Dump(); return null;
                case "shot": Qol.TakeScreenshot("autotest_" + arg); return Wait(0.5f);
                case "set": Set(arg); return Wait(0.2f);
                case "hud": Log("hud: " + Hud.CurrentText.Replace('\n', '|')); return null;
                case "zoom": GraphicsTweaks.ForceZoom = float.Parse(arg, System.Globalization.CultureInfo.InvariantCulture); return null;
                case "hidehud": Qol.ToggleHudPublic(); return null;
                case "settings":
                    if (arg == "close") WorldSettings.ShowForTest(false, 0); else WorldSettings.ShowForTest(true, int.Parse(arg));
                    return null;
                case "log": Log(arg); return null;
                case "invoke": Invoke(arg); return Wait(0.5f);
                case "forcenight": GraphicsEnhance.ForceNight = arg.Trim() == "1"; return null;
                case "deathmark": DeathMark(arg); return null;
                case "save": ConfigWatcher.SaveOwn(); Log("config saved"); return null;
                case "die": File.WriteAllText(Path.Combine(BepInEx.Paths.BepInExRootPath, DeathPoint.TestDieFlag), ""); return null;
                case "dmgnum": DamageNum(arg); return null;
                case "quit": Application.Quit(); return null;
                default: Log("unknown command " + cmd); return null;
            }
        }

        private static IEnumerator Wait(float s)
        {
            float end = Time.realtimeSinceStartup + s;
            while (Time.realtimeSinceStartup < end) yield return null;
        }

        private static IEnumerator WaitFor(string text, float timeout)
        {
            float end = Time.realtimeSinceStartup + timeout;
            while (FindButton(text) == null)
            {
                if (Time.realtimeSinceStartup > end) { Log($"timeout waiting for '{text}'"); Dump(); yield break; }
                yield return Wait(0.5f);
            }
            Log($"found '{text}'");
        }

        private static IEnumerator WaitWorld(float timeout)
        {
            float start = Time.realtimeSinceStartup;
            while (GameObject.FindWithTag("LocalPlayer") == null || !TerrainGuard.Ready)
            {
                if (Time.realtimeSinceStartup - start > timeout) { Log("timeout waiting for world"); Dump(); yield break; }
                yield return Wait(1f);
            }
            Log($"world ready in {Time.realtimeSinceStartup - start:0} s");
        }

        // ---------------- интерфейс ----------------

        private static string TextOf(Component root)
        {
            try { return TextOfUnsafe(root); } catch { return ""; }
        }

        private static string TextOfUnsafe(Component root)
        {
            foreach (var c in root.GetComponentsInChildren<Component>(false))
            {
                if (c == null) continue;
                if (c is Text t) { if (!string.IsNullOrEmpty(t.text)) return t.text; continue; }
                var type = c.GetType();
                if (!type.Name.Contains("Text")) continue;
                var p = type.GetProperty("text", BindingFlags.Public | BindingFlags.Instance);
                if (p != null && p.PropertyType == typeof(string) && p.GetValue(c, null) is string s && s.Length > 0) return s;
            }
            return "";
        }

        private static IEnumerable<Selectable> Visible() =>
            UnityEngine.Object.FindObjectsOfType<Selectable>().Where(s => s != null && s.isActiveAndEnabled && s.IsInteractable());

        private static Selectable FindButton(string text)
        {
            var all = Visible().Select(s => new { s, t = TextOf(s).Trim() }).ToList();
            return (all.FirstOrDefault(x => string.Equals(x.t, text, StringComparison.OrdinalIgnoreCase))
                    ?? all.FirstOrDefault(x => x.t.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0))?.s;
        }

        /// <summary>Экран мог ещё не дозагрузиться (обработчик кнопки падает) — до 5 попыток через 2 с.</summary>
        private static IEnumerator ClickRetry(string text)
        {
            for (int attempt = 1; attempt <= 5; attempt++)
            {
                bool ok;
                try { ok = Click(text); }
                catch (Exception e) { Log($"click '{text}' attempt {attempt}: {e.GetType().Name}: {e.Message}"); ok = false; }
                if (ok) yield break;
                yield return Wait(2f);
            }
        }

        private static bool Click(string text)
        {
            var s = FindButton(text);
            if (s == null) { Log($"no button '{text}'"); Dump(); return false; }
            if (s is Button b) b.onClick.Invoke();
            else if (s is Toggle t) t.isOn = !t.isOn;
            else { Log($"'{text}' is {s.GetType().Name}, not clickable"); return true; }
            Log($"clicked '{TextOf(s)}' ({s.GetType().Name} {s.name})");
            return true;
        }

        private static void Dump()
        {
            var texts = Visible().Select(s => $"{s.GetType().Name}:{s.name}='{TextOf(s).Replace('\n', ' ')}'").ToArray();
            Log($"visible ({texts.Length}): " + string.Join(" | ", texts));
        }

        private static void Set(string arg)
        {
            int sp = arg.IndexOf(' ');
            string key = arg.Substring(0, sp), value = arg.Substring(sp + 1);
            int dot = key.IndexOf('.');
            var def = new BepInEx.Configuration.ConfigDefinition(key.Substring(0, dot), key.Substring(dot + 1));
            var entry = Plugin.Instance.Config.Keys.Contains(def) ? Plugin.Instance.Config[def] : null;
            if (entry == null) { Log("no config entry " + key); return; }
            entry.SetSerializedValue(value);
            Log($"{key} = {entry.BoxedValue}");
        }
    }
}
