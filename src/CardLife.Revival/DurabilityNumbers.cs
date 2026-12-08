using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace CardLife.Revival
{
    /// <summary>
    /// Прочность числом на ячейках инвентаря и панели быстрого доступа ([QoL] DurabilityNumbers).
    ///
    /// Полосу прочности рисует Game.Durability.Client.DurabilityGUIEngineClient.SetBarAndColors
    /// (private static, (DurabilityClientNode, DragAndDropCellNode)): доля = durability.value / durabilityMax,
    /// результат уходит в DragAndDropCell.durabilityBarFillPercentage (масштаб "Durability_Bar" по X).
    /// Контейнер полосы — поле DragAndDropCell.DurabilityContainer: игра включает и выключает его через
    /// durabilityCanvasActivator (у предметов без прочности он скрыт). Наш текст — дочерний объект этого
    /// контейнера, поэтому скрывается вместе с полосой без отдельной логики.
    /// </summary>
    internal static class DurabilityNumbers
    {
        private const string LabelName = "RevivalDurabilityText";
        private static FieldInfo _container, _bar;
        private static FieldInfo _nodeDurability, _cellDurability;
        private static PropertyInfo _durabilityValue, _durabilityMax, _obsValue;
        private static Font _font;
        private static int _errors, _logged;
        private static MethodInfo _screenOpened;
        private static object _inventoryScreen;
        private static WeakReference _engine;
        private static float _nextRefresh;

        private static void ActivatorPostfix(Component __instance, bool value)
        {
            var t = __instance.transform.Find(LabelName);
            if (t != null) t.gameObject.SetActive(value && Plugin.DurabilityNumbers.Value);
        }

        private static void CtorPostfix(object __instance) => _engine = new WeakReference(__instance);

        /// <summary>Из Plugin.Update (клиент).</summary>
        public static void Tick()
        {
            if (!Plugin.DurabilityNumbers.Value || _engine == null || Time.unscaledTime < _nextRefresh) return;
            _nextRefresh = Time.unscaledTime + 2f;
            var engine = _engine.Target;
            if (engine == null || GameObject.FindWithTag("LocalPlayer") == null) return;
            try { _screenOpened.Invoke(engine, new[] { (object)0, _inventoryScreen }); }
            catch (Exception e)
            {
                // Движок ещё не готов (entitiesDB == null до Ready) — молча ждём следующего раза.
                if (!(e.InnerException is NullReferenceException) && _errors++ < 3) Plugin.Log.LogWarning("DurabilityNumbers refresh: " + (e.InnerException ?? e).Message);
            }
        }

        public static void Apply(Harmony h)
        {
            var target = AccessTools.Method(AccessTools.TypeByName("Game.Durability.Client.DurabilityGUIEngineClient"), "SetBarAndColors");
            var cell = AccessTools.TypeByName("Game.UI.DragAndDrop.DragAndDropCell");
            if (target == null || cell == null) { Plugin.Log.LogError("DurabilityNumbers: SetBarAndColors/DragAndDropCell not found"); return; }
            _container = AccessTools.Field(cell, "DurabilityContainer");
            _bar = AccessTools.Field(cell, "DurabilityBar");
            h.Patch(target, postfix: new HarmonyMethod(typeof(DurabilityNumbers), nameof(Postfix)));
            var activator = AccessTools.PropertySetter(cell, "durabilityCanvasActivator");
            if (activator != null) h.Patch(activator, postfix: new HarmonyMethod(typeof(DurabilityNumbers), nameof(ActivatorPostfix)));

            // Полосы на панели быстрого доступа игра обновляет только при открытии инвентаря
            // (OnScreenWasOpened(_, GuiScreenId.InventoryScreen) → SetCell для всех ячеек с предметом) и при
            // перетаскивании. Новый инструмент на панели остаётся без полосы, пока инвентарь не открыт (замечено
            // автотестом 2026-12-08). Захватываем экземпляр движка и раз в 2 с вызываем тот же метод.
            var engine = AccessTools.TypeByName("Game.Durability.Client.DurabilityGUIEngineClient");
            _screenOpened = AccessTools.Method(engine, "OnScreenWasOpened");
            var screenEnum = AccessTools.TypeByName("GuiScreenId") ?? _screenOpened?.GetParameters()[1].ParameterType;
            if (_screenOpened != null && screenEnum != null && Enum.IsDefined(screenEnum, "InventoryScreen"))
            {
                _inventoryScreen = Enum.Parse(screenEnum, "InventoryScreen");
                foreach (var ctor in AccessTools.GetDeclaredConstructors(engine))
                    h.Patch(ctor, postfix: new HarmonyMethod(typeof(DurabilityNumbers), nameof(CtorPostfix)));
            }
            else Plugin.Log.LogWarning("DurabilityNumbers: OnScreenWasOpened/GuiScreenId.InventoryScreen not found, hotbar refresh off");
        }

        // Параметры по позиции: (DurabilityClientNode c_durabilityClientNode, DragAndDropCellNode c_dragAndDropNode).
        // Узлы Svelto хранят компоненты в публичных полях; свойства берём у типа поля (интерфейса), а не у
        // реализации: реализации могут быть явными (explicit interface implementation).
        private static void Postfix(object __0, object __1)
        {
            if (!Plugin.DurabilityNumbers.Value || __0 == null || __1 == null) return;
            try
            {
                if (_nodeDurability == null)
                {
                    _nodeDurability = AccessTools.Field(__0.GetType(), "durabilityComponent") ?? throw new MissingFieldException("DurabilityClientNode.durabilityComponent");
                    _durabilityValue = AccessTools.Property(_nodeDurability.FieldType, "durability");
                    _durabilityMax = AccessTools.Property(_nodeDurability.FieldType, "durabilityMax");
                    _cellDurability = AccessTools.Field(__1.GetType(), "durabilityComponent") ?? throw new MissingFieldException("DragAndDropCellNode.durabilityComponent");
                }
                object dc = _nodeDurability.GetValue(__0);
                if (dc == null) return;
                object obs = _durabilityValue.GetValue(dc, null); // ObsoleteDispatchOnSet<float>
                if (_obsValue == null) _obsValue = AccessTools.Property(obs.GetType(), "value");
                float value = Convert.ToSingle(_obsValue.GetValue(obs, null));
                float max = Convert.ToSingle(_durabilityMax.GetValue(dc, null));

                if (!(_cellDurability.GetValue(__1) is Component cell)) return;
                var container = _container?.GetValue(cell) as GameObject;
                if (container == null) return;

                var label = Label(container, cell);
                int pct = max > 0f ? Mathf.Clamp(Mathf.RoundToInt(value / max * 100f), 0, 100) : 0;
                label.text = Plugin.DurabilityAbsolute.Value ? $"{Mathf.CeilToInt(value)}/{Mathf.RoundToInt(max)}" : pct + "%";
                label.color = pct <= 15 ? new Color(1f, 0.45f, 0.4f) : Color.white;
                if (_logged++ < 1)
                {
                    var r = (RectTransform)label.transform;
                    Plugin.Log.LogInfo($"DurabilityNumbers: {cell.name} {value}/{max} -> '{label.text}' size {label.fontSize} active={label.gameObject.activeInHierarchy} rect={r.rect} pos={r.position} canvas={(label.canvas != null ? label.canvas.name : "null")} font={(label.font != null ? label.font.name : "null")} container={container.name}/{container.activeInHierarchy} sibling={r.GetSiblingIndex()}/{cell.transform.childCount}");
                }
            }
            catch (Exception e)
            {
                if (_errors++ < 3) Plugin.Log.LogWarning("DurabilityNumbers: " + e.GetType().Name + ": " + e.Message);
            }
        }
        // Текст — дочерний объект самой ячейки (последний, поверх иконки): у контейнера полосы может быть маска,
        // которая обрезает всё выше полосы. Видимость синхронизируем с контейнером в постфиксе сеттера
        // DragAndDropCell.durabilityCanvasActivator.
        private static Text Label(GameObject container, Component cell)
        {
            var t = cell.transform.Find(LabelName);
            if (t != null) { t.gameObject.SetActive(container.activeSelf); t.SetAsLastSibling(); return t.GetComponent<Text>(); }

            var go = new GameObject(LabelName, typeof(RectTransform));
            go.layer = cell.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(cell.transform, false);
            rt.SetAsLastSibling();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            // Ячейка в единицах своего холста большая (170×170 у панели быстрого доступа), поэтому размер шрифта —
            // от высоты ячейки, а не в пикселях. Высота полосы и ячейки в разных окнах разная.
            float cellH = (cell.transform as RectTransform)?.rect.height ?? 170f;
            int fontSize = Mathf.Clamp(Mathf.RoundToInt(cellH * 0.22f), 10, 64);
            rt.sizeDelta = new Vector2(-cellH * 0.06f, fontSize * 1.2f);
            rt.anchoredPosition = new Vector2(0f, cellH * 0.08f);

            var text = go.AddComponent<Text>();
            text.font = _font ?? (_font = FindFont(cell));
            text.fontSize = fontSize;
            text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.LowerRight;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            // Высота строки NotoSans ≈ 1.35 × размер: при Truncate строка выше поля не рисуется совсем.
            text.verticalOverflow = VerticalWrapMode.Overflow;
            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
            outline.effectDistance = new Vector2(fontSize / 14f, -fontSize / 14f);
            return text;
        }

        // Шрифт как у надписей самой ячейки (число предметов), иначе встроенный Arial.
        private static Font FindFont(Component cell)
        {
            foreach (var t in cell.GetComponentsInChildren<Text>(true))
                if (t.font != null && t.name == "Counter") return t.font; // число предметов в ячейке
            foreach (var t in cell.GetComponentsInChildren<Text>(true))
                if (t.font != null && t.name != LabelName) return t.font;
            return Resources.GetBuiltinResource<Font>("Arial.ttf");
        }
    }
}
