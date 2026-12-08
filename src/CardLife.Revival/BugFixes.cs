using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace CardLife.Revival
{
    internal static class BugFixes
    {
        private static int _creatureRemoveSwallowed, _aiRecycleSwallowed, _shapeSwallowed, _durabilityCreated;

        public static void Apply(Harmony h)
        {
            if (Plugin.CreatureRemoveFix.Value)
            {
                Finalizer(h, "Game.Fauna.CreatureAudioEngine:Remove", nameof(CreatureRemoveFinalizer));

                var agentNode = AccessTools.TypeByName("Game.AI.AIClientAgentNode");
                var remove = agentNode == null ? null : AccessTools.Method("Game.AI.AIClientSpawningEngine:Remove", new[] { agentNode });
                if (remove == null) Plugin.Log.LogError("AIClientSpawningEngine.Remove(AIClientAgentNode) not found");
                else h.Patch(remove, finalizer: new HarmonyMethod(typeof(BugFixes), nameof(AiRecycleFinalizer)));
            }

            if (Plugin.ShapeDrawFix.Value)
            {
                Finalizer(h, "Game.UI.Crafting.GuiCraftingToolDrawingSpaceView:TryBuildShape", nameof(ShapeFinalizer));
            }

            if (Plugin.DurabilitySyncFix.Value) DurabilitySync.Apply(h);
        }

        private static void Finalizer(Harmony h, string method, string finalizer)
        {
            var m = AccessTools.Method(method);
            if (m == null) Plugin.Log.LogError(method + " not found");
            else h.Patch(m, finalizer: new HarmonyMethod(typeof(BugFixes), finalizer));
        }

        private static Exception CreatureRemoveFinalizer(Exception __exception)
        {
            if (__exception is KeyNotFoundException || __exception is NullReferenceException)
            {
                if (_creatureRemoveSwallowed++ < 3)
                    Plugin.Log.LogInfo("CreatureAudioEngine.Remove: creature without data, audio stop skipped (original bug)");
                return null;
            }
            return __exception;
        }

        private static Exception AiRecycleFinalizer(Exception __exception)
        {
            if (__exception is NullReferenceException)
            {
                if (_aiRecycleSwallowed++ < 3)
                    Plugin.Log.LogInfo("AIClientSpawningEngine.Remove: creature object already destroyed, recycle skipped (original bug)");
                return null;
            }
            return __exception;
        }

        private static Exception ShapeFinalizer(Exception __exception, ref bool __result)
        {
            if (__exception is NullReferenceException)
            {
                __result = false;
                if (_shapeSwallowed++ < 3) Plugin.Log.LogInfo("Crafting drawing: shape too small, ignored (original NRE)");
                return null;
            }
            return __exception;
        }

        private static class DurabilitySync
        {
            private static object _engine;
            private static PropertyInfo _entitiesDb;
            private static MethodInfo _tryQuery;
            private static MethodInfo _newItem;
            private static object _group;
            private static readonly HashSet<int> Created = new HashSet<int>();

            public static void Apply(Harmony h)
            {
                var engineType = AccessTools.TypeByName("Game.Durability.Client.DurabilityEngineClient");
                var guiType = AccessTools.TypeByName("Game.Durability.Client.DurabilityGUIEngineClient");
                var nodeType = AccessTools.TypeByName("Game.Durability.Client.DurabilityClientNode") ?? AccessTools.TypeByName("DurabilityClientNode");
                var ext = AccessTools.TypeByName("DEPRECATED_SveltoExtensions");
                if (engineType == null || guiType == null || nodeType == null || ext == null)
                {
                    Plugin.Log.LogError($"Durability fix: types not found (engine={engineType != null} gui={guiType != null} node={nodeType != null} ext={ext != null})");
                    return;
                }
                _entitiesDb = AccessTools.Property(engineType, "entitiesDB");
                _newItem = AccessTools.Method(engineType, "OnServerNotifyNewItem");
                var groupMember = (MemberInfo)AccessTools.Field(ext, "DEPRECATED_GROUP") ?? AccessTools.Property(ext, "DEPRECATED_GROUP");
                _group = groupMember is FieldInfo f ? f.GetValue(null) : (groupMember as PropertyInfo)?.GetValue(null, null);
                var dbType = _entitiesDb?.PropertyType;
                var generic = dbType?.GetMethods().FirstOrDefault(m => m.Name == "TryQueryEntityView" && m.IsGenericMethodDefinition
                    && m.GetParameters().Length == 3 && m.GetParameters()[0].ParameterType == typeof(int));
                _tryQuery = generic?.MakeGenericMethod(nodeType);
                var want = _tryQuery?.GetParameters()[1].ParameterType;
                if (_group != null && want != null && !want.IsInstanceOfType(_group))
                {
                    var cast = _group.GetType().GetMethods(BindingFlags.Public | BindingFlags.Static)
                        .FirstOrDefault(m => m.Name == "op_Implicit" && m.ReturnType == want);
                    _group = cast?.Invoke(null, new[] { _group });
                }
                var guiChange = AccessTools.Method(guiType, "OnServerNotifyChange");
                if (_entitiesDb == null || _newItem == null || _group == null || _tryQuery == null || guiChange == null)
                {
                    Plugin.Log.LogError($"Durability fix: members not found (db={_entitiesDb != null} newItem={_newItem != null} group={_group != null} query={_tryQuery != null} gui={guiChange != null})");
                    return;
                }
                h.Patch(AccessTools.GetDeclaredConstructors(engineType).First(), postfix: new HarmonyMethod(typeof(DurabilitySync), nameof(CtorPostfix)));
                h.Patch(guiChange, prefix: new HarmonyMethod(typeof(DurabilitySync), nameof(GuiChangePrefix)));
            }

            private static void CtorPostfix(object __instance) { _engine = __instance; Created.Clear(); }

            private static bool GuiChangePrefix(object[] __args)
            {
                try
                {
                    if (_engine == null) return true;
                    var data = (DurabilityServerUpdateData)__args[0];
                    var db = _entitiesDb.GetValue(_engine, null);
                    if (db == null) return true;
                    var query = new object[] { data._uniqueID, _group, null };
                    if ((bool)_tryQuery.Invoke(db, query)) return true;
                    if (!Created.Add(data._uniqueID)) return false;
                    _newItem.Invoke(_engine, new object[] { 0, data });
                    if (_durabilityCreated++ < 10)
                        Plugin.Log.LogInfo($"Durability: no client record for item {data._uniqueID}, created from update ({data._durability:0}/{data._maxDurability:0})");
                    return false;
                }
                catch (Exception e)
                {
                    Plugin.Log.LogWarning("Durability fix: " + e.Message);
                    return true;
                }
            }
        }
    }
}
