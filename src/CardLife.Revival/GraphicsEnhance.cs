using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering.PostProcessing;

namespace CardLife.Revival
{
    /// <summary>
    /// Улучшенная графика ([Enhanced]). Игра рендерит через Post Processing Stack v2 (Unity.Postprocessing.Runtime):
    /// Game.QualitySettings.CameraSettingsEngine.UpdateSettings по пресету из GameData\QualityWorldSettings.json выставляет
    /// PostProcessLayer.antialiasingMode, AmbientOcclusion/Bloom/ColorGrading.active, тени и layerCullDistances камеры
    /// (через PostProcessCameraImplementor). Даже пресет «5» — FXAA (AA = 1), тени 100 м, настройки AO из профиля.
    /// Здесь — штатные возможности того же PPv2 и Unity 2018.3, без своих шейдеров:
    ///  - сглаживание SMAA (High) или TAA (вместо FXAA);
    ///  - AO: Multi-scale Volumetric Obscurance вместо Scalable (качество выше, нужен DX11 — он у игры и так);
    ///  - тени: разрешение VeryHigh, 4 каскада, StableFit;
    ///  - анизотропная фильтрация 16× для всех текстур;
    ///  - множитель дальности прорисовки объектов (layerCullDistances; ландшафт — отдельно, Voxelfarm);
    ///  - отражения в экранном пространстве (SSR, только deferred — у игры UseDeferredRendering = true);
    ///  - пресеты цветокоррекции поверх профиля игры.
    /// Применяется постфиксом UpdateSettings (игра меняла пресет) и при смене любой настройки [Enhanced]; исходные
    /// значения игры запоминаются, «Game»/выключено возвращает их.
    /// </summary>
    internal static class GraphicsEnhance
    {
        public enum AaMode { Game, FXAA, SMAA, TAA }
        public enum AoMode { Game, Off, High, Ultra }
        public enum ColorPreset { Game, Vivid, Warm, Cinematic }

        private sealed class LayerState
        {
            public PostProcessLayer.Antialiasing GameAa;
            public float[] GameCull;
            public Camera Camera;
        }

        private sealed class AoState { public bool Active; public AmbientOcclusionMode Mode; public AmbientOcclusionQuality Quality; public float Intensity; }
        private sealed class GradeState { public float Saturation, Contrast, Temperature, PostExposure; public Tonemapper Tone; public GradingMode Grading; }

        private static readonly Dictionary<int, LayerState> Layers = new Dictionary<int, LayerState>();
        private static readonly Dictionary<int, AoState> Ao = new Dictionary<int, AoState>();
        private static readonly Dictionary<int, GradeState> Grades = new Dictionary<int, GradeState>();
        private static readonly Dictionary<int, bool> Ssr = new Dictionary<int, bool>();
        private static ShadowResolution _gameShadowRes;
        private static int _gameCascades = -1;
        private static AnisotropicFiltering _gameAniso;
        private static bool _gameGraphicsSaved, _dirty = true;
        private static float _nextScan;

        public static void Apply(Harmony h)
        {
            if (Plugin.IsServer) return;
            var m = AccessTools.Method("Game.QualitySettings.CameraSettingsEngine:UpdateSettings");
            if (m == null) Plugin.Log.LogError("CameraSettingsEngine.UpdateSettings not found: enhanced graphics apply only on scan");
            else h.Patch(m, prefix: new HarmonyMethod(typeof(GraphicsEnhance), nameof(UpdateSettingsPrefix)),
                            postfix: new HarmonyMethod(typeof(GraphicsEnhance), nameof(UpdateSettingsPostfix)));
            Plugin.Instance.Config.SettingChanged += (s, a) => { if (a.ChangedSetting.Definition.Section == "Enhanced") _dirty = true; };
        }

        // Игра сейчас перезапишет свои значения — забыть сохранённые, чтобы постфикс запомнил новые.
        private static void UpdateSettingsPrefix() { Layers.Clear(); _gameGraphicsSaved = false; }
        private static void UpdateSettingsPostfix() => _dirty = true;

        // Ночная яркость: плавная добавка экспозиции, пока SkyDomeTextures_Controler.IsDay == false.
        private static readonly List<KeyValuePair<ColorGrading, float>> Exposures = new List<KeyValuePair<ColorGrading, float>>();
        private static float _nightExp;

