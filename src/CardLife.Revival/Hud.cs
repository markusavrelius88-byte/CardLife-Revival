using System;
using System.Text;
using Game.Env.VFX;
using HarmonyLib;
using UnityEngine;

namespace CardLife.Revival
{
    /// <summary>
    /// Информационная панель HUD ([HUD], клавиша F6), по мотивам QoL-модов выживалок (часы, координаты, числа на полосах):
    ///  - день/ночь и сколько реального времени осталось до смены. Источник — Game.Env.VFX.SkyDomeTextures_Controler:
    ///    animationAmount (0–1, нормированное время аниматора неба) и m_isDay (= значение сервера &lt; 0.5, сеттер
    ///    lastServerDayNightVal); скорость анимации днём и ночью разная (DayNightClientEngine: AnimationTotalLength·0.5 /
    ///    LengthOfDay|LengthOfNight), поэтому скорость меряем по ходу игры, а не берём из JSON (мод мог её изменить);
    ///  - координаты персонажа (объект с тегом LocalPlayer) и направление камеры (С/В/Ю/З, градусы);
    ///  - сытость числом: у полос здоровья и выносливости число уже есть (LocalHealthVisualizationEngine,
    ///    StaminaBarEngine — displayedText), у сытости — нет. Значение — BarUpdate.targetValue из
    ///    Game.UI.FoodBarEngine.OnFoodPointsUpdate (очки 0–MaxHungerPoints, 100 в HungerPoints.json);
    ///  - реальное время.
    /// Показывается только в мире и не поверх открытых окон игры (курсор свободен).
    /// </summary>
    internal static class Hud
    {
        private static SkyDomeTextures_Controler _sky;
        private static GameObject _player;
        /// <summary>Объект своего персонажа (кэш: после смерти игра меняет ему тег, и FindWithTag его уже не находит).</summary>
        public static GameObject Player => _player;
        private static float _nextFind, _food = -1f, _rateAccumT, _rateAccumA, _lastA = -1f, _rateDay, _rateNight;
        private static bool _lastDay;
        private static GUIStyle _style;
        private static readonly StringBuilder Sb = new StringBuilder(256);
        private static string _text = "";
        public static string CurrentText => _text;
        private static float _nextText;

        public static void Apply(Harmony h)
        {
            if (Plugin.IsServer) return;
            var food = AccessTools.Method("Game.UI.FoodBarEngine:OnFoodPointsUpdate");
            if (food == null) Plugin.Log.LogWarning("FoodBarEngine.OnFoodPointsUpdate not found: no hunger number in HUD");
            else h.Patch(food, prefix: new HarmonyMethod(typeof(Hud), nameof(FoodPrefix)));
        }

        private static void FoodPrefix(object[] __args)
        {
            try { _food = Traverse.Create(__args[1]).Field("targetValue").GetValue<float>(); }
            catch { }
        }

        public static void Tick()
        {
            if (Plugin.HudHotkey.Value.IsDown()) Plugin.HudEnabled.Value = !Plugin.HudEnabled.Value;
            if (!Plugin.HudEnabled.Value) return;

            if (Time.realtimeSinceStartup >= _nextFind && (_sky == null || _player == null))
            {
                _nextFind = Time.realtimeSinceStartup + 2f;
                if (_sky == null) _sky = UnityEngine.Object.FindObjectOfType<SkyDomeTextures_Controler>();
                if (_player == null) _player = GameObject.FindWithTag("LocalPlayer");
            }
            MeasureDayRate();
            if (Time.realtimeSinceStartup >= _nextText) { _nextText = Time.realtimeSinceStartup + 0.25f; BuildText(); }
        }

