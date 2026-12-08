using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using BepInEx;
using UnityEngine;

namespace CardLife.Revival
{
    /// <summary>
    /// Этап 3: настройки мира поверх штатной системы модов.
    ///
    /// Мод в CardLife — папка в Mods\ с JSON-файлами, которые целиком заменяют одноимённые файлы из
    /// GameData; мод выбирается в игре при создании или запуске мира (Mods\ReadMe.txt). Генератор берёт
    /// оригинальные файлы из GameData установленной игры, меняет только перечисленные поля и пишет
    /// папку Mods\RevivalWorld. Поля и их смысл подтверждены кодом сервера:
    ///   DayNight.LengthOfDay/LengthOfNight — секунды, int (DayNightServerEngine, DayNightClientEngine);
    ///   HungerPoints.LossPer*              — расход сытости (ServerHungerPointsEngine);
    ///   CreatureStats.DamageMin/DamageMax  — урон существ (AgentSpawnPointSelectionEngine);
    ///   CreatureStats.Health               — здоровье существ;
    ///   WeaponStats.MinDamage/MaxDamage    — урон оружия игрока, int (ServerMeleeDamageEngine,
    ///                                         ServerProjectileSpawningEngine);
    ///   ToolStats.BaseTime                 — время добычи инструментом (ToolOperationTimeEngine).
    /// Количество добычи не меняем: ItemsPerUnit — это и размер единицы ресурса в инвентаре, и
    /// стоимость построек (InventoryResourceCheckFreeSpaceEngine, ServerStructurePlacementEngine).
    ///
    /// Окно настроек — клавиша [World] Hotkey (в главном меню). Гостям LAN нужен тот же мод:
    /// те же значения в их конфиге или копия папки Mods\RevivalWorld.
    /// </summary>
    internal static class WorldSettings
    {
        public const string ModName = "RevivalWorld";
        private const string Marker = "_generated_by_cardlife_revival.txt";

        private static bool _window;
        private static Rect _rect = new Rect(60, 60, 500, 620);
        private static string _status = "";

        private struct Edit
        {
            public string File;
            public Regex Field;
            public Func<double> Factor;  // множитель
            public Func<double> Absolute; // абсолютное значение (секунды) или NaN
            public bool Float;            // поле float в коде: писать дробным, даже если в JSON целое
        }

        private static IEnumerable<Edit> Edits()
        {
            yield return Abs("DayNight.json", "LengthOfDay", () => Plugin.DayLengthMinutes.Value * 60.0);
            yield return Abs("DayNight.json", "LengthOfNight", () => Plugin.NightLengthMinutes.Value * 60.0);
            yield return Mul("HungerPoints.json", @"LossPer\w+", () => Plugin.HungerRate.Value);
            yield return Mul("CreatureStats.json", "DamageMin|DamageMax", () => Plugin.CreatureDamage.Value);
            yield return Mul("CreatureStats.json", "Health", () => Plugin.CreatureHealth.Value);
            yield return Mul("WeaponStats.json", "MinDamage|MaxDamage", () => Plugin.PlayerDamage.Value);
            yield return Mul("ToolStats.json", "BaseTime", () => Plugin.GatherSpeed.Value > 0 ? 1.0 / Plugin.GatherSpeed.Value : 1.0);
            // RecipeData.CraftTime / EnchantingRecipeData.CraftTime (float): ContinuousServerCraftingEngine и
            // ServerEnchantingEngine ждут ровно столько секунд.
            foreach (var f in RecipeFiles)
            {
                var e = Mul(f, "CraftTime", () => Plugin.CraftSpeed.Value > 0 ? 1.0 / Plugin.CraftSpeed.Value : 1.0);
                e.Float = true;
                yield return e;
            }
            // CharacterBaseStatsData.InventoryResourceCountCap (ushort): предел стопки на сервере
            // (InventoryMergeValidationServerEngine, ServerStorageEngine) и в клиенте.
            yield return Abs("CharacterBaseStats.json", "InventoryResourceCountCap",
                () => Plugin.StackSize.Value <= 0 ? 0 : Math.Min(9999, Math.Max(99, Plugin.StackSize.Value)));
        }

