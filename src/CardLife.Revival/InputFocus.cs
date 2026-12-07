using Rewired;
using UnityEngine;

namespace CardLife.Revival
{
    internal static class InputFocus
    {
        private static bool? _applied;

        public static void Tick()
        {
            if (!Plugin.IgnoreUnfocusedInput.Value)
            {
                if (_applied == false) Set(true);
                _applied = null;
                return;
            }
            if (!ReInput.isReady) return;
            bool focused = Application.isFocused;
            if (_applied == focused) return;
            Set(focused);
            _applied = focused;
        }

        private static void Set(bool enabled)
        {
            if (!ReInput.isReady) return;
            ReInput.controllers.Keyboard.enabled = enabled;
            ReInput.controllers.Mouse.enabled = enabled;
            Plugin.Log.LogInfo(enabled ? "Input: window focused, keyboard/mouse on" : "Input: window unfocused, keyboard/mouse off");
        }
    }
}
