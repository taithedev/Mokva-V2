using UnityEngine;

namespace Mokra {
    // Keep the original MainUPDATED rig and model, but align its visual origin
    // with the tracked head before its existing arm IK runs.
    [ExecuteAlways, DefaultExecutionOrder(90), DisallowMultipleComponent]
    public sealed class MokraMonsterRigAlignment : MonoBehaviour {
        public Transform trackedHead;
        public MokraAvatar avatar;
        public void Align() {
            if (!trackedHead || !avatar) return;
            var visualHead = avatar.headBone;
            if (!visualHead) return;
            Vector3 eyes = avatar.eyeL && avatar.eyeR ? (avatar.eyeL.position + avatar.eyeR.position) * .5f : visualHead.position;
            Vector3 correction = trackedHead.position - eyes;
            if (correction.sqrMagnitude > .00000001f) avatar.transform.position += correction;
        }
        void LateUpdate() => Align();
    }
}
