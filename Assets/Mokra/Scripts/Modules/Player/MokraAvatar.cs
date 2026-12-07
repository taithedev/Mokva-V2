using System;
using UnityEngine;
using UnityEngine.XR;

namespace Mokra {
    [DefaultExecutionOrder(100), DisallowMultipleComponent]
    public sealed class MokraAvatar : MonoBehaviour {
        [Serializable]
        public sealed class Chain {
            public Transform upper, lower, tip, target, pole;
            public Vector3 rotationOffset;
            [NonSerialized] public float upperLength, lowerLength;
            [NonSerialized] public Quaternion tipOffset;
            [NonSerialized] public Quaternion upperRest, lowerRest, tipRest;
            [NonSerialized] public Vector3 lowerOffset, tipPosition;
            public bool Ready => upper && lower && tip && upperLength > .001f && lowerLength > .001f;
            public void Initialize() {
                if (!upper || !lower || !tip) return;
                upperLength = Vector3.Distance(upper.position, lower.position);
                lowerLength = Vector3.Distance(lower.position, tip.position);
                tipOffset = Quaternion.identity;
                upperRest = upper.localRotation;
                lowerRest = lower.localRotation;
                tipRest = tip.localRotation;
                lowerOffset = lower.localPosition;
                tipPosition = tip.localPosition;
            }
        }
        [Serializable]
        public sealed class Finger {
            public Transform[] bones = Array.Empty<Transform>();
            [Range(0, 5)] public int channel;
            public Vector3 axis = Vector3.right;
            public float curlDegrees = 75;
            [NonSerialized] public Quaternion[] rest;
            public void Initialize() {
                rest = new Quaternion[bones.Length];
                for (int i = 0; i < bones.Length; i++) if (bones[i]) rest[i] = bones[i].localRotation;
            }
        }
        public Transform head, leftHand, rightHand, bodyTarget;
        public Transform headBone, eyeL, eyeR;
        public Chain leftArm = new Chain(), rightArm = new Chain();
        public Chain[] additionalChains = Array.Empty<Chain>();
        public Finger[] fingers = Array.Empty<Finger>();
        public Vector3 leftHandEuler, rightHandEuler;
        public Vector3 curlAxis = Vector3.right;
        public float maxCurl = 75, bodyYawSpeed = 8;
        [Range(0f, .25f)] public float firstPersonEyeClearance;
        [Range(1f, 1.6f)] public float maximumArmExtension = 1f;
        public bool useLocalFingerInput = true, followBodyPosition;
        public float[] FingerCurls => curls;
        readonly float[] curls = new float[6];
        Quaternion headOffset;
        Vector3 localForward = Vector3.forward;
        [Header("Secondary body motion (head and hands remain tracked)")]
        public bool secondaryMotion=true;
        [Range(0,8)] public float maximumSwayDegrees=3;
        Vector3 priorBodyPosition,priorBodyVelocity;Vector2 sway,swayVelocity;Quaternion appliedSway=Quaternion.identity;bool swaySampled;
        bool ready;

