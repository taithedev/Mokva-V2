using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Mokra {
    internal static class MokraInput {
        internal static bool EditingText => MokraWardrobe.HasDesktopEntry || MokraOSMenu.IsOpen;
        internal static bool Down(Key key) => !EditingText && key != Key.None && Keyboard.current != null && Keyboard.current[key].wasPressedThisFrame;
        internal static bool Held(Key key) => !EditingText && key != Key.None && Keyboard.current != null && Keyboard.current[key].isPressed;

        internal static Key FromLegacy(KeyCode code) {
            if (code >= KeyCode.Alpha0 && code <= KeyCode.Alpha9)
                return Key.Digit0 + (code - KeyCode.Alpha0);
            if (code >= KeyCode.Keypad0 && code <= KeyCode.Keypad9)
                return Key.Numpad0 + (code - KeyCode.Keypad0);
            if (code == KeyCode.Return) return Key.Enter;
            return Enum.TryParse(code.ToString(), out Key key) ? key : Key.None;
        }
    }
}
