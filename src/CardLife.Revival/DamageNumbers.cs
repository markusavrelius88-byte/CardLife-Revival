using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace CardLife.Revival
{
    /// <summary>
    /// Всплывающие числа урона над существами ([QoL] DamageNumbers).
    ///
    /// Сервер при уроне по существу (Game.AIRefactor.Obsolete.ObsoleteAIAgentDamageEngine) рассылает
    /// FaunaHealthUpdate с BarUpdate { ownerId = агент, snapTarget/targetValue = новое здоровье }. Клиент обрабатывает
    /// его в Game.UI.WorldHealthBarEngine.OnHealthUpdate(ref BarUpdate): находит WorldHealthBarNode по ownerId и
    /// анимирует полосу над существом. Его компонент IWorldHealthBarInfoComponent даёт worldPosition (место полосы)
    /// и currentShowedAmount (сколько показано сейчас).
    ///
    /// Префикс OnHealthUpdate: разница «было − стало» = урон. «Было» — наше последнее значение для этого агента,
    /// а для первого обновления — currentShowedAmount (полоса ещё не тронута новым значением). Лечение (разница < 0,
    /// например сброс здоровья AgentResetBehaviorEngine) не показываем. Числа рисуются IMGUI в мировой позиции полосы,
    /// всплывают и гаснут за 1.2 с. Удар, который убил, — красным и крупнее.
    /// Видны все попадания по существам рядом, в кооперативе — и чужие (в BarUpdate нет атакующего).
    /// </summary>
    internal static class DamageNumbers
    {
        private struct Floater { public Vector3 Pos; public string Text; public float Born; public bool Kill; public float Jitter; }

        private static readonly List<Floater> Floaters = new List<Floater>();
        private static readonly Dictionary<int, float> LastHealth = new Dictionary<int, float>();
        private static SveltoQuery _query;
        private static FieldInfo _barComponent;
        private static PropertyInfo _worldPos, _shown;
        private static GUIStyle _style;
        private static int _errors;

        public static void Apply(Harmony h)
        {
            var engine = AccessTools.TypeByName("Game.UI.WorldHealthBarEngine");
            var target = AccessTools.Method(engine, "OnHealthUpdate");
            var node = AccessTools.TypeByName("Game.UI.WorldHealthBarNode") ?? AccessTools.TypeByName("WorldHealthBarNode");
            if (target == null || node == null) { Plugin.Log.LogError("DamageNumbers: WorldHealthBarEngine.OnHealthUpdate/WorldHealthBarNode not found"); return; }
            _query = SveltoQuery.Create(engine, node);
            _barComponent = AccessTools.Field(node, "worldHealthBarComponent");
            if (_query == null || _barComponent == null) { Plugin.Log.LogError("DamageNumbers: entitiesDB query/worldHealthBarComponent not found"); return; }
            _worldPos = AccessTools.Property(_barComponent.FieldType, "worldPosition");
            _shown = AccessTools.Property(_barComponent.FieldType, "currentShowedAmount");
            h.Patch(target, prefix: new HarmonyMethod(typeof(DamageNumbers), nameof(Prefix)));
        }

        private static void Prefix(object __instance, object[] __args)
        {
            if (!Plugin.DamageNumbers.Value) return;
            try
            {
                object update = __args[0];
                var t = update.GetType();
                int id = (int)AccessTools.Field(t, "ownerId").GetValue(update);
                bool snap = (bool)AccessTools.Field(t, "hasSnap").GetValue(update);
                float value = (float)AccessTools.Field(t, snap ? "snapTarget" : "targetValue").GetValue(update);

                object nodeView = _query.TryGet(__instance, id);
                if (nodeView == null) return;
                object bar = _barComponent.GetValue(nodeView);
                if (bar == null) return;

                float before = LastHealth.TryGetValue(id, out var last) ? last : (float)_shown.GetValue(bar, null);
                LastHealth[id] = value;
                float damage = before - value;
                if (damage < 0.5f) return;
                Floaters.Add(new Floater
                {
                    Pos = (Vector3)_worldPos.GetValue(bar, null),
                    Text = Mathf.RoundToInt(damage).ToString(),
                    Born = Time.unscaledTime,
                    Kill = value <= 0f,
                    Jitter = UnityEngine.Random.Range(-25f, 25f),
                });
                if (value <= 0f) LastHealth.Remove(id);
                if (Floaters.Count > 40) Floaters.RemoveAt(0);
            }
            catch (Exception e)
            {
                if (_errors++ < 3) Plugin.Log.LogWarning("DamageNumbers: " + e.GetType().Name + ": " + e.Message);
            }
        }

        /// <summary>Для автотеста: показать число в точке перед камерой.</summary>
        public static void Spawn(Vector3 pos, int damage, bool kill) =>
            Floaters.Add(new Floater { Pos = pos, Text = damage.ToString(), Born = Time.unscaledTime, Kill = kill });

        public static void OnGUI()
        {
            if (Floaters.Count == 0 || Event.current.type != EventType.Repaint) return;
            var cam = Camera.main;
            if (cam == null) return;
            if (_style == null) _style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            float scale = Screen.height / 1080f;
            float now = Time.unscaledTime;
            Floaters.RemoveAll(f => now - f.Born > 1.2f);
            foreach (var f in Floaters)
            {
                var sp = cam.WorldToScreenPoint(f.Pos);
                if (sp.z <= 0f) continue;
                float age = (now - f.Born) / 1.2f;
                float x = sp.x + f.Jitter * scale, y = Screen.height - sp.y - age * 70f * scale;
                _style.fontSize = Mathf.RoundToInt((f.Kill ? 34 : 26) * scale * (1f + 0.25f * Mathf.Max(0f, 0.2f - age) / 0.2f));
                var rect = new Rect(x - 80, y - 25, 160, 50);
                var alpha = 1f - Mathf.Clamp01((age - 0.6f) / 0.4f);
                _style.normal.textColor = new Color(0f, 0f, 0f, alpha * 0.85f);
                GUI.Label(new Rect(rect.x + 2, rect.y + 2, rect.width, rect.height), f.Text, _style);
                _style.normal.textColor = f.Kill ? new Color(1f, 0.3f, 0.25f, alpha) : new Color(1f, 0.9f, 0.3f, alpha);
                GUI.Label(rect, f.Text, _style);
            }
        }
    }

    /// <summary>
    /// entitiesDB.TryQueryEntityView&lt;TNode&gt;(id, DEPRECATED_SveltoExtensions.DEPRECATED_GROUP, out node) через рефлексию —
    /// так игра сама ищет узлы по id во всех «старых» движках (см. DurabilityGUIEngineClient, WorldHealthBarEngine).
    /// DEPRECATED_GROUP приводится к типу параметра через op_Implicit, как в BugFixes.DurabilitySync.
    /// </summary>
    internal sealed class SveltoQuery
    {
        private PropertyInfo _db;
        private MethodInfo _try;
        private object _group;

        public static SveltoQuery Create(Type engine, Type node)
        {
            var q = new SveltoQuery { _db = AccessTools.Property(engine, "entitiesDB") };
            var ext = AccessTools.TypeByName("DEPRECATED_SveltoExtensions");
            if (q._db == null || ext == null) return null;
            var member = (MemberInfo)AccessTools.Field(ext, "DEPRECATED_GROUP") ?? AccessTools.Property(ext, "DEPRECATED_GROUP");
            q._group = member is FieldInfo f ? f.GetValue(null) : (member as PropertyInfo)?.GetValue(null, null);
            var generic = q._db.PropertyType.GetMethods().FirstOrDefault(m => m.Name == "TryQueryEntityView" && m.IsGenericMethodDefinition
                && m.GetParameters().Length == 3 && m.GetParameters()[0].ParameterType == typeof(int));
            q._try = generic?.MakeGenericMethod(node);
            var want = q._try?.GetParameters()[1].ParameterType;
            if (q._group != null && want != null && !want.IsInstanceOfType(q._group))
            {
                var cast = q._group.GetType().GetMethods(BindingFlags.Public | BindingFlags.Static)
                    .FirstOrDefault(m => m.Name == "op_Implicit" && m.ReturnType == want);
                q._group = cast?.Invoke(null, new[] { q._group });
            }
            return q._try != null && q._group != null ? q : null;
        }

        public object TryGet(object engine, int id)
        {
            var db = _db.GetValue(engine, null);
            if (db == null) return null;
            var args = new object[] { id, _group, null };
            return (bool)_try.Invoke(db, args) ? args[2] : null;
        }
    }
}