        private static readonly string[] RecipeFiles =
        {
            "AccessoriesRecipes.json", "ArmorRecipes.json", "CraftingMatRecipes.json", "EnchantingRecipes.json", "ProjectileRecipes.json",
            "StructureDecorationRecipes.json", "StructureRecipes.json", "ToolRecipes.json", "WeaponRecipes.json",
        };

        private static Edit Mul(string file, string field, Func<double> f) =>
            new Edit { File = file, Field = FieldRegex(field), Factor = f, Absolute = () => double.NaN };

        private static Edit Abs(string file, string field, Func<double> a) =>
            new Edit { File = file, Field = FieldRegex(field), Factor = () => 1.0, Absolute = () => a() > 0 ? a() : double.NaN };

        private static Regex FieldRegex(string field) =>
            new Regex("(\"(?:" + field + ")\"\\s*:\\s*)(-?\\d+(?:\\.\\d+)?(?:[eE]-?\\d+)?)");

        /// <summary>Клиент, при запуске: пересобрать мод по конфигу.</summary>
        public static void Init()
        {
            if (Plugin.IsServer || !Plugin.WorldSettingsEnabled.Value) return;
            _status = Generate();
            Plugin.Log.LogInfo("World settings: " + _status);
        }

        public static string Generate()
        {
            string gameData = Path.Combine(Paths.GameRootPath, "GameData");
            string modDir = Path.Combine(Path.Combine(Paths.GameRootPath, "Mods"), ModName);
            try
            {
                var byFile = new Dictionary<string, List<Edit>>();
                foreach (var e in Edits())
                {
                    bool changed = !double.IsNaN(e.Absolute()) || Math.Abs(e.Factor() - 1.0) > 1e-6;
                    if (!changed) continue;
                    if (!byFile.TryGetValue(e.File, out var list)) byFile[e.File] = list = new List<Edit>();
                    list.Add(e);
                }

                // Старую сгенерированную папку удаляем целиком (только свою — по файлу-метке).
                if (Directory.Exists(modDir))
                {
                    if (!File.Exists(Path.Combine(modDir, Marker)))
                        return $"Папка Mods\\{ModName} создана не плагином — не трогаю";
                    Directory.Delete(modDir, true);
                }
                if (byFile.Count == 0) return "Все значения как в игре — мод не нужен";

                Directory.CreateDirectory(modDir);
                var summary = new StringBuilder();
                foreach (var kv in byFile)
                {
                    string src = Path.Combine(gameData, kv.Key);
                    string text = File.ReadAllText(src, Encoding.UTF8);
                    int count = 0;
                    foreach (var e in kv.Value)
                    {
                        text = e.Field.Replace(text, m =>
                        {
                            count++;
                            string original = m.Groups[2].Value;
                            double value = double.Parse(original, CultureInfo.InvariantCulture);
                            double abs = e.Absolute();
                            double result = double.IsNaN(abs) ? value * e.Factor() : abs;
                            bool isInt = !e.Float && original.IndexOf('.') < 0 && original.IndexOfAny(new[] { 'e', 'E' }) < 0;
                            string formatted = isInt
                                ? Math.Max(value > 0 ? 1 : 0, (long)Math.Round(result)).ToString(CultureInfo.InvariantCulture)
                                : result.ToString("0.0#####", CultureInfo.InvariantCulture);
                            return m.Groups[1].Value + formatted;
                        });
                    }
                    File.WriteAllText(Path.Combine(modDir, kv.Key), text, new UTF8Encoding(false));
                    summary.Append($"{kv.Key} ({count}) ");
                }
                File.WriteAllText(Path.Combine(modDir, Marker),
                    "Создано плагином CardLife Revival из [World] в BepInEx\\config\\cardlife.revival.cfg.\r\n" +
                    "Папка пересоздаётся при каждом запуске игры. Выберите мод RevivalWorld при создании или запуске мира.\r\n");
                return $"Мод Mods\\{ModName} создан: {summary}";
            }
            catch (Exception e)
            {
                return "Ошибка: " + e.Message;
            }
        }

