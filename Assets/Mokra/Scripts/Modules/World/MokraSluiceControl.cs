using UnityEngine;
using Key = UnityEngine.InputSystem.Key;
using UnityEngine.XR;

namespace Mokra {
    public sealed class MokraSluiceControl : MonoBehaviour {
        public MokraPlayer player;
        public Transform gate;
        public Transform handle;
        public Renderer[] statusLamps;
        public Material closedSignal, openSignal;
        public float raiseBy = 2.65f;
        public float moveSeconds = 1.5f;
        bool open, leftHeld, rightHeld;
        Vector3 closedPosition;
        float progress;

        void Awake() {
            if (gate) closedPosition = gate.localPosition;
            if (!player) player = FindObjectOfType<MokraPlayer>();
            SetSignals();
        }

        void Update() {
            if (!player || !handle || !gate) return;
            if (player.TrackingReady) {
                bool left = Near(player.leftHand, .24f) && Pressed(XRNode.LeftHand);
                bool right = Near(player.rightHand, .24f) && Pressed(XRNode.RightHand);
                if ((left && !leftHeld) || (right && !rightHeld)) Activate();
                leftHeld = left;
                rightHeld = right;
            } else if (MokraInput.Down(Key.T) && Near(player.head, 2.4f)) Activate();
            progress = Mathf.MoveTowards(progress, open ? 1f : 0f, Time.deltaTime / Mathf.Max(.1f, moveSeconds));
            if (progress < 1f)
                gate.localPosition = closedPosition + Vector3.up * (raiseBy * Mathf.SmoothStep(0, 1, progress));
            else if (gate.gameObject.activeSelf) gate.gameObject.SetActive(false);
        }

        bool Near(Transform part, float radius) => part && Vector3.SqrMagnitude(part.position - handle.position) < radius * radius;

        static bool Pressed(XRNode node) =>
            InputDevices.GetDeviceAtXRNode(node).TryGetFeatureValue(CommonUsages.primaryButton, out var pressed) && pressed;

        public void Activate() {
            if (open) return;
            open = true;
            handle.localRotation *= Quaternion.Euler(50, 0, 0);
            SetSignals();
        }

        void SetSignals() {
            if (statusLamps == null) return;
            foreach (var lamp in statusLamps) if (lamp) lamp.sharedMaterial = open ? openSignal : closedSignal;
        }
    }
}
