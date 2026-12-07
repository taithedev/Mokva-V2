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
        float nextRecorderCheck;
        void Awake() {
            MokraLocalFinger.BindExisting(this);
            if (proxy) proxy.enabled = true;
            if (avatar && proxy) {
                avatar.head = proxy.head;
                avatar.leftHand = avatar.rightHand = null;
                avatar.useLocalFingerInput = true;
            }
        }
        void Start() { recorder = FindObjectOfType<Recorder>(); ApplyOutfit(); }
        void OnEnable() { if (loadout) loadout.Changed += ApplyOutfit; }
        void OnDisable() { if (loadout) loadout.Changed -= ApplyOutfit; }
        void ApplyOutfit() { if (outfit && loadout) outfit.Apply(loadout.Snapshot()); }
        void Update() {
            if (!proxy || (!locomotion && !gorilla) || !proxy.head) return;
            if (!recorder && Time.unscaledTime >= nextRecorderCheck) {
                nextRecorderCheck = Time.unscaledTime + 2; recorder = FindObjectOfType<Recorder>();
            }
            if (face) face.Amplitude = recorder && recorder.IsCurrentlyTransmitting && recorder.LevelMeter != null ? recorder.LevelMeter.CurrentAvgAmp : 0;
        }
        void LateUpdate() {
            if (!proxy || (!locomotion && !gorilla) || !proxy.head) return;
            if (!avatar) return;
            avatar.leftHand = BindHand(true, leftTarget, proxy.LeftContact, proxy.leftHand);
            avatar.rightHand = BindHand(false, rightTarget, proxy.RightContact, proxy.rightHand);
        }
        Transform BindHand(bool left, Transform target, Transform contact, Transform controller) {
            if (!proxy.IsHandTracked(left) || !contact || !controller) return null;
            if (!target) return controller;
            target.SetPositionAndRotation(contact.position, controller.rotation);
            return target;
        }
    }
}
