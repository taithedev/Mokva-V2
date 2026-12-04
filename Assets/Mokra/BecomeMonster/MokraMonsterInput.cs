using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Mokra {
    internal sealed class MokraMonsterInput {
        readonly Dictionary<MokraLocalFinger, bool> held = new Dictionary<MokraLocalFinger, bool>();
        readonly Dictionary<MokraLocalFinger, Vector3> previous = new Dictionary<MokraLocalFinger, Vector3>();
        MokraLocalFinger[] fingers;
        float nextFind, nextPress;
        public void Read(MokraMonsterPanel panel, Camera camera, float reach, LayerMask obstruction) {
            int hover = -1;
            if (fingers == null || Time.unscaledTime >= nextFind) { fingers = Object.FindObjectsOfType<MokraLocalFinger>(); nextFind = Time.unscaledTime + 2; }
            foreach (var finger in fingers) {
                if (!finger) continue;
                bool valid = MokraLocalFinger.Accept(finger.GetComponent<Collider>(), out _);
                var point = finger.GetComponent<Collider>().bounds.center;
                int hit = valid ? panel.Touch(point) : -1;
                if (valid && hit < 0 && previous.TryGetValue(finger, out var from)) hit = panel.SweepTouch(from, point);
                previous[finger] = point;
                bool touching = hit >= 0; held.TryGetValue(finger, out bool wasHeld);
                if (touching) hover = hit;
                if (touching && !wasHeld && Time.unscaledTime >= nextPress) {
                    nextPress = Time.unscaledTime + .25f;
                    if (panel.Press(hit)) MokraHaptics.Pulse(finger.left, .2f, .04f);
                }
                held[finger] = touching;
            }
            if (!UnityEngine.XR.XRSettings.isDeviceActive && camera && Mouse.current != null) {
                var mouse = Mouse.current;
                hover = panel.Point(camera.ScreenPointToRay(mouse.position.ReadValue()), reach, obstruction);
                if (!mouse.rightButton.isPressed && mouse.leftButton.wasPressedThisFrame && Time.unscaledTime >= nextPress) { nextPress = Time.unscaledTime + .25f; panel.Press(hover); }
            }
            panel.Hover(hover); panel.Animate();
        }
    }
}
