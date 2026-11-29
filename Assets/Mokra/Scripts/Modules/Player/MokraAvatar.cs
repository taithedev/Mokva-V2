using UnityEngine;
using UnityEngine.XR;

namespace Mokra {
    // Drives the Mokra player model from the tracked head/hand transforms used by MokraPlayer.
    // Put it on the imported Mokra model root (a child of the player root) and assign the same
    // head/leftHand/rightHand transforms. Bones are found by name from the FBX rig.
    public class MokraAvatar : MonoBehaviour {
        public Transform head, leftHand, rightHand;
        [Tooltip("Extra rotation applied to each hand on top of the controller pose (calibration knob).")]
        public Vector3 leftHandEuler, rightHandEuler;
        [Tooltip("Local axis fingers curl around, and max curl in degrees. Flip the sign if fingers bend backwards.")]
        public Vector3 curlAxis = Vector3.right;
        public float maxCurl = 75f;
        public float bodyYawSpeed = 8f;
        public bool useLocalFingerInput = true;

        Transform headBone, eyeL, eyeR;
        Quaternion headOffset;
        Vector3 localForward;
        Arm left, right;

        class Arm {
            public Transform upper, lower, hand;
            public Transform[] index, grip, thumb;
            public Quaternion[] indexRest, gripRest, thumbRest;
            public Quaternion handOffset, handRest;
            public float l1, l2;
            public float side;
        }

        void Awake() {
            headBone = Find("Head"); eyeL = Find("Eye.L"); eyeR = Find("Eye.R");
            Vector3 fwd = (eyeL.position + eyeR.position) * .5f - headBone.position;
            localForward = Vector3.ProjectOnPlane(transform.InverseTransformDirection(fwd), Vector3.up).normalized;
            Quaternion bodyRot = Quaternion.LookRotation(transform.TransformDirection(localForward), transform.up);
            headOffset = Quaternion.Inverse(bodyRot) * headBone.rotation;
            left = MakeArm("L", 1, bodyRot); right = MakeArm("R", -1, bodyRot);
        }

        Arm MakeArm(string s, float side, Quaternion bodyRot) {
            var a = new Arm { upper = Find("UpperArm." + s), lower = Find("LowerArm." + s), hand = Find("Hand." + s), side = side };
            a.l1 = Vector3.Distance(a.upper.position, a.lower.position);
            a.l2 = Vector3.Distance(a.lower.position, a.hand.position);
            a.handRest = a.hand.localRotation;
            a.index = new[] { Find("Index1." + s), Find("Index2." + s) };
            a.grip = new[] { Find("Grip1." + s), Find("Grip2." + s) };
            a.thumb = new[] { Find("Thumb1." + s), Find("Thumb2." + s) };
            a.indexRest = Rest(a.index); a.gripRest = Rest(a.grip); a.thumbRest = Rest(a.thumb);
            // Rest pose assumption: controller forward runs along the hand, controller up is the back of the hand.
            Vector3 along = a.index[0].position - a.hand.position;
            Vector3 up = Vector3.Cross(along, bodyRot * Vector3.forward) * side;
            a.handOffset = Quaternion.Inverse(Quaternion.LookRotation(along, up)) * a.hand.rotation;
            return a;
        }

        void LateUpdate() {
            if (!head) return;
            // Body yaw follows the HMD, then the root moves so the eyes sit at the HMD.
            Vector3 hmdFwd = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (hmdFwd.sqrMagnitude > 1e-4f) {
                Quaternion want = Quaternion.FromToRotation(transform.TransformDirection(localForward), hmdFwd.normalized) * transform.rotation;
                transform.rotation = Quaternion.Slerp(transform.rotation, want, 1 - Mathf.Exp(-bodyYawSpeed * Time.deltaTime));
            }
            headBone.rotation = head.rotation * headOffset;
            transform.position += head.position - (eyeL.position + eyeR.position) * .5f;

            Solve(left, leftHand, leftHandEuler, XRNode.LeftHand);
            Solve(right, rightHand, rightHandEuler, XRNode.RightHand);
        }

        void Solve(Arm a, Transform target, Vector3 euler, XRNode node) {
            if (!target) return;
            Vector3 root = a.upper.position, goal = target.position;
            Vector3 toGoal = goal - root;
            float d = Mathf.Clamp(toGoal.magnitude, Mathf.Abs(a.l1 - a.l2) + 1e-3f, a.l1 + a.l2 - 1e-3f);
            Vector3 dir = toGoal.normalized;
            // Elbows bend outward, down and back like the reference pose.
            Vector3 pole = transform.rotation * new Vector3(a.side, -1f, -1f);
            Vector3 bendDir = Vector3.ProjectOnPlane(pole, dir).normalized;
            float cos = (a.l1 * a.l1 + d * d - a.l2 * a.l2) / (2 * a.l1 * d);
            float ang = Mathf.Acos(Mathf.Clamp(cos, -1, 1));
            Vector3 elbow = root + (dir * Mathf.Cos(ang) + bendDir * Mathf.Sin(ang)) * a.l1;
            a.upper.rotation = Quaternion.FromToRotation(a.lower.position - root, elbow - root) * a.upper.rotation;
            a.lower.rotation = Quaternion.FromToRotation(a.hand.position - a.lower.position, root + dir * d - a.lower.position) * a.lower.rotation;
            Quaternion want = target.rotation * Quaternion.Euler(euler) * a.handOffset;
            // Share half of the wrist twist with the forearm so a rotated controller doesn't pinch the wrist.
            Vector3 axis = (a.hand.position - a.lower.position).normalized;
            Quaternion diff = want * Quaternion.Inverse(a.lower.rotation * a.handRest);
            Vector3 p = Vector3.Project(new Vector3(diff.x, diff.y, diff.z), axis);
            Quaternion twist = new Quaternion(p.x, p.y, p.z, diff.w).normalized;
            a.lower.rotation = Quaternion.Slerp(Quaternion.identity, twist, .5f) * a.lower.rotation;
            a.hand.rotation = want;

            if (!useLocalFingerInput) return;
            var dev = InputDevices.GetDeviceAtXRNode(node);
            dev.TryGetFeatureValue(CommonUsages.trigger, out float trigger);
            dev.TryGetFeatureValue(CommonUsages.grip, out float grip);
            dev.TryGetFeatureValue(CommonUsages.primaryTouch, out bool thumbTouch);
            Curl(a.index, a.indexRest, trigger);
            Curl(a.grip, a.gripRest, grip);
            Curl(a.thumb, a.thumbRest, thumbTouch ? 1 : 0);
        }

        void Curl(Transform[] bones, Quaternion[] rest, float amount) {
            for (int i = 0; i < bones.Length; i++)
                bones[i].localRotation = rest[i] * Quaternion.AngleAxis(amount * maxCurl, curlAxis);
        }

        static Quaternion[] Rest(Transform[] t) { var r = new Quaternion[t.Length]; for (int i = 0; i < t.Length; i++) r[i] = t[i].localRotation; return r; }

        Transform Find(string bone) {
            foreach (var t in GetComponentsInChildren<Transform>(true)) if (t.name == bone) return t;
            Debug.LogError($"MokraAvatar: bone '{bone}' not found on {name}", this);
            return transform;
        }
    }
}