        // ---------------- окно ----------------

        public static void Tick()
        {
            if (!Plugin.WorldSettingsEnabled.Value || Plugin.IsServer) return;
            if (Plugin.WorldHotkey.Value.IsDown()) _window = !_window;
        }

        public static void OnGUI()
        {
            if (!_window) return;
            // Стандартный скин IMGUI полупрозрачный: сквозь окно просвечивали кнопки меню (снимок самотеста).
            // Рисуем под окном непрозрачную подложку того же размера (размер — с прошлого кадра).
            if (_backdrop == null) { _backdrop = new Texture2D(1, 1); _backdrop.SetPixel(0, 0, new Color(0.11f, 0.10f, 0.09f, 0.97f)); _backdrop.Apply(); }
            GUI.DrawTexture(_rect, _backdrop);
            _rect = GUILayout.Window(0x52455657, _rect, DrawWindow, "CardLife Revival — настройки");
        }

        private static Texture2D _backdrop;

        private static int _tab;
        internal static void ShowForTest(bool show, int tab) { _window = show; _tab = tab; }
        private static readonly string[] Tabs = { "Мир", "Графика", "Интерфейс" };
        private static readonly string[] AaNames = { "Как в игре", "FXAA", "SMAA", "TAA" };
        private static readonly string[] AoNames = { "Как в игре", "Выкл", "Высокое", "Ультра" };
        private static readonly string[] ColorNames = { "Как в игре", "Сочно", "Тепло", "Кино" };
        private static readonly string[] FullscreenNames = { "Как в игре", "Окно без рамки", "Эксклюзивный" };

        private static void DrawWindow(int id)
        {
            _tab = GUILayout.Toolbar(_tab, Tabs);
            if (_tab == 0) DrawWorldTab(); else if (_tab == 1) DrawGraphicsTab(); else DrawInterfaceTab();
            GUILayout.Label($"Клавиши: {Plugin.WorldHotkey.Value} — это окно, {Plugin.ConsoleHotkey.Value} — консоль, " +
                            $"{Plugin.BackupHotkey.Value} — снимок мира, {Plugin.ScreenshotHotkey.Value} — скриншот, " +
                            $"{Plugin.HideHudHotkey.Value} — скрыть интерфейс, {Plugin.FpsHotkey.Value} — FPS, {Plugin.HudHotkey.Value} — панель.");
            GUI.DragWindow();
        }

        private static void DrawWorldTab()
        {
            GUILayout.Label("Значения пишутся в мод Mods\\" + ModName + ". Выберите его в списке модов при " +
                            "создании или запуске мира. Уже запущенный мир подхватит изменения после перезапуска.");
            IntSlider("День, минут (0 = как в игре: 16)", Plugin.DayLengthMinutes, 0, 120);
            IntSlider("Ночь, минут (0 = как в игре: 8)", Plugin.NightLengthMinutes, 0, 120);
            FloatSlider("Расход сытости", Plugin.HungerRate, 0f, 5f);
            FloatSlider("Урон существ", Plugin.CreatureDamage, 0f, 5f);
            FloatSlider("Здоровье существ", Plugin.CreatureHealth, 0.1f, 5f);
            FloatSlider("Урон оружия игрока", Plugin.PlayerDamage, 0.1f, 5f);
            FloatSlider("Скорость добычи", Plugin.GatherSpeed, 0.25f, 5f);
            FloatSlider("Скорость крафта", Plugin.CraftSpeed, 0.25f, 10f);
            GUILayout.Label($"Размер стопки (0 = как в игре: 99): {Plugin.StackSize.Value}");
            int stack = Mathf.RoundToInt(GUILayout.HorizontalSlider(Plugin.StackSize.Value, 0, 999) / 9f) * 9;
            Plugin.StackSize.Value = stack < 99 ? 0 : stack;
            Plugin.KeepInventoryOnDeath.Value = GUILayout.Toggle(Plugin.KeepInventoryOnDeath.Value, " Сохранять вещи при смерти (без ящика; сервер подхватывает после «Сохранить»)");

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Сохранить и создать мод")) { ConfigWatcher.SaveOwn(); _status = Generate(); }
            if (GUILayout.Button("Сбросить")) { ResetAll(); }
            if (GUILayout.Button("Закрыть")) _window = false;
            GUILayout.EndHorizontal();
            GUILayout.Label(_status);
        }

