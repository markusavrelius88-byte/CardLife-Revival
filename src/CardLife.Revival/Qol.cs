using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using UnityEngine;

namespace CardLife.Revival
{
    /// <summary>
    /// Мелкие удобства клиента, каждое отключается в [QoL] / [Graphics]:
    ///  - снимок экрана по клавише (ScreenCapture) в папку Screenshots в корне игры;
    ///  - скрытие интерфейса по клавише: выключаем все включённые Canvas и запоминаем их, повторное нажатие
    ///    включает обратно. Отладочная команда разработчиков HideUI (DevTools.ConsoleInterface) делает то же
    ///    самое (FindObjectsOfType&lt;Canvas&gt; → enabled = false), но без возврата;
    ///  - счётчик кадров в углу экрана;
    ///  - тишина в неактивном окне (AudioListener.volume, исходная громкость возвращается при фокусе);
    ///  - режим полного экрана: игра переключает его через Screen.SetResolution(w, h, bool)
    ///    (GraphicsMenuApplyOnChangeEngine, ResolutionCheck), а это всегда режим по умолчанию из настроек
    ///    проигрывателя; здесь можно выбрать «окно без рамки» (удобно для Alt+Tab и двух клиентов) или эксклюзивный.
    /// </summary>
    internal static class Qol
    {
        private static readonly List<Canvas> Hidden = new List<Canvas>();
        private static bool _hudHidden, _muted;
        private static bool _fps => Plugin.ShowFps.Value; // из конфига: F7, окно и перезагрузка файла
        private static float _savedVolume = 1f, _nextScreenCheck, _fpsAccum, _fpsShown;
        private static int _fpsFrames;
        private static string _fpsText = "";
        private static GUIStyle _fpsStyle;

        private static int _selfTestStep = -1;
        private static float _selfTestAt;

        public static void Init()
        {

            // Проверка без клавиатуры (окно может быть не в фокусе): FPS, снимок, скрытие HUD, снимок, возврат.
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-revival-selftest-qol") >= 0) { _selfTestStep = 0; _selfTestAt = 30f; }
        }

        private static void SelfTest()
        {
            if (_selfTestStep < 0 || Time.realtimeSinceStartup < _selfTestAt) return;
            switch (_selfTestStep++)
            {
                case 0: Plugin.ShowFps.Value = true; break;
                case 1: TakeScreenshot(); break;
                case 2: ToggleHud(); break;
                case 3: TakeScreenshot(); break;
                case 4: ToggleHud(); break;
                case 5: WorldSettings.ShowForTest(true, 1); break;
                case 6: TakeScreenshot(); break;
                case 7: WorldSettings.ShowForTest(true, 2); break;
                case 8: TakeScreenshot(); break;
                case 9: WorldSettings.ShowForTest(false, 0); Plugin.Log.LogInfo($"QoL selftest done: volume={AudioListener.volume} fullscreen={Screen.fullScreenMode}"); _selfTestStep = -1; break;
            }
            _selfTestAt = Time.realtimeSinceStartup + 2f;
        }

        public static void Tick()
        {
            SelfTest();
            if (Plugin.ScreenshotHotkey.Value.IsDown()) TakeScreenshot();
            if (Plugin.HideHudHotkey.Value.IsDown()) ToggleHud();
            if (Plugin.FpsHotkey.Value.IsDown()) Plugin.ShowFps.Value = !Plugin.ShowFps.Value;
            if (_fps) CountFps();
            Mute();
            if (Time.realtimeSinceStartup >= _nextScreenCheck)
            {
                _nextScreenCheck = Time.realtimeSinceStartup + 1f;
                EnforceFullscreenMode();
            }
        }

        // ---------------- снимок ----------------

        public static void ToggleHudPublic() => ToggleHud();
        private static void TakeScreenshot() => TakeScreenshot("CardLife");

