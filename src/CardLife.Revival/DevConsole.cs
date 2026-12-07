using System;
using SRDebugger;
using UnityEngine;

namespace CardLife.Revival
{
    /// <summary>
    /// Этап 3: консоль разработчиков. В игре остался SRDebugger 1.6.2 (Assembly-CSharp-firstpass) с
    /// командами DevTools.ConsoleInterface (SROptions): режим бога, выдача ресурсов, инструментов,
    /// оружия, брони, верстаков, перезагрузка GameData, скрытие интерфейса. Кнопки вызова в релизе нет
    /// (настройки SRDebugger — в ассете). Открываем панель клавишей.
    ///
    /// В мире игра держит курсор захваченным (lockState Locked): клики уходят в центр экрана и до кнопок
    /// панели не доходят (проверено). Пока панель открыта, освобождаем курсор в LateUpdate (после
    /// движков игры), при закрытии возвращаем прежнее состояние.
    ///
    /// Права проверяет сервер по флагам учётной записи ([Offline] UserFlags):
    ///   режим бога  — только Dev (GodModeServerEngine.GodModeRequested);
    ///   выдача (Give*) — Dev или GiveInv на неофициальном сервере (GiveInvEngine.InvRequested).
    /// Гости LAN получают флаги None.
    /// </summary>
    internal static class DevConsole
    {
        /// <summary>
        /// Game.Utilities.EventSystemEngine каждый кадр снимает фокус с EventSystem (EventSystemCL.MockNotInFocus),
        /// если не открыт игровой интерфейс: UI не получает нажатий. Панель SRDebugger игра не учитывает —
        /// пока она открыта, этот вызов пропускаем.
        /// </summary>
        public static void Apply(HarmonyLib.Harmony h)
        {
            if (!Plugin.ConsoleEnabled.Value) return;
            var m = HarmonyLib.AccessTools.Method(HarmonyLib.AccessTools.TypeByName("EventSystemCL"), "MockNotInFocus");
            if (m != null) h.Patch(m, prefix: new HarmonyLib.HarmonyMethod(typeof(DevConsole), nameof(MockNotInFocusPrefix)));
            else Plugin.Log.LogWarning("EventSystemCL.MockNotInFocus not found: console buttons may not react in the world");
        }

        private static bool MockNotInFocusPrefix()
        {
            try { return !(SRDebug.Instance != null && SRDebug.Instance.IsDebugPanelVisible); }
            catch { return true; }
        }

        private static bool _cursorFreed;
        private static CursorLockMode _savedLock;
        private static bool _savedVisible;

        public static void Tick()
        {
            if (!Plugin.ConsoleEnabled.Value || !Plugin.ConsoleHotkey.Value.IsDown()) return;
            try
            {
                var debug = SRDebug.Instance;
                if (debug.IsDebugPanelVisible) debug.HideDebugPanel();
                else debug.ShowDebugPanel(DefaultTabs.Options, false);
            }
            catch (Exception e) { Plugin.Log.LogError("Console: cannot open SRDebugger panel: " + e.Message); }
        }

        /// <summary>Из Plugin.LateUpdate.</summary>
        public static void LateTick()
        {
            if (!Plugin.ConsoleEnabled.Value) return;
            bool visible;
            try { visible = SRDebug.Instance != null && SRDebug.Instance.IsDebugPanelVisible; }
            catch { return; }

            if (visible)
            {
                if (!_cursorFreed)
                {
                    _savedLock = Cursor.lockState;
                    _savedVisible = Cursor.visible;
                    _cursorFreed = true;
                }
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                // Фокус мог быть снят до открытия панели — возвращаем (тем же методом, что игра для своих окон).
                if (UnityEngine.EventSystems.EventSystem.current is EventSystemCL es0 && !es0.isFocused) es0.MockFocus();
                if (Plugin.DebugLog.Value && Time.frameCount % 120 == 0)
                {
                    var es = UnityEngine.EventSystems.EventSystem.current;
                    Plugin.Log.LogInfo($"Console panel: eventSystem={es?.GetType().Name}/{es?.name} focused={es?.isFocused} " +
                                       $"module={es?.currentInputModule?.GetType().FullName} lock={Cursor.lockState} " +
                                       $"all={UnityEngine.Object.FindObjectsOfType<UnityEngine.EventSystems.EventSystem>().Length} mouseDown={Input.GetMouseButton(0)}");
                }
            }
            else if (_cursorFreed)
            {
                _cursorFreed = false;
                Cursor.lockState = _savedLock;
                Cursor.visible = _savedVisible;
            }
        }
    }
}
