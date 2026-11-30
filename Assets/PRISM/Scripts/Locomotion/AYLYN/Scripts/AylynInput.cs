using UnityEngine;
using UnityEngine.InputSystem;

namespace Prism.Locomotion.AYLYN {
    internal static class AylynInput {
        #region Keyboard
        static KeyControlKey Lookup(KeyCode code) => new KeyControlKey(code);
        readonly struct KeyControlKey {
            readonly UnityEngine.InputSystem.Controls.KeyControl control;
            public KeyControlKey(KeyCode code) {
                Key key;
                switch(code) {
                    case KeyCode.LeftControl: key=Key.LeftCtrl; break;
                    case KeyCode.LeftShift: key=Key.LeftShift; break;
                    default: if(!System.Enum.TryParse(code.ToString(),out key)) key=Key.None; break;
                }
                control=Keyboard.current!=null && key!=Key.None ? Keyboard.current[key] : null;
            }
            public bool Held => control!=null && control.isPressed;
            public bool Pressed => control!=null && control.wasPressedThisFrame;
        }
        public static bool GetKey(KeyCode code) => Lookup(code).Held;
        public static bool GetKeyDown(KeyCode code) => Lookup(code).Pressed;
        #endregion
        #region Axes
        public static float GetAxisRaw(string axis) {
            switch(axis) {
                case "Horizontal": return (GetKey(KeyCode.D)?1:0)-(GetKey(KeyCode.A)?1:0);
                case "Vertical": return (GetKey(KeyCode.W)?1:0)-(GetKey(KeyCode.S)?1:0);
                default:return GetAxis(axis);
            }
        }
        public static float GetAxis(string axis) {
            if(axis=="Mouse X")return Mouse.current!=null?Mouse.current.delta.ReadValue().x*.1f:0;
            if(axis=="Mouse Y")return Mouse.current!=null?Mouse.current.delta.ReadValue().y*.1f:0;
            return axis=="Horizontal" || axis=="Vertical" ? GetAxisRaw(axis) : 0;
        }
        public static bool GetMouseButtonDown(int button) => Mouse.current!=null && (button==0?Mouse.current.leftButton.wasPressedThisFrame:button==1?Mouse.current.rightButton.wasPressedThisFrame:Mouse.current.middleButton.wasPressedThisFrame);
        #endregion
    }
}