        private static float _nightGoal;
        /// <summary>Только для автотеста (forcenight): считать, что сейчас ночь.</summary>
        public static bool ForceNight;
        private static void TickNight()
        {
            if (Time.frameCount % 15 == 0)
                _nightGoal = Plugin.NightBrightness.Value > 0f && (ForceNight || !Game.Env.VFX.SkyDomeTextures_Controler.IsDay) && GameObject.FindWithTag("LocalPlayer") != null
                    ? Mathf.Clamp(Plugin.NightBrightness.Value, 0f, 2f) : 0f;
            if (Mathf.Approximately(_nightGoal, _nightExp)) return;
            _nightExp = Mathf.MoveTowards(_nightExp, _nightGoal, Time.unscaledDeltaTime / 8f); // ~8 с на 1 EV
            foreach (var kv in Exposures) if (kv.Key != null) kv.Key.postExposure.Override(kv.Value + _nightExp);
        }

        public static void Tick()
        {
            TickNight();
            if (Time.realtimeSinceStartup >= _nextScan) { _nextScan = Time.realtimeSinceStartup + 3f; ScanNewLayers(); }
            if (!_dirty) return;
            _dirty = false;
            ApplyAll();
        }

        private static void ScanNewLayers()
        {
            foreach (var l in UnityEngine.Object.FindObjectsOfType<PostProcessLayer>())
                if (!Layers.ContainsKey(l.GetInstanceID())) { _dirty = true; return; }
        }

        private static bool On => Plugin.EnhancedEnabled.Value;

        private static void ApplyAll()
        {
            SaveGameGraphics();
            ApplyQuality();
            int n = 0;
            foreach (var layer in UnityEngine.Object.FindObjectsOfType<PostProcessLayer>())
            {
                try { ApplyLayer(layer); n++; }
                catch (Exception e) { Plugin.Log.LogWarning($"Enhanced graphics: {layer.name}: {e.Message}"); }
            }
            Plugin.Log.LogInfo($"Enhanced graphics: {(On ? "on" : "off")}, {n} camera(s), AA={Plugin.EnhancedAa.Value} AO={Plugin.EnhancedAo.Value} " +
                               $"shadows={Plugin.EnhancedShadows.Value} draw x{Plugin.DrawDistanceScale.Value:0.0} SSR={Plugin.Reflections.Value} color={Plugin.Color.Value}");
        }

        private static void SaveGameGraphics()
        {
            if (_gameGraphicsSaved) return;
            _gameShadowRes = QualitySettings.shadowResolution;
            _gameCascades = QualitySettings.shadowCascades;
            _gameAniso = QualitySettings.anisotropicFiltering;
            _gameGraphicsSaved = true;
        }

        private static void ApplyQuality()
        {
            bool shadows = On && Plugin.EnhancedShadows.Value;
            QualitySettings.shadowResolution = shadows ? ShadowResolution.VeryHigh : _gameShadowRes;
            QualitySettings.shadowCascades = shadows ? 4 : _gameCascades;
            if (shadows) QualitySettings.shadowProjection = ShadowProjection.StableFit;

            bool aniso = On && Plugin.Anisotropic.Value;
            QualitySettings.anisotropicFiltering = aniso ? AnisotropicFiltering.ForceEnable : _gameAniso;
            Texture.SetGlobalAnisotropicFilteringLimits(aniso ? 16 : 1, aniso ? 16 : 9);
        }

        private static void ApplyLayer(PostProcessLayer layer)
        {
            int id = layer.GetInstanceID();
            if (!Layers.TryGetValue(id, out var st))
            {
                var cam = layer.GetComponent<Camera>();
                Layers[id] = st = new LayerState { GameAa = layer.antialiasingMode, Camera = cam, GameCull = cam != null ? (float[])cam.layerCullDistances.Clone() : null };
            }

            // Сглаживание
            var aa = On ? Plugin.EnhancedAa.Value : AaMode.Game;
            switch (aa)
            {
                case AaMode.FXAA: layer.antialiasingMode = PostProcessLayer.Antialiasing.FastApproximateAntialiasing; break;
                case AaMode.SMAA:
                    layer.antialiasingMode = PostProcessLayer.Antialiasing.SubpixelMorphologicalAntialiasing;
                    layer.subpixelMorphologicalAntialiasing.quality = SubpixelMorphologicalAntialiasing.Quality.High;
                    break;
                case AaMode.TAA:
                    layer.antialiasingMode = PostProcessLayer.Antialiasing.TemporalAntialiasing;
                    layer.temporalAntialiasing.sharpness = Mathf.Clamp01(Plugin.TaaSharpness.Value);
                    break;
                default: layer.antialiasingMode = st.GameAa; break;
            }

            // Дальность прорисовки объектов
            if (st.Camera != null && st.GameCull != null)
            {
                float k = On ? Mathf.Clamp(Plugin.DrawDistanceScale.Value, 0.5f, 4f) : 1f;
                var cull = new float[32];
                for (int i = 0; i < 32; i++) cull[i] = st.GameCull[i] * k;
                st.Camera.layerCullDistances = cull;

            }

            var volume = layer.GetComponent<PostProcessVolume>();
            // PostProcessCameraImplementor.Awake уже взял volume.profile (копию профиля) — работаем с ней же.
            var profile = volume != null ? volume.profile : null;
            if (profile == null) return;
            int pid = profile.GetInstanceID();
            ApplyAo(profile, pid);
            ApplyColor(profile, pid);
            ApplySsr(profile, pid);
            ApplyBloom(profile, pid);
        }


