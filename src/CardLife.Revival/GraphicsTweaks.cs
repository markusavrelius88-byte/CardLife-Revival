using System;
using System.Collections.Generic;
using Game.DataLoader;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace CardLife.Revival
{
    internal static class GraphicsTweaks
    {
        private static CameraStatsData _stats;
        private static float _origNormal = 60f, _origAim = 50f;
        private static Camera _camera;
        private static int _lastW, _lastH, _lastFovPref = int.MinValue;
        private static bool _uiRescan = true;
        private static int _nextFovCheck;
        private static readonly Dictionary<int, Vector2> UiOriginalRef = new Dictionary<int, Vector2>();
        private static readonly Dictionary<int, float> UiOriginalFactor = new Dictionary<int, float>();

        private static bool FovActive => Plugin.FovFromSettings.Value || Plugin.FieldOfView.Value > 0;
        private static float _zoom;

        private static float _zoomBaseFov;
        private static Camera _zoomCam;
        public static float ForceZoom = -1f;
        public static void LateTick()
        {
            if (!Plugin.ZoomEnabled.Value) return;
            bool held = ForceZoom > 0f || (Plugin.ZoomHotkey.Value.IsPressed() && !Cursor.visible);
            if (held && _zoom <= 0f)
            {
                _zoomCam = _camera != null ? _camera : Camera.main;
                if (_zoomCam != null) _zoomBaseFov = _zoomCam.fieldOfView;
            }
            var cam = _zoomCam;
            if (cam == null) { _zoom = 0; return; }
            float target = held ? 1f : 0f;
            if (Mathf.Approximately(_zoom, target) && target == 0f) return;
            _zoom = Mathf.MoveTowards(_zoom, target, Time.unscaledDeltaTime * 6f);
            float k = Mathf.Max(1.5f, Plugin.ZoomFactor.Value);
            float eased = _zoom * _zoom * (3f - 2f * _zoom);
            cam.fieldOfView = Mathf.Lerp(_zoomBaseFov, _zoomBaseFov / k, eased);
        }

        public static void Apply(Harmony h)
        {
            if (Plugin.IsServer) return;
            h.Patch(AccessTools.Method(typeof(CanvasScaler), "OnEnable"), postfix: new HarmonyMethod(typeof(GraphicsTweaks), nameof(ScalerEnabledPostfix)));
            Plugin.UiScale.SettingChanged += (s, e) => _uiRescan = true;
            h.Patch(AccessTools.Method(typeof(CameraStatsData), nameof(CameraStatsData.PostInjectionProcessing), new[] { typeof(DataImplementor) }),
                postfix: new HarmonyMethod(typeof(GraphicsTweaks), nameof(StatsPostfix)));

            var engine = AccessTools.TypeByName("Game.Character.CameraFOVEngine");
            var view = AccessTools.TypeByName("Game.Character.CharacterCameraFOVEntityView");
            if (engine == null || view == null) { Plugin.Log.LogError("CameraFOVEngine not found: FOV disabled"); return; }
            h.Patch(AccessTools.Method(engine, "ChangeFov"), prefix: new HarmonyMethod(typeof(GraphicsTweaks), nameof(ChangeFovPrefix)));
            h.Patch(AccessTools.Method(engine, "Add", new[] { view }), postfix: new HarmonyMethod(typeof(GraphicsTweaks), nameof(AddPostfix)));
        }

        private static void StatsPostfix(CameraStatsData __instance)
        {
            _stats = __instance;
            _origNormal = __instance.NormalFOV;
            _origAim = __instance.AimModeFOV;
            UpdateStats();
        }

        private static void ChangeFovPrefix() => UpdateStats();

        private static void AddPostfix(object characterEV)
        {
            try
            {
                var cameraComponent = Traverse.Create(characterEV).Field("cameraComponent").GetValue();
                _camera = Traverse.Create(cameraComponent).Property("characterCamera").GetValue<Camera>();
                ApplyToCamera();
                Plugin.Log.LogInfo($"FOV: character camera {(_camera != null ? _camera.name : "null")}, fov {(_camera != null ? _camera.fieldOfView : 0f):F1}, stats {(_stats != null ? _stats.NormalFOV : -1f):F1}");
            }
            catch (Exception e) { Plugin.Log.LogWarning("FOV: cannot read character camera: " + e.Message); }
        }

        private static float TargetVerticalFov()
        {
            int horizontal = Plugin.FieldOfView.Value > 0 ? Plugin.FieldOfView.Value : PlayerPrefs.GetInt("FOV", 90);
            horizontal = Mathf.Clamp(horizontal, 40, 150);
            float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : 16f / 9f;
            float v = 2f * Mathf.Atan(Mathf.Tan(horizontal * Mathf.Deg2Rad / 2f) / aspect) * Mathf.Rad2Deg;
            return Mathf.Clamp(v, 20f, 120f);
        }

        private static void UpdateStats()
        {
            if (_stats == null) return;
            if (!FovActive) { _stats.NormalFOV = _origNormal; _stats.AimModeFOV = _origAim; return; }
            float normal = TargetVerticalFov();
            _stats.NormalFOV = normal;
            _stats.AimModeFOV = _origNormal > 0 ? normal * _origAim / _origNormal : normal;
        }

        private static void ApplyToCamera()
        {
            UpdateStats();
            if (!FovActive || _camera == null || _stats == null) return;
            _camera.fieldOfView = _stats.NormalFOV;
        }

        public static void Tick()
        {
            if (FovActive && _stats != null && _camera == null)
            {
                var main = Time.frameCount % 30 == 0 ? Camera.main : null;
                if (main != null && main.name == "MainCamera" && Math.Abs(main.fieldOfView - _origNormal) < 0.5f
                    && GameObject.FindWithTag("LocalPlayer") != null)
                {
                    _camera = main;
                    Plugin.Log.LogInfo($"FOV: using main camera {main.name}");
                    ApplyToCamera();
                }
            }

            if (FovActive && _camera != null && Time.frameCount >= _nextFovCheck)
            {
                _nextFovCheck = Time.frameCount + 10;
                int pref = Plugin.FieldOfView.Value > 0 ? Plugin.FieldOfView.Value : PlayerPrefs.GetInt("FOV", 90);
                if (Screen.width != _lastW || Screen.height != _lastH || pref != _lastFovPref)
                {
                    _lastW = Screen.width; _lastH = Screen.height; _lastFovPref = pref;
                    ApplyToCamera();
                }
            }

            int fps = Plugin.FrameRateLimit.Value;
            if (fps > 0)
            {
                if (QualitySettings.vSyncCount != 0) QualitySettings.vSyncCount = 0;
                if (Application.targetFrameRate != fps) Application.targetFrameRate = fps;
            }

            float shadows = Plugin.ShadowDistance.Value;
            if (shadows > 0f && Math.Abs(QualitySettings.shadowDistance - shadows) > 0.01f) QualitySettings.shadowDistance = shadows;

            float lod = Plugin.LodBias.Value;
            if (lod > 0f && Math.Abs(QualitySettings.lodBias - lod) > 0.001f) QualitySettings.lodBias = lod;

            if (_uiRescan)
            {
                _uiRescan = false;
                ScaleUi();
            }
        }

        private static void ScalerEnabledPostfix(CanvasScaler __instance)
        {
            try { ScaleOne(__instance, Mathf.Clamp(Plugin.UiScale.Value, 0.5f, 3f)); }
            catch (Exception e) { Plugin.Log.LogWarning("UiScale: " + e.Message); }
        }

        private static void ScaleUi()
        {
            float requested = Mathf.Clamp(Plugin.UiScale.Value, 0.5f, 3f);
            if (Math.Abs(requested - 1f) < 0.001f && UiOriginalRef.Count == 0 && UiOriginalFactor.Count == 0) return;
            foreach (var scaler in UnityEngine.Object.FindObjectsOfType<CanvasScaler>()) ScaleOne(scaler, requested);
        }

        private static void ScaleOne(CanvasScaler scaler, float requested)
        {
            if (Math.Abs(requested - 1f) < 0.001f && UiOriginalRef.Count == 0 && UiOriginalFactor.Count == 0) return;
            {
                int id = scaler.GetInstanceID();
                float scale = IsHudCanvas(scaler.gameObject.name) ? requested : Mathf.Min(requested, 1f);
                if (scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize)
                {
                    if (!UiOriginalRef.TryGetValue(id, out var orig)) UiOriginalRef[id] = orig = scaler.referenceResolution;
                    var target = orig / scale;
                    if (scaler.referenceResolution != target) scaler.referenceResolution = target;
                }
                else if (scaler.uiScaleMode == CanvasScaler.ScaleMode.ConstantPixelSize)
                {
                    if (!UiOriginalFactor.TryGetValue(id, out var orig)) UiOriginalFactor[id] = orig = scaler.scaleFactor;
                    float target = orig * scale;
                    if (Math.Abs(scaler.scaleFactor - target) > 0.0001f) scaler.scaleFactor = target;
                }
            }
        }

        private static readonly string[] HudCanvases =
        {
            "CanvasHotBar", "CanvasHealthBar", "CanvasStaminaBar", "CanvasHunger", "CanvasCompass", "CanvasQuestHUD",
            "CanvasToolIndicator", "CanvasToolFeedback", "CanvasCrosshair", "CanvasDamageIndicators", "CanvasMessageBoard",
            "CanvasPrompt", "ChatCanvas",
        };

        private static bool IsHudCanvas(string name)
        {
            if (name.EndsWith("(Clone)", StringComparison.Ordinal)) name = name.Substring(0, name.Length - 7);
            return Array.IndexOf(HudCanvases, name) >= 0;
        }
    }
}