        private static Vector2 _scroll;

        /// <summary>Эти значения действуют сразу (их читают Tick-и); «Сохранить» записывает конфиг.</summary>
        private static void DrawGraphicsTab()
        {
            GUILayout.Label("Действует сразу. «Сохранить» — запомнить для следующих запусков.");
            _scroll = GUILayout.BeginScrollView(_scroll, GUILayout.Height(400));
            Plugin.EnhancedEnabled.Value = GUILayout.Toggle(Plugin.EnhancedEnabled.Value, " Улучшенная графика (поверх пресета игры)");
            GUI.enabled = Plugin.EnhancedEnabled.Value;
            GUILayout.Label("Сглаживание:");
            Plugin.EnhancedAa.Value = (GraphicsEnhance.AaMode)GUILayout.Toolbar((int)Plugin.EnhancedAa.Value, AaNames);
            if (Plugin.EnhancedAa.Value == GraphicsEnhance.AaMode.TAA) FloatSlider("Резкость TAA", Plugin.TaaSharpness, 0f, 1f);
            GUILayout.Label("Затенение (SSAO):");
            Plugin.EnhancedAo.Value = (GraphicsEnhance.AoMode)GUILayout.Toolbar((int)Plugin.EnhancedAo.Value, AoNames);
            GUILayout.Label("Цвет:");
            Plugin.Color.Value = (GraphicsEnhance.ColorPreset)GUILayout.Toolbar((int)Plugin.Color.Value, ColorNames);
            Plugin.EnhancedShadows.Value = GUILayout.Toggle(Plugin.EnhancedShadows.Value, " Тени высокого разрешения, 4 каскада");
            Plugin.Anisotropic.Value = GUILayout.Toggle(Plugin.Anisotropic.Value, " Анизотропная фильтрация 16×");
            Plugin.Reflections.Value = GUILayout.Toggle(Plugin.Reflections.Value, " Отражения (SSR)");
            FloatSlider("Дальность прорисовки объектов", Plugin.DrawDistanceScale, 0.5f, 4f);
            FloatSlider("Свечение (bloom)", Plugin.BloomIntensity, 0f, 3f);
            FloatSlider("Яркость ночи, EV (0 = как в игре)", Plugin.NightBrightness, 0f, 2f);
            GUI.enabled = true;
            IntSlider("Поле зрения по горизонтали (0 = ползунок игры)", Plugin.FieldOfView, 0, 150);
            if (Plugin.FieldOfView.Value > 0 && Plugin.FieldOfView.Value < 40) Plugin.FieldOfView.Value = 40;
            IntSlider("Лимит кадров (0 = как в игре)", Plugin.FrameRateLimit, 0, 360);
            GUILayout.Label($"Дальность теней, м (0 = как в игре): {Plugin.ShadowDistance.Value:0}");
            Plugin.ShadowDistance.Value = Mathf.Round(GUILayout.HorizontalSlider(Plugin.ShadowDistance.Value, 0f, 500f) / 10f) * 10f;
            FloatSlider("LOD bias (0 = как в игре)", Plugin.LodBias, 0f, 5f);
            GUILayout.Label("Полный экран:");
            Plugin.FullscreenMode.Value = (FullscreenKind)GUILayout.Toolbar((int)Plugin.FullscreenMode.Value, FullscreenNames);
            GUILayout.EndScrollView();
            SaveCloseButtons();
        }