        private static void ApplyAo(PostProcessProfile profile, int pid)
        {
            if (!profile.TryGetSettings(out AmbientOcclusion ao)) return;
            if (!Ao.TryGetValue(pid, out var g))
                Ao[pid] = g = new AoState { Active = ao.active, Mode = ao.mode.value, Quality = ao.quality.value, Intensity = ao.intensity.value };
            var mode = On ? Plugin.EnhancedAo.Value : AoMode.Game;
            switch (mode)
            {
                case AoMode.Off: ao.active = false; break;
                case AoMode.High:
                case AoMode.Ultra:
                    // active не включаем принудительно: SSAO выключен на низких пресетах игры ради скорости.
                    ao.mode.Override(AmbientOcclusionMode.MultiScaleVolumetricObscurance);
                    ao.quality.Override(mode == AoMode.Ultra ? AmbientOcclusionQuality.Ultra : AmbientOcclusionQuality.High);
                    ao.intensity.Override(Mathf.Max(g.Intensity, 0.6f));
                    break;
                default:
                    ao.mode.value = g.Mode; ao.quality.value = g.Quality; ao.intensity.value = g.Intensity;
                    break;
            }
        }

        private static void ApplyColor(PostProcessProfile profile, int pid)
        {
            if (!profile.TryGetSettings(out ColorGrading cg)) return;
            if (!Grades.TryGetValue(pid, out var g))
                Grades[pid] = g = new GradeState { Saturation = cg.saturation.value, Contrast = cg.contrast.value, Temperature = cg.temperature.value,
                                                   PostExposure = cg.postExposure.value, Tone = cg.tonemapper.value, Grading = cg.gradingMode.value };
            var preset = On ? Plugin.Color.Value : ColorPreset.Game;
            float sat = g.Saturation, con = g.Contrast, temp = g.Temperature, exp = g.PostExposure;
            var tone = g.Tone;
            switch (preset)
            {
                case ColorPreset.Vivid: sat += 15; con += 10; break;
                case ColorPreset.Warm: sat += 8; con += 6; temp += 12; break;
                case ColorPreset.Cinematic:
                    con += 8; sat -= 5;
                    if (g.Grading == GradingMode.HighDefinitionRange) tone = Tonemapper.ACES; // тонмаппинг только в HDR-режиме
                    break;
            }
            cg.saturation.Override(sat); cg.contrast.Override(con); cg.temperature.Override(temp); cg.postExposure.Override(exp + _nightExp);
            Exposures.RemoveAll(kv => kv.Key == null || kv.Key == cg);
            Exposures.Add(new KeyValuePair<ColorGrading, float>(cg, exp));
            cg.tonemapper.Override(tone);
        }

        private static void ApplySsr(PostProcessProfile profile, int pid)
        {
            bool want = On && Plugin.Reflections.Value;
            if (!profile.TryGetSettings(out ScreenSpaceReflections ssr))
            {
                if (!want) return;
                ssr = profile.AddSettings<ScreenSpaceReflections>(); // в профиле игры SSR нет; шейдеры — в ресурсах PPv2
                Ssr[pid] = false;
            }
            else if (!Ssr.ContainsKey(pid)) Ssr[pid] = ssr.active;
            ssr.enabled.Override(true);
            ssr.active = want || Ssr[pid];
            if (want) { ssr.preset.Override(ScreenSpaceReflectionPreset.Medium); ssr.vignette.Override(0.5f); ssr.distanceFade.Override(0.3f); }
        }

        private static readonly Dictionary<int, float> BloomGame = new Dictionary<int, float>();
        private static void ApplyBloom(PostProcessProfile profile, int pid)
        {
            if (!profile.TryGetSettings(out Bloom bloom)) return;
            if (!BloomGame.TryGetValue(pid, out var gi)) BloomGame[pid] = gi = bloom.intensity.value;
            float k = On ? Mathf.Clamp(Plugin.BloomIntensity.Value, 0f, 3f) : 1f;
            bloom.intensity.Override(gi * k);
        }
    }
}
