using UnityEngine;
using System.Collections.Generic;

namespace Mokra {
    public sealed class MokraRemoteRig : MonoBehaviour {
        public Transform head, leftHand, rightHand;
        public GameObject avatar;
        public MokraCosmeticDisplay outfit;
        static readonly List<MokraRemoteRig> active = new List<MokraRemoteRig>();
        public static IReadOnlyList<MokraRemoteRig> Active => active;
        public int ActorNumber {get;set;}
        public string UserId {get;set;}
        public bool AllowGrabbing { get; set; } = true;
        public bool HasFreshPose => isActiveAndEnabled && received && historyNewest>=0 && Time.unscaledTime-historyTimes[historyNewest]<=3;
        internal bool HasRecentHeadPose(Vector3 center, float radiusSquared) =>
            received && historyNewest >= 0 && Time.unscaledTime - historyTimes[historyNewest] <= 1f &&
            (positions[0] - center).sqrMagnitude <= radiusSquared;
        public bool CanBeGrabbed => AllowGrabbing && HasFreshPose;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetActive() => active.Clear();
        void OnEnable() { if (!active.Contains(this)) active.Add(this); }
        void OnDisable() => active.Remove(this);
        public Transform HandAnchor(bool left){
            var model=avatar?avatar.GetComponent<MokraAvatar>():null;var rag=avatar?avatar.GetComponent<MokraAvatarRagdoll>():null;
            if(model&&rag&&rag.IsDown){var tip=left?model.leftArm.tip:model.rightArm.tip;if(tip)return tip;}
            return left?leftHand:rightHand;
        }
        public bool TryGrabPoint(Vector3 hand, float reach, bool fullBody, out Transform anchor, out Vector3 point) {
            anchor = null; point = Vector3.zero; if (!CanBeGrabbed) return false;
            float closest = reach;
            var model=avatar?avatar.GetComponent<MokraAvatar>():null;var rag=avatar?avatar.GetComponent<MokraAvatarRagdoll>():null;
            Transform grabHead=rag&&rag.IsDown&&model&&model.headBone?model.headBone:head;
            Transform grabLeft=HandAnchor(true),grabRight=HandAnchor(false);
            // Analytic grab volumes do not add solid colliders to network avatars.
            if(fullBody)Consider(grabHead, grabHead ? grabHead.position : transform.position, .17f, hand, ref closest, ref anchor, ref point);
            if(fullBody)Consider(grabHead, grabHead ? grabHead.position - Vector3.up * .38f : transform.position, .27f, hand, ref closest, ref anchor, ref point);
            Consider(grabLeft, grabLeft ? grabLeft.position : transform.position, .09f, hand, ref closest, ref anchor, ref point);
            Consider(grabRight, grabRight ? grabRight.position : transform.position, .09f, hand, ref closest, ref anchor, ref point);
            if(fullBody&&grabHead){
                if(grabLeft)Segment(grabLeft,grabHead.position-Vector3.up*.22f,grabLeft.position,.08f,hand,ref closest,ref anchor,ref point);
                if(grabRight)Segment(grabRight,grabHead.position-Vector3.up*.22f,grabRight.position,.08f,hand,ref closest,ref anchor,ref point);
            }
            return anchor;
        }
        static void Segment(Transform target,Vector3 a,Vector3 b,float radius,Vector3 hand,ref float closest,ref Transform anchor,ref Vector3 point){Vector3 v=b-a;Vector3 center=a+v*Mathf.Clamp01(Vector3.Dot(hand-a,v)/Mathf.Max(.0001f,v.sqrMagnitude));Consider(target,center,radius,hand,ref closest,ref anchor,ref point);}
        static void Consider(Transform target, Vector3 center, float radius, Vector3 hand, ref float closest, ref Transform anchor, ref Vector3 point) {
            if (!target) return; Vector3 offset = hand - center;
            float distance = offset.magnitude - radius;
            if (distance > closest || (anchor && Mathf.Approximately(distance, closest))) return;
            closest = distance; anchor = target; point = center + Vector3.ClampMagnitude(offset, radius);
        }
        readonly Vector3[] positions = new Vector3[3];
        readonly Quaternion[] rotations = new Quaternion[3];
        readonly Transform[] targets = new Transform[3];
        [Range(4,30)] public float smoothing=18;
        [Range(.04f,.16f)]public float interpolationDelay=.075f;
        [Range(0,.1f)]public float maximumExtrapolation=.04f;
        readonly Vector3[,] historyPositions=new Vector3[8,3];readonly Quaternion[,] historyRotations=new Quaternion[8,3];readonly float[] historyTimes=new float[8];int historyCount,historyNewest=-1;
        bool received; readonly float[] networkFingers=new float[6];
        public bool HasTrackedPose => received;

        void Awake() {
            targets[0] = head; targets[1] = leftHand; targets[2] = rightHand;
            if (avatar) avatar.SetActive(false);
        }

        public void Apply(string[] ids) {
            if (outfit) outfit.Apply(ids);
        }

        #region Buffered Tracking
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
            bool teleport=received&&Vector3.SqrMagnitude(positions[0]-new Vector3(values[0],values[1],values[2]))>16;if(teleport)historyCount=0;
            for (int i = 0; i < targets.Length; i++) {
                int start = i * 7;
                positions[i] = new Vector3(values[start], values[start + 1], values[start + 2]);
                rotations[i] = new Quaternion(values[start + 3], values[start + 4], values[start + 5], values[start + 6]).normalized;
                if (!received || Vector3.SqrMagnitude(targets[i].position - positions[i]) > 16)
                    targets[i].SetPositionAndRotation(positions[i], rotations[i]);
            }
            historyNewest=(historyNewest+1)%8;historyCount=Mathf.Min(8,historyCount+1);historyTimes[historyNewest]=Time.unscaledTime;for(int i=0;i<3;i++){historyPositions[historyNewest,i]=positions[i];historyRotations[historyNewest,i]=rotations[i];}
            if (!received && avatar) avatar.SetActive(true);
            received = true;
        }

        void Update() {
            if (!received) return;
            float renderTime=Time.unscaledTime-interpolationDelay;int first=(historyNewest-historyCount+1+8)%8,from=first,to=first;
            for(int step=1;step<historyCount;step++){int next=(first+step)%8;if(historyTimes[next]>=renderTime){to=next;break;}from=to=next;}
            float span=historyTimes[to]-historyTimes[from],blend=span>.0001f?Mathf.Clamp01((renderTime-historyTimes[from])/span):1;
            for(int i=0;i<targets.Length;i++){
                Vector3 position=Vector3.Lerp(historyPositions[from,i],historyPositions[to,i],blend);Quaternion rotation=Quaternion.Slerp(historyRotations[from,i],historyRotations[to,i],blend);
                if(from==to&&to==historyNewest&&historyCount>1){int previous=(historyNewest+7)%8;float interval=historyTimes[historyNewest]-historyTimes[previous];if(interval>.001f){Vector3 velocity=Vector3.ClampMagnitude((historyPositions[to,i]-historyPositions[previous,i])/interval,i==0?8:15);position+=velocity*Mathf.Clamp(renderTime-historyTimes[to],0,maximumExtrapolation);}}
                if(i>0)position=targets[0].position+Vector3.ClampMagnitude(position-targets[0].position,2.5f);
                targets[i].SetPositionAndRotation(position,rotation);
            }
        }
        #endregion
    }
}

