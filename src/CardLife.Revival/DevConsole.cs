using System;
using SRDebugger;

namespace CardLife.Revival
{
    /// <summary>
    /// Этап 3: консоль разработчиков. В игре остался SRDebugger 1.6.2 (Assembly-CSharp-firstpass) с
    /// командами DevTools.ConsoleInterface (SROptions): режим бога, выдача ресурсов, инструментов,
    /// оружия, брони, верстаков, перезагрузка GameData, скрытие интерфейса. Кнопки вызова в релизе нет
    /// (настройки SRDebugger — в ассете). Открываем панель клавишей.
    ///
    /// Права проверяет сервер по флагам учётной записи ([Offline] UserFlags):
    ///   режим бога  — только Dev (GodModeServerEngine.GodModeRequested);
    ///   выдача (Give*) — Dev или GiveInv на неофициальном сервере (GiveInvEngine.InvRequested).
    /// Гости LAN получают флаги None.
    /// </summary>
    internal static class DevConsole
    {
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
    }
}