        #region Binding
        void Awake() { if(!GetComponent<MokraAvatarRagdoll>())gameObject.AddComponent<MokraAvatarRagdoll>();Bind(); MokraAvatarLighting.Ensure(gameObject); }
        public void Bind() {
            if (!headBone) headBone = Find("Head");
            if (!eyeL) eyeL = Find("Eye.L"); if (!eyeR) eyeR = Find("Eye.R");
            if (!headBone) { ready = false; return; }
            Vector3 forward = eyeL && eyeR ? (eyeL.position + eyeR.position) * .5f - headBone.position : transform.forward;
            localForward = Vector3.ProjectOnPlane(transform.InverseTransformDirection(forward), Vector3.up).normalized;
            if (localForward.sqrMagnitude < .01f) localForward = Vector3.forward;
            Quaternion bodyRotation = Quaternion.LookRotation(transform.TransformDirection(localForward), transform.up);
            headOffset = Quaternion.Inverse(bodyRotation) * headBone.rotation;
            BindArm(leftArm, "L", 1, bodyRotation); BindArm(rightArm, "R", -1, bodyRotation);
            foreach (var chain in additionalChains) chain.Initialize();
            if (fingers.Length == 0) {
                fingers = new Finger[6];
                string[] names = { "Index", "Grip", "Thumb" };
                for (int i = 0; i < 6; i++) {
                    string side = i < 3 ? "L" : "R", digit = names[i % 3];
                    fingers[i] = new Finger { channel = i, bones = new[] { Find(digit + "1." + side), Find(digit + "2." + side), Find(digit + "3." + side) }, axis = curlAxis, curlDegrees = maxCurl };
                }
            }
            foreach (var finger in fingers) finger.Initialize();
            ready = true;
        }
        void BindArm(Chain chain, string side, int sign, Quaternion bodyRotation) {
            if (!chain.upper) chain.upper = Find("UpperArm." + side);
            if (!chain.lower) chain.lower = Find("LowerArm." + side);
            if (!chain.tip) chain.tip = Find("Hand." + side);
            if (!chain.pole) chain.pole = Find("ElbowPole." + side);
            chain.Initialize();
            var index = Find("Index1." + side);
            if (!chain.Ready || !index) return;
            Vector3 along = index.position - chain.tip.position;
            Vector3 up = Vector3.Cross(along, bodyRotation * Vector3.forward) * sign;
            if (along.sqrMagnitude > .00001f && up.sqrMagnitude > .00001f)
                chain.tipOffset = Quaternion.Inverse(Quaternion.LookRotation(along, up)) * chain.tip.rotation;
        }
        Transform Find(string bone) {
            foreach (var item in GetComponentsInChildren<Transform>(true)) if (item.name == bone) return item;
            return null;
        }
        #endregion

