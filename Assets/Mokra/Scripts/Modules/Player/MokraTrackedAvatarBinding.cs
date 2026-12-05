using UnityEngine;
using Photon.Voice.Unity;

namespace Mokra {
    // Tracking(-200) -> locomotion(0) -> player grab(20) -> IK targets(60) -> avatar(100) -> network(300).
    [DefaultExecutionOrder(60)]
    public sealed class MokraTrackedAvatarBinding : MonoBehaviour {
        public Prism.Locomotion.AYLYN.AYLYN locomotion;
        public GorillaLocomotion.Player gorilla;
        public MokraPlayer proxy;
        public MokraAvatar avatar;
        public Transform leftTarget, rightTarget;
        public MokraFacialAnimation face;
        public MokraLoadout loadout;
        public MokraCosmeticDisplay outfit;
        [Range(1, 2)] public float desktopEyeHeight = 1.6f;
        Recorder recorder;
        MokraXRTracking tracking;
        float nextRecorderCheck;
        bool modeSet, desktopConfigured;
        void Awake() {
            tracking = GetComponent<MokraXRTracking>();
            MokraLocalFinger.BindExisting(this);
            if (proxy) proxy.enabled = true;
            if (avatar && proxy) {
                avatar.head = proxy.head;
                avatar.leftHand = leftTarget ? leftTarget : proxy.leftHand;
                avatar.rightHand = rightTarget ? rightTarget : proxy.rightHand;
                avatar.useLocalFingerInput = true;
            }
        }
        void Start() { recorder = FindObjectOfType<Recorder>(); ApplyOutfit(); }
        void OnEnable() { if (loadout) loadout.Changed += ApplyOutfit; }
        void OnDisable() { if (loadout) loadout.Changed -= ApplyOutfit; }
        void ApplyOutfit() { if (outfit && loadout) outfit.Apply(loadout.Snapshot()); }
        void Update() {
            if (!proxy || (!locomotion && !gorilla) || !proxy.head) return;
            bool desktop = !(tracking ? tracking.VRActive : UnityEngine.XR.XRSettings.isDeviceActive);
            if(locomotion&&locomotion.enabled)locomotion.desktopInputBlocked = MokraInput.EditingText;
            if (!modeSet || desktopConfigured != desktop) {
                modeSet = true; desktopConfigured = desktop;
                if (desktop) {
                    var space = tracking && tracking.trackingSpace ? tracking.trackingSpace : proxy.head.parent;
                    proxy.head.SetPositionAndRotation(space.TransformPoint(Vector3.up * desktopEyeHeight), space.rotation);
                    proxy.CaptureExternalSpawn();
                }
                if(gorilla)gorilla.InitializeValues();else if(locomotion)locomotion.SynchronizeTrackingState();
            }
            if (!recorder && Time.unscaledTime >= nextRecorderCheck) {
                nextRecorderCheck = Time.unscaledTime + 2; recorder = FindObjectOfType<Recorder>();
            }
            if (face) face.Amplitude = recorder && recorder.IsCurrentlyTransmitting && recorder.LevelMeter != null ? recorder.LevelMeter.CurrentAvgAmp : 0;
        }
        void LateUpdate() {
            if (!proxy || (!locomotion && !gorilla) || !proxy.head) return;
            // Desktop simulation never runs when an XR device is active, including tracking loss.
            if (!(tracking ? tracking.VRActive : UnityEngine.XR.XRSettings.isDeviceActive)) {
                proxy.leftHand.SetPositionAndRotation(proxy.head.TransformPoint(new Vector3(-.32f, -.4f, .48f)), proxy.head.rotation);
                proxy.rightHand.SetPositionAndRotation(proxy.head.TransformPoint(new Vector3(.32f, -.4f, .48f)), proxy.head.rotation);
            }
            if (leftTarget && proxy.LeftContact) leftTarget.SetPositionAndRotation(proxy.LeftContact.position, proxy.leftHand.rotation);
            if (rightTarget && proxy.RightContact) rightTarget.SetPositionAndRotation(proxy.RightContact.position, proxy.rightHand.rotation);
        }
    }
}
