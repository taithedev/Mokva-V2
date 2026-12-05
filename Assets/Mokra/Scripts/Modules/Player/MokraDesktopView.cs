using UnityEngine;
using UnityEngine.XR;
using UnityEngine.InputSystem;

namespace Mokra {
    [RequireComponent(typeof(MokraPlayer), typeof(Rigidbody))]
    public sealed class MokraDesktopView : MonoBehaviour {
        public float mouseSensitivity = .125f;
        public float keyTurnSpeed = 110f;
        MokraPlayer player;
        Rigidbody body;
        float yaw, pitch;
        bool aiming;

        void Awake() {
            if(!Application.isEditor){enabled=false;return;}
            player = GetComponent<MokraPlayer>();
            body = GetComponent<Rigidbody>();
        }

        void Update() {
            if ((player&&player.VRActive) || !player.head || !Application.isFocused) { StopAiming(); return; }
            bool look = !MokraInput.EditingText && Mouse.current != null && Mouse.current.rightButton.isPressed;
            if (look && !aiming) {
                aiming = true;
                Cursor.lockState = CursorLockMode.Locked;
            } else if (!look) StopAiming();

            if(MokraInput.EditingText){yaw=0;return;}
            float keyboardYaw = (MokraInput.Held(Key.RightArrow) ? 1 : 0) - (MokraInput.Held(Key.LeftArrow) ? 1 : 0);
            float keyboardPitch = (MokraInput.Held(Key.DownArrow) ? 1 : 0) - (MokraInput.Held(Key.UpArrow) ? 1 : 0);
            yaw += keyboardYaw * keyTurnSpeed * Time.deltaTime;
            pitch += keyboardPitch * keyTurnSpeed * Time.deltaTime;
            if (aiming) {
                var delta = Mouse.current.delta.ReadValue() * mouseSensitivity;
                yaw += delta.x;
                pitch -= delta.y;
            }
            pitch = Mathf.Clamp(pitch, -75f, 75f);
            player.head.localRotation = Quaternion.Euler(pitch, 0, 0);
        }

        void FixedUpdate() {
            if ((player&&player.VRActive) || MokraInput.EditingText || Mathf.Abs(yaw) < .001f) return;
            body.MoveRotation(body.rotation * Quaternion.Euler(0,yaw,0));
            yaw = 0;
        }

        void OnApplicationFocus(bool focused) { if (!focused) StopAiming(); }
        void OnDisable() => StopAiming();

        void StopAiming() {
            if (!aiming) return;
            aiming = false;
            Cursor.lockState = CursorLockMode.None;
        }
    }
}