        #region Pose
        void LateUpdate() {
            if (!ready || !head) return;
            transform.rotation *= Quaternion.Inverse(appliedSway);
            if (bodyTarget && followBodyPosition) transform.position = bodyTarget.position;
            Vector3 forward = Vector3.ProjectOnPlane(bodyTarget ? bodyTarget.forward : head.forward, Vector3.up);
            if (forward.sqrMagnitude > .0001f) {
                Quaternion want = Quaternion.AngleAxis(Vector3.SignedAngle(transform.TransformDirection(localForward),forward.normalized,Vector3.up),Vector3.up) * transform.rotation;
                transform.rotation = Quaternion.Slerp(transform.rotation, want, 1 - Mathf.Exp(-bodyYawSpeed * Time.deltaTime));
            }
            if(secondaryMotion&&Time.deltaTime>0&&Time.deltaTime<.12f){
                Vector3 velocity=swaySampled?(head.position-priorBodyPosition)/Time.deltaTime:Vector3.zero;
                Vector3 acceleration=swaySampled?Vector3.ClampMagnitude((velocity-priorBodyVelocity)/Time.deltaTime,12):Vector3.zero;
                var local=transform.InverseTransformDirection(acceleration);
                Vector2 want=Vector2.ClampMagnitude(new Vector2(-local.z,local.x)*.3f,maximumSwayDegrees);
                sway=Vector2.SmoothDamp(sway,want,ref swayVelocity,.13f,100,Time.deltaTime);
                appliedSway=Quaternion.Euler(sway.x,0,sway.y);transform.rotation*=appliedSway;
                priorBodyPosition=head.position;priorBodyVelocity=velocity;swaySampled=true;
            }else{appliedSway=Quaternion.identity;swaySampled=false;sway=Vector2.zero;swayVelocity=Vector2.zero;}
            headBone.rotation = head.rotation * headOffset;
            Vector3 eyes = eyeL && eyeR ? (eyeL.position + eyeR.position) * .5f : headBone.position;
            transform.position += head.position - head.forward * firstPersonEyeClearance - eyes;
            Solve(leftArm, leftHand, leftHandEuler, new Vector3(-1, -1, -1), maximumArmExtension);
            Solve(rightArm, rightHand, rightHandEuler, new Vector3(1, -1, -1), maximumArmExtension);
            foreach (var chain in additionalChains) Solve(chain, chain.target, chain.rotationOffset, Vector3.back, 1f);
            if (useLocalFingerInput) SampleFingers(curls);
            foreach (var finger in fingers) {
                if (finger.channel < 0 || finger.channel >= curls.Length) continue;
                if (finger.rest == null) finger.Initialize();
                for (int i = 0; i < finger.bones.Length; i++) if (finger.bones[i])
                    finger.bones[i].localRotation = finger.rest[i] * Quaternion.AngleAxis(curls[finger.channel] * finger.curlDegrees, finger.axis);
            }
        }
        void Solve(Chain chain, Transform target, Vector3 offset, Vector3 defaultPole, float maxExtension) {
            if (!chain.Ready) return;
            chain.upper.localRotation = chain.upperRest;
            chain.lower.SetLocalPositionAndRotation(chain.lowerOffset, chain.lowerRest);
            chain.tip.SetLocalPositionAndRotation(chain.tipPosition, chain.tipRest);
            if (!target) return;
            Vector3 root = chain.upper.position, delta = target.position - root;
            if (delta.sqrMagnitude < .000001f) return;
            float reach = chain.upperLength + chain.lowerLength;
            float stretch = Mathf.Clamp(delta.magnitude / (reach * .98f), 1f, maxExtension);
            float upperLength = chain.upperLength * stretch, lowerLength = chain.lowerLength * stretch;
            chain.lower.localPosition = chain.lowerOffset * stretch;
            chain.tip.localPosition = chain.tipPosition * stretch;
            float distance = Mathf.Clamp(delta.magnitude, Mathf.Abs(upperLength - lowerLength) + .0001f, upperLength + lowerLength - .0001f);
            Vector3 direction = delta.normalized;
            Vector3 pole = chain.pole ? chain.pole.position - root : transform.TransformDirection(defaultPole);
            Vector3 bend = Vector3.ProjectOnPlane(pole, direction).normalized;
            if (bend.sqrMagnitude < .01f) bend = Vector3.ProjectOnPlane(transform.up, direction).normalized;
            if (bend.sqrMagnitude < .01f) bend = Vector3.ProjectOnPlane(transform.forward, direction).normalized;
            float cosine = (upperLength * upperLength + distance * distance - lowerLength * lowerLength) / (2 * upperLength * distance);
            float angle = Mathf.Acos(Mathf.Clamp(cosine, -1, 1));
            Vector3 elbow = root + (direction * Mathf.Cos(angle) + bend * Mathf.Sin(angle)) * upperLength;
            chain.upper.rotation = Quaternion.FromToRotation(chain.lower.position - root, elbow - root) * chain.upper.rotation;
            chain.lower.rotation = Quaternion.FromToRotation(chain.tip.position - chain.lower.position, root + direction * distance - chain.lower.position) * chain.lower.rotation;
            chain.tip.rotation = target.rotation * Quaternion.Euler(offset) * chain.tipOffset;
        }
        public void SetFingerCurls(float[] values) {
            if (values == null || values.Length != 6) return;
            for (int i = 0; i < 6; i++) curls[i] = float.IsNaN(values[i]) ? 0 : Mathf.Clamp01(values[i]);
        }
        public static void SampleFingers(float[] values) {
            for (int side = 0; side < 2; side++) {
                var device = InputDevices.GetDeviceAtXRNode(side == 0 ? XRNode.LeftHand : XRNode.RightHand);
                device.TryGetFeatureValue(CommonUsages.trigger, out float trigger);
                device.TryGetFeatureValue(CommonUsages.grip, out float grip);
                device.TryGetFeatureValue(CommonUsages.primaryTouch, out bool thumb);
                values[side * 3] = trigger; values[side * 3 + 1] = grip; values[side * 3 + 2] = thumb ? 1 : 0;
            }
        }
        #endregion
    }
}
