using UnityEngine;

namespace Mokra {
    public sealed class MokraRemoteRig : MonoBehaviour {
        public Transform head, leftHand, rightHand;
        public GameObject avatar;
        public MokraCosmeticDisplay outfit;
        readonly Vector3[] positions = new Vector3[3];
        readonly Quaternion[] rotations = new Quaternion[3];
        readonly Transform[] targets = new Transform[3];
        [Range(4,30)] public float smoothing=18;
        bool received; readonly float[] networkFingers=new float[6];
        public bool HasTrackedPose => received;

        void Awake() {
            targets[0] = head; targets[1] = leftHand; targets[2] = rightHand;
            if (avatar) avatar.SetActive(false);
        }

        public void Apply(string[] ids) {
            if (outfit) outfit.Apply(ids);
        }

        public void Receive(float[] values) {
            if (values == null || (values.Length != 21 && values.Length != 27)) return;
            foreach (float value in values)
                if (float.IsNaN(value) || float.IsInfinity(value) || Mathf.Abs(value) > 256) return;
            for (int i = 0; i < targets.Length; i++) {
                int start = i * 7;
                var position = new Vector3(values[start], values[start + 1], values[start + 2]);
                var rotation = new Quaternion(values[start + 3], values[start + 4], values[start + 5], values[start + 6]);
                if (Quaternion.Dot(rotation, rotation) < .25f || Quaternion.Dot(rotation, rotation) > 2f) return;
                if (i > 0 && Vector3.SqrMagnitude(position - new Vector3(values[0], values[1], values[2])) > 6.25f) return;
            }
            if(values.Length==27){var driver=avatar.GetComponent<MokraAvatar>();if(driver){for(int f=0;f<6;f++)networkFingers[f]=Mathf.Clamp01(values[21+f]);driver.SetFingerCurls(networkFingers);}}
            for (int i = 0; i < targets.Length; i++) {
                int start = i * 7;
                positions[i] = new Vector3(values[start], values[start + 1], values[start + 2]);
                rotations[i] = new Quaternion(values[start + 3], values[start + 4], values[start + 5], values[start + 6]).normalized;
                if (!received || Vector3.SqrMagnitude(targets[i].position - positions[i]) > 16)
                    targets[i].SetPositionAndRotation(positions[i], rotations[i]);
            }
            if (!received && avatar) avatar.SetActive(true);
            received = true;
        }

        void Update() {
            if (!received) return;
            float t = 1f - Mathf.Exp(-smoothing * Time.deltaTime);
            for (int i = 0; i < targets.Length; i++)
                targets[i].SetPositionAndRotation(Vector3.Lerp(targets[i].position, positions[i], t), Quaternion.Slerp(targets[i].rotation, rotations[i], t));
        }
    }
}