        /// <summary>Скорость animationAmount в секунду, отдельно для дня и ночи (сглаженная).</summary>
        private static void MeasureDayRate()
        {
            if (_sky == null || _sky.pause) { _lastA = -1f; return; }
            float a = _sky.animationAmount;
            bool day = _sky.m_isDay;
            if (_lastA < 0 || day != _lastDay || a < _lastA) { _lastA = a; _lastDay = day; _rateAccumT = 0; _rateAccumA = 0; return; }
            _rateAccumT += Time.deltaTime;
            _rateAccumA += a - _lastA;
            _lastA = a;
            if (_rateAccumT < 2f) return;
            float r = _rateAccumA / _rateAccumT;
            if (r > 0)
            {
                if (day) _rateDay = _rateDay > 0 ? Mathf.Lerp(_rateDay, r, 0.3f) : r;
                else _rateNight = _rateNight > 0 ? Mathf.Lerp(_rateNight, r, 0.3f) : r;
            }
            _rateAccumT = 0; _rateAccumA = 0;
        }

        private static void BuildText()
        {
            Sb.Length = 0;
            if (_player == null) { _text = ""; return; }

            if (Plugin.HudDayNight.Value && _sky != null)
            {
                bool day = _sky.m_isDay;
                float a = _sky.animationAmount;
                float rate = day ? _rateDay : _rateNight;
                float left = day ? 0.5f - a : 1f - a;
                Sb.Append(day ? "День" : "Ночь");
                if (rate > 0 && left > 0)
                {
                    int sec = Mathf.RoundToInt(left / rate);
                    Sb.Append(day ? ", до ночи " : ", до рассвета ").Append(sec / 60).Append(':').Append((sec % 60).ToString("00"));
                }
                Sb.Append('\n');
            }
            if (Plugin.HudCoordinates.Value)
            {
                var p = _player.transform.position;
                Sb.Append("X ").Append(Mathf.RoundToInt(p.x)).Append("  Y ").Append(Mathf.RoundToInt(p.y)).Append("  Z ").Append(Mathf.RoundToInt(p.z));
                var cam = Camera.main;
                if (cam != null)
                {
                    float yaw = (cam.transform.eulerAngles.y + 360f) % 360f;
                    Sb.Append("   ").Append(Direction(yaw)).Append(' ').Append(Mathf.RoundToInt(yaw)).Append('°');
                }
                Sb.Append('\n');
            }
            var death = DeathPoint.HudLine(_player.transform.position, Camera.main != null ? (Camera.main.transform.eulerAngles.y + 360f) % 360f : 0f);
            if (death != null) Sb.Append(death).Append('\n');
            if (Plugin.HudHunger.Value && _food >= 0) Sb.Append("Сытость ").Append(Mathf.RoundToInt(_food)).Append('\n');
            if (Plugin.HudClock.Value) Sb.Append(DateTime.Now.ToString("HH:mm"));
            _text = Sb.ToString().TrimEnd('\n');
        }

        private static readonly string[] Dirs = { "С", "СВ", "В", "ЮВ", "Ю", "ЮЗ", "З", "СЗ" };
        private static string Direction(float yaw) => Dirs[Mathf.RoundToInt(yaw / 45f) % 8];

        public static void OnGUI()
        {
            if (!Plugin.HudEnabled.Value || _text.Length == 0 || Event.current.type != EventType.Repaint) return;
            if (Cursor.visible && !AutoTest.Active) return; // открыт инвентарь, меню или консоль
            if (_style == null)
                _style = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperRight, richText = false };
            float scale = Mathf.Clamp(Plugin.UiScale.Value, 0.75f, 2f) * Screen.height / 1080f;
            _style.fontSize = Mathf.RoundToInt(15 * Mathf.Max(scale, 0.8f));
            float w = 320 * Mathf.Max(scale, 0.8f), y = Plugin.ShowFps.Value ? 32 : 8;
            var rect = new Rect(Screen.width - w - 10, y, w, 140 * Mathf.Max(scale, 0.8f));
            var color = GUI.color;
            GUI.color = new Color(0, 0, 0, 0.85f);
            GUI.Label(new Rect(rect.x + 1, rect.y + 1, rect.width, rect.height), _text, _style);
            GUI.color = Color.white;
            GUI.Label(rect, _text, _style);
            GUI.color = color;
        }
    }
}