        public static void TakeScreenshot(string prefix)
        {
            try
            {
                string dir = Path.Combine(Paths.GameRootPath, "Screenshots");
                Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, $"{prefix}_{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.png");
                int super = Mathf.Clamp(Plugin.ScreenshotSuperSize.Value, 1, 4);
                ScreenCapture.CaptureScreenshot(path, super); // файл пишется в конце кадра
                Plugin.Log.LogInfo($"Screenshot: {path} (x{super})");
            }
            catch (Exception e) { Plugin.Log.LogError("Screenshot failed: " + e.Message); }
        }

        // ---------------- интерфейс ----------------

        private static void ToggleHud()
        {
            if (!_hudHidden)
            {
                Hidden.Clear();
                foreach (var c in UnityEngine.Object.FindObjectsOfType<Canvas>())
                {
                    if (!c.enabled || !c.isRootCanvas || IsDebugCanvas(c)) continue;
                    c.enabled = false;
                    Hidden.Add(c);
                }
                _hudHidden = true;
                Plugin.Log.LogInfo($"HUD hidden: {Hidden.Count} canvases");
            }
            else ShowHud();
        }

        private static void ShowHud()
        {
            foreach (var c in Hidden) if (c != null) c.enabled = true;
            Hidden.Clear();
            _hudHidden = false;
        }

        /// <summary>Панель SRDebugger не прячем: иначе её не закрыть.</summary>
        private static bool IsDebugCanvas(Canvas c)
        {
            for (var t = c.transform; t != null; t = t.parent)
                if (t.name.StartsWith("SR", StringComparison.Ordinal)) return true;
            return false;
        }

        // ---------------- FPS ----------------

        private static void CountFps()
        {
            _fpsAccum += Time.unscaledDeltaTime;
            _fpsFrames++;
            if (_fpsAccum < 0.5f) return;
            _fpsShown = _fpsFrames / _fpsAccum;
            _fpsText = $"{_fpsShown:0} FPS  {1000f * _fpsAccum / _fpsFrames:0.0} мс";
            _fpsAccum = 0; _fpsFrames = 0;
        }

        public static void OnGUI()
        {
            if (!_fps || _fpsText.Length == 0 || Event.current.type != EventType.Repaint) return;
            if (_fpsStyle == null)
                _fpsStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperRight };
            var rect = new Rect(Screen.width - 230, 6, 220, 26);
            var shadow = new Rect(rect.x + 1, rect.y + 1, rect.width, rect.height);
            var color = GUI.color;
            GUI.color = Color.black; GUI.Label(shadow, _fpsText, _fpsStyle);
            GUI.color = _fpsShown >= 50 ? Color.white : _fpsShown >= 30 ? Color.yellow : new Color(1f, 0.4f, 0.4f);
            GUI.Label(rect, _fpsText, _fpsStyle);
            GUI.color = color;
        }

        // ---------------- звук ----------------

        private static void Mute()
        {
            bool shouldMute = Plugin.MuteWhenUnfocused.Value && !Application.isFocused;
            if (shouldMute == _muted) return;
            if (shouldMute) { _savedVolume = AudioListener.volume; AudioListener.volume = 0f; }
            else AudioListener.volume = _savedVolume;
            _muted = shouldMute;
        }

        // ---------------- полный экран ----------------

        private static void EnforceFullscreenMode()
        {
            FullScreenMode want;
            switch (Plugin.FullscreenMode.Value)
            {
                case FullscreenKind.Borderless: want = FullScreenMode.FullScreenWindow; break;
                case FullscreenKind.Exclusive: want = FullScreenMode.ExclusiveFullScreen; break;
                default: return;
            }
            // Только когда игра в полноэкранном режиме: оконный выбор игрока не трогаем.
            if (!Screen.fullScreen || Screen.fullScreenMode == want) return;
            Plugin.Log.LogInfo($"Fullscreen mode: {Screen.fullScreenMode} -> {want}");
            Screen.fullScreenMode = want;
        }
    }

    internal enum FullscreenKind { Default, Borderless, Exclusive }
}
