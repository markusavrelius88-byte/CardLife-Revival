using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace CardLife.Revival
{
    /// <summary>Исправления ошибок оригинала, найденных в логах (каждое отключается в [Fixes]).</summary>
    internal static class BugFixes
    {
        private static int _creatureRemoveSwallowed, _aiRecycleSwallowed, _shapeSwallowed, _durabilityCreated;

        public static void Apply(Harmony h)
        {
            if (Plugin.CreatureRemoveFix.Value)
            {
                // Game.Fauna.CreatureAudioEngine.Remove: отписки StopNotify идут до dataDB.GetValue<CreatureData>(creatureKey);
                // при неизвестном ключе GetValue бросает KeyNotFoundException внутри колбэка удаления Svelto
                // ("Code crashed inside Remove callback"). Гасим только это исключение — пропускается лишь остановка
                // звука блуждания у существа без данных.
                // При выходе из мира (EnginesRoot.Dispose) тот же Remove бросает NullReferenceException на последней строке
                // (EventManager.PostEvent для уже уничтоженного объекта; лог 2026-12-08 02:16): гасим и его — это тоже
                // только остановка звука.
                Finalizer(h, "Game.Fauna.CreatureAudioEngine:Remove", nameof(CreatureRemoveFinalizer));

                // Game.AI.AIClientSpawningEngine.Remove(AIClientAgentNode) → RecycleGameObject → GameObject.SetActive:
                // при выходе из мира (EnginesRoot.Dispose) объект существа уже уничтожен Unity — NullReferenceException
                // внутри колбэка удаления, Svelto прерывает удаление остальных сущностей (17 раз в Logs\client.log).
                // Возвращать в пул уничтоженный объект незачем: гасим только NRE.
                var agentNode = AccessTools.TypeByName("Game.AI.AIClientAgentNode");
                var remove = agentNode == null ? null : AccessTools.Method("Game.AI.AIClientSpawningEngine:Remove", new[] { agentNode });
                if (remove == null) Plugin.Log.LogError("AIClientSpawningEngine.Remove(AIClientAgentNode) not found");
                else h.Patch(remove, finalizer: new HarmonyMethod(typeof(BugFixes), nameof(AiRecycleFinalizer)));
            }

            if (Plugin.ShapeDrawFix.Value)
            {
                // Game.UI.Crafting.GuiCraftingToolDrawingSpaceView.TryBuildShape: если BuildShapeIgnoreHoles не нашёл контур
                // («Unable to find contour: probably the shape is too small»), importedPartShape == null, и следующая строка
                // importedPartShape.holes2D.Clear() бросает NRE из Update рисования. Итог тот же, что задумано для неудачи
                // (flag = false): возвращаем false.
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

        /// <summary>
        /// Прочность. Клиент создаёт запись DurabilityClientNode для предмета только по сообщению DurabilityNewItem
        /// (DurabilityEngineClient.OnServerNotifyNewItem), а обновления DurabilityUpdate для предмета без записи
        /// отбрасывает: DurabilityGUIEngineClient пишет «no durabilityNode on client, but client requested to update uniqueID»
        /// (127 раз в Logs\client.log, одни и те же 7 предметов), DurabilityEngineClient молча ничего не делает — полоса
        /// прочности такого инструмента не меняется.
        /// Гипотеза о причине: DurabilityNewItem для вещей, загруженных из базы при входе (DurabilityEngineServer, загрузка
        /// _durabilityToLoad → SendDurabilityToPlayer), приходит до того, как клиент подписался
        /// (DurabilityEngineClient.Add(DurabilityMessageNode)). Проверка: после исправления ошибка в логе больше не повторяется
        /// для одного uniqueID, а полоса прочности инструмента уменьшается при работе.
        /// Исправление: DurabilityUpdate несёт те же поля, что DurabilityNewItem (uniqueID, durability, maxDurability) —
        /// если записи нет, создаём её штатным методом OnServerNotifyNewItem. Запись появляется после ближайшей
        /// отправки сущностей Svelto, со следующего обновления полоса работает.
        /// </summary>
        private static class DurabilitySync
        {
            private static object _engine;          // DurabilityEngineClient
            private static PropertyInfo _entitiesDb; // IEntitiesDB entitiesDB { private get; set; }
            private static MethodInfo _tryQuery;     // IEntitiesDB.TryQueryEntityView<DurabilityClientNode>(int, ExclusiveGroupStruct, out T)
            private static MethodInfo _newItem;      // OnServerNotifyNewItem(int, DurabilityServerUpdateData)
            private static object _group;            // DEPRECATED_SveltoExtensions.DEPRECATED_GROUP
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
                // DEPRECATED_GROUP — класс ExclusiveGroup; в коде игры он неявно приводится к ExclusiveGroupStruct.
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
                    // Запись уже создана, но ещё не отправлена в базу Svelto (тот же кадр): не дублировать.
                    if (!Created.Add(data._uniqueID)) return false;
                    _newItem.Invoke(_engine, new object[] { 0, data });
                    if (_durabilityCreated++ < 10)
                        Plugin.Log.LogInfo($"Durability: no client record for item {data._uniqueID}, created from update ({data._durability:0}/{data._maxDurability:0})");
                    return false; // без ложной ошибки; полосу обновит следующее сообщение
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
