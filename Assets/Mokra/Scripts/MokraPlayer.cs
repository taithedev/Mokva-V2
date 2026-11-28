using UnityEngine;
using UnityEngine.XR;

namespace Mokra {
    [DefaultExecutionOrder(-100)]
    [RequireComponent(typeof(Rigidbody),typeof(CapsuleCollider))]
    public class MokraPlayer : MonoBehaviour {
        public Transform head,leftHand,rightHand;
        public LayerMask handSurfaces=1;
        public float armStrength=1.2f,moveSpeed=3.5f,maxSpeed=7,grabRadius=.18f,desktopJumpSpeed=4.6f;
        public bool isMonster {get;private set;}
        public bool TrackingReady {get;private set;}
        public GorillaLocomotion.Player Locomotion => locomotion;
        public Vector3 SpawnPosition => spawn;
        Rigidbody rb;
        CapsuleCollider body;
        Vector3 spawn,lastL,lastR,velL,velR;
        Quaternion spawnRotation;
        bool hadL,hadR,jump,leftTracked,rightTracked;
        ScrapItem heldL,heldR;
        float nextStep;
        GorillaLocomotion.Player locomotion;
        readonly Collider[] grabHits=new Collider[32];

        void Awake() {
            rb=GetComponent<Rigidbody>();body=GetComponent<CapsuleCollider>();
            spawn=rb.position;spawnRotation=rb.rotation;
            rb.freezeRotation=true;rb.interpolation=RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
            handSurfaces &= ~(1<<gameObject.layer);
        }
        void Start() {
            if(!head||!leftHand||!rightHand)return;
            var sphere=head.GetComponent<SphereCollider>();
            if(!sphere)sphere=head.gameObject.AddComponent<SphereCollider>();
            sphere.radius=.15f;sphere.enabled=false;
            locomotion=GetComponent<GorillaLocomotion.Player>();
            if(!locomotion)locomotion=gameObject.AddComponent<GorillaLocomotion.Player>();
            locomotion.enabled=false;
            locomotion.headCollider=sphere;locomotion.bodyCollider=body;
            if(!locomotion.leftHandFollower)locomotion.leftHandFollower=Follower("Left Contact",leftHand.position);
            if(!locomotion.rightHandFollower)locomotion.rightHandFollower=Follower("Right Contact",rightHand.position);
            locomotion.leftHandTransform=leftHand;locomotion.rightHandTransform=rightHand;
            locomotion.locomotionEnabledLayers=handSurfaces;
            locomotion.velocityHistorySize=10;locomotion.velocityLimit=.4f;
            locomotion.maxJumpSpeed=Mathf.Max(1,maxSpeed);locomotion.jumpMultiplier=1.2f;
            locomotion.InitializeValues();
        }
        Transform Follower(string label,Vector3 position) {
            var t=new GameObject(label).transform;t.SetParent(transform,false);t.position=position;return t;
        }
        public void ResetPlayer(bool monster) {
            Drop(ref heldL,Vector3.zero);Drop(ref heldR,Vector3.zero);
            isMonster=monster;Teleport(spawn,spawnRotation);
        }
        public void Teleport(Vector3 position,Quaternion rotation) {
            TrackingReady=false;hadL=hadR=false;jump=false;
            velL=velR=Vector3.zero;
            if(locomotion)locomotion.enabled=false;
            rb.velocity=Vector3.zero;rb.angularVelocity=Vector3.zero;
            rb.position=position;rb.rotation=rotation;transform.SetPositionAndRotation(position,rotation);
            Physics.SyncTransforms();
            if(locomotion)locomotion.InitializeValues();
        }
        void Update() {
            if(!XRSettings.isDeviceActive) {
                if(locomotion)locomotion.enabled=false;
                TrackingReady=false;hadL=hadR=false;
                if(Input.GetKeyDown(KeyCode.Space))jump=true;
                Drop(ref heldR,Vector3.zero);
                return;
            }
            bool h=Track(XRNode.Head,head,out _);
            leftTracked=Track(XRNode.LeftHand,leftHand,out bool lGrip);
            rightTracked=Track(XRNode.RightHand,rightHand,out bool rGrip);
            bool ready=h&&leftTracked&&rightTracked;
            if(locomotion) {
                if(ready&&!TrackingReady)locomotion.InitializeValues();
                locomotion.enabled=ready;
            }
            if(!ready&&TrackingReady){rb.velocity=Vector3.zero;hadL=hadR=false;}
            if(!ready){velL=velR=Vector3.zero;}
            TrackingReady=ready;
            SampleHand(leftHand,leftTracked,ref lastL,ref hadL,ref velL);
            SampleHand(rightHand,rightTracked,ref lastR,ref hadR,ref velR);
            if(ready) {
                HandleGrab(leftHand,lGrip,velL,ref heldL,true);
                HandleGrab(rightHand,rGrip,velR,ref heldR,false);
            }else {
                Drop(ref heldL,Vector3.zero);Drop(ref heldR,Vector3.zero);
            }
        }
        static bool Finite(float v)=>!float.IsNaN(v)&&!float.IsInfinity(v);
        bool Track(XRNode node,Transform target,out bool grip) {
            grip=false;if(!target)return false;
            var device=InputDevices.GetDeviceAtXRNode(node);
            if(!device.isValid)return false;
            if(device.TryGetFeatureValue(CommonUsages.isTracked,out bool tracked)&&!tracked)return false;
            if(!device.TryGetFeatureValue(CommonUsages.devicePosition,out Vector3 p)||!Finite(p.x)||!Finite(p.y)||!Finite(p.z))return false;
            if(!device.TryGetFeatureValue(CommonUsages.deviceRotation,out Quaternion q)||!Finite(q.x)||!Finite(q.y)||!Finite(q.z)||!Finite(q.w))return false;
            float norm=q.x*q.x+q.y*q.y+q.z*q.z+q.w*q.w;
            if(norm<.5f||norm>1.5f||p.sqrMagnitude>100f)return false;
            float inv=1f/Mathf.Sqrt(norm);q=new Quaternion(q.x*inv,q.y*inv,q.z*inv,q.w*inv);
            target.localPosition=p;target.localRotation=q;
            device.TryGetFeatureValue(CommonUsages.gripButton,out grip);return true;
        }
        void SampleHand(Transform hand,bool valid,ref Vector3 last,ref bool had,ref Vector3 velocity) {
            if(!valid||!hand){had=false;velocity=Vector3.zero;return;}
            var local=hand.localPosition;
            if(had&&Time.deltaTime>.0001f&&Time.deltaTime<.12f) {
                var sample=transform.TransformDirection((local-last)/Time.deltaTime);
                velocity=Vector3.Lerp(velocity,Vector3.ClampMagnitude(sample,12),1-Mathf.Exp(-20*Time.deltaTime));
            }else velocity=Vector3.zero;
            last=local;had=true;
        }
        void HandleGrab(Transform hand,bool grip,Vector3 velocity,ref ScrapItem item,bool left) {
            if(!hand)return;
            if(!grip){Drop(ref item,velocity+rb.velocity);return;}
            if(item&&item.sold)item=null;
            if(item)return;
            ScrapItem nearest=null;float distance=grabRadius*grabRadius;
            int count=Physics.OverlapSphereNonAlloc(hand.position,grabRadius,grabHits,~0,QueryTriggerInteraction.Ignore);
            for(int i=0;i<count;i++) {
                var hit=grabHits[i];if(!hit)continue;
                var candidate=hit.GetComponentInParent<ScrapItem>();
                if(!candidate||candidate.held||candidate.sold)continue;
                float d=(hit.ClosestPoint(hand.position)-hand.position).sqrMagnitude;
                if(d<=distance){distance=d;nearest=candidate;}
            }
            if(nearest&&nearest.Grab()){item=nearest;MokraHaptics.Pulse(left,.35f,.065f);}
        }
        static void Drop(ref ScrapItem item,Vector3 velocity) {
            if(item)item.Drop(velocity);item=null;
        }
        void FixedUpdate() {
            if(!XRSettings.isDeviceActive) {
                Vector3 direction=new Vector3((Input.GetKey(KeyCode.D)?1:0)-(Input.GetKey(KeyCode.A)?1:0),0,(Input.GetKey(KeyCode.W)?1:0)-(Input.GetKey(KeyCode.S)?1:0));
                Vector3 v=transform.TransformDirection(Vector3.ClampMagnitude(direction,1))*moveSpeed;
                rb.velocity=new Vector3(v.x,rb.velocity.y,v.z);
                if(jump&&Physics.SphereCast(transform.position+Vector3.up*.15f,.12f,Vector3.down,out _,.16f,handSurfaces,QueryTriggerInteraction.Ignore))
                    rb.velocity=new Vector3(v.x,desktopJumpSpeed,v.z);
                jump=false;
                HandleGrab(leftHand,Input.GetKey(KeyCode.E),Vector3.zero,ref heldL,true);
            }
            if(heldL&&leftHand)heldL.Move(leftHand.position,leftHand.rotation);
            if(heldR&&rightHand)heldR.Move(rightHand.position,rightHand.rotation);
            Vector3 planar=new Vector3(rb.velocity.x,0,rb.velocity.z);
            if(planar.magnitude>maxSpeed){planar=Vector3.ClampMagnitude(planar,maxSpeed);rb.velocity=new Vector3(planar.x,rb.velocity.y,planar.z);}
            if(planar.sqrMagnitude>1.44f&&Time.time>nextStep){nextStep=Time.time+.4f;MokraNoise.Emit(transform.position,5);}
        }
        public ScrapItem GetHeld(bool left)=>left?heldL:heldR;
        public void ClearConsumedHands(){if(!heldL||heldL.sold)heldL=null;if(!heldR||heldR.sold)heldR=null;}
        public void SellHeld(MokraRound round){
            if(!round)return;
            if(heldL)round.Sell(heldL);
            if(heldR)round.Sell(heldR);
            ClearConsumedHands();
        }
        void OnDisable(){Drop(ref heldL,Vector3.zero);Drop(ref heldR,Vector3.zero);if(locomotion)locomotion.enabled=false;TrackingReady=false;}
    }
}