        private static void DrawInterfaceTab()
        {
            GUILayout.Label("Действует сразу. «Сохранить» — запомнить для следующих запусков.");
            Plugin.HudEnabled.Value = GUILayout.Toggle(Plugin.HudEnabled.Value, $" Информационная панель ({Plugin.HudHotkey.Value})");
            GUI.enabled = Plugin.HudEnabled.Value;
            Plugin.HudDayNight.Value = GUILayout.Toggle(Plugin.HudDayNight.Value, "   день/ночь и время до смены");
            Plugin.HudCoordinates.Value = GUILayout.Toggle(Plugin.HudCoordinates.Value, "   координаты и направление");
            Plugin.HudHunger.Value = GUILayout.Toggle(Plugin.HudHunger.Value, "   сытость числом");
            Plugin.HudClock.Value = GUILayout.Toggle(Plugin.HudClock.Value, "   реальное время");
            Plugin.HudDeathMarker.Value = GUILayout.Toggle(Plugin.HudDeathMarker.Value, "   где остались вещи после смерти");
            GUI.enabled = true;
            FloatSlider("Масштаб HUD", Plugin.UiScale, 0.5f, 3f);
            Plugin.ShowFps.Value = GUILayout.Toggle(Plugin.ShowFps.Value, $" Счётчик кадров ({Plugin.FpsHotkey.Value})");
            Plugin.MuteWhenUnfocused.Value = GUILayout.Toggle(Plugin.MuteWhenUnfocused.Value, " Тишина, когда окно не активно");
            IntSlider("Увеличение скриншота", Plugin.ScreenshotSuperSize, 1, 4);
            Plugin.ZoomEnabled.Value = GUILayout.Toggle(Plugin.ZoomEnabled.Value, $" Приближение ({Plugin.ZoomHotkey.Value}, держать)");
            if (Plugin.ZoomEnabled.Value) FloatSlider("Кратность приближения", Plugin.ZoomFactor, 1.5f, 8f);
            Plugin.DurabilityNumbers.Value = GUILayout.Toggle(Plugin.DurabilityNumbers.Value, " Прочность числом на ячейках");
            if (Plugin.DurabilityNumbers.Value) Plugin.DurabilityAbsolute.Value = GUILayout.Toggle(Plugin.DurabilityAbsolute.Value, "   «осталось/всего» вместо процентов");
            Plugin.DamageNumbers.Value = GUILayout.Toggle(Plugin.DamageNumbers.Value, " Числа урона над существами");
            Plugin.AutoContinue.Value = GUILayout.Toggle(Plugin.AutoContinue.Value, " Сразу продолжать последний мир при запуске (Shift — отмена)");
            SaveCloseButtons();
        }

        private static void SaveCloseButtons()
        {
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Сохранить")) { ConfigWatcher.SaveOwn(); _status = "Настройки сохранены"; }
            if (GUILayout.Button("Закрыть")) _window = false;
            GUILayout.EndHorizontal();
            GUILayout.Label(_status);
        }
        private static void ResetAll()
        {
            Plugin.DayLengthMinutes.Value = 0; Plugin.NightLengthMinutes.Value = 0;
            Plugin.HungerRate.Value = 1f; Plugin.CreatureDamage.Value = 1f; Plugin.CreatureHealth.Value = 1f;
            Plugin.PlayerDamage.Value = 1f; Plugin.GatherSpeed.Value = 1f; Plugin.CraftSpeed.Value = 1f; Plugin.StackSize.Value = 0; Plugin.KeepInventoryOnDeath.Value = false;
        }

        private static void IntSlider(string label, BepInEx.Configuration.ConfigEntry<int> entry, int min, int max)
        {
            GUILayout.Label($"{label}: {entry.Value}");
            entry.Value = Mathf.RoundToInt(GUILayout.HorizontalSlider(entry.Value, min, max));
        }

        private static void FloatSlider(string label, BepInEx.Configuration.ConfigEntry<float> entry, float min, float max)
        {
            GUILayout.Label($"{label}: ×{entry.Value:0.00}");
            float v = GUILayout.HorizontalSlider(entry.Value, min, max);
            entry.Value = Mathf.Round(v * 20f) / 20f; // шаг 0.05
        }
    }
}
