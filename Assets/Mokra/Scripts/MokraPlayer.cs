using UnityEngine;
using UnityEngine.XR;

namespace Mokra {
    [DefaultExecutionOrder(-100)]
    [RequireComponent(typeof(Rigidbody))]
    public class MokraPlayer : MonoBehaviour {
        public Transform head,leftHand,rightHand;
        public LayerMask handSurfaces = ~0;
        public float armStrength=1.2f, moveSpeed=3.5f, maxSpeed=7;
        public float grabRadius=.18f;
        Rigidbody rb;
        Vector3 spawn,lastL,lastR,velL,velR;
        bool gripL,gripR,hadL,hadR;
        ScrapItem heldL,heldR;
        public bool isMonster {get;private set;}
        float nextStep;
        bool jump;
        GorillaLocomotion.Player locomotion;
        bool trackingReady;
        readonly Collider[] grabHits = new Collider[32];
        public float desktopJumpSpeed=4.6f;
        void Awake() {
            rb=GetComponent<Rigidbody>();
            spawn=transform.position;
            rb.freezeRotation=true;
            rb.interpolation=RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
        }
        void Start() {
            if (!head || !leftHand || !rightHand) return;
            var body = GetComponent<CapsuleCollider>();
            if (!body) return;
            var sphere = head.GetComponent<SphereCollider>();
            if (!sphere) sphere = head.gameObject.AddComponent<SphereCollider>();
            sphere.radius=.15f;
            sphere.enabled=false;
            var followers = new GameObject("Hand Followers");
            followers.transform.SetParent(transform,false);
            var l = new GameObject("Left Contact").transform;
            var r = new GameObject("Right Contact").transform;
            l.SetParent(followers.transform); r.SetParent(followers.transform);
            l.position=leftHand.position; r.position=rightHand.position;
            var host = gameObject;
            locomotion=host.GetComponent<GorillaLocomotion.Player>();
            if (!locomotion) locomotion=host.AddComponent<GorillaLocomotion.Player>();
            locomotion.enabled=false;
            locomotion.headCollider=sphere; locomotion.bodyCollider=body;
            locomotion.leftHandFollower=l; locomotion.rightHandFollower=r;
            locomotion.leftHandTransform=leftHand; locomotion.rightHandTransform=rightHand;
            locomotion.locomotionEnabledLayers=handSurfaces;
            locomotion.velocityHistorySize=10; locomotion.velocityLimit=.4f;
            locomotion.maxJumpSpeed=maxSpeed; locomotion.jumpMultiplier=1.2f;
            locomotion.InitializeValues();
        }
        public void ResetPlayer(bool monster) {
            Drop(ref heldL,Vector3.zero); Drop(ref heldR,Vector3.zero);
            isMonster=monster; rb.position=spawn; rb.velocity=Vector3.zero;
            hadL=hadR=false;jump=false;trackingReady=false;
            if(locomotion) locomotion.enabled=false;
        }
        void Update() {
            if(!XRSettings.isDeviceActive&&Input.GetKeyDown(KeyCode.Space))jump=true;
            bool h=Track(XRNode.Head,head,out _);
            bool l=Track(XRNode.LeftHand,leftHand,out gripL);
            bool r=Track(XRNode.RightHand,rightHand,out gripR);
            if(locomotion) {
                bool ready=XRSettings.isDeviceActive && h && l && r;
                if(ready && !trackingReady) {
                    locomotion.leftHandFollower.position=leftHand.position;
                    locomotion.rightHandFollower.position=rightHand.position;
                    locomotion.InitializeValues();
                }
                locomotion.enabled=ready; trackingReady=ready;
            }
            if(XRSettings.isDeviceActive && !l) Drop(ref heldL,Vector3.zero);
            if(XRSettings.isDeviceActive && !r) Drop(ref heldR,Vector3.zero);
            if(l) HandleGrab(leftHand,gripL,velL,ref heldL);
            if(r) HandleGrab(rightHand,gripR,velR,ref heldR);
        }
        bool Track(XRNode node,Transform target,out bool grip) {
            grip=false;
            if(!target) return false;
            var device=InputDevices.GetDeviceAtXRNode(node);
            if(!device.TryGetFeatureValue(CommonUsages.devicePosition,out Vector3 p)) return false;
            target.localPosition=p;
            if(device.TryGetFeatureValue(CommonUsages.deviceRotation,out Quaternion q)) target.localRotation=q;
            device.TryGetFeatureValue(CommonUsages.gripButton,out grip);
            return true;
        }
        void HandleGrab(Transform hand,bool grip,Vector3 velocity,ref ScrapItem item) {
            if(!hand) return;
            if(!grip) { Drop(ref item,velocity+rb.velocity); return; }
            if(item) return;
            ScrapItem nearest=null; float dist=grabRadius;
            int count=Physics.OverlapSphereNonAlloc(hand.position,grabRadius,grabHits);
            for(int i=0;i<count;i++) {
                var c=grabHits[i];
                var s=c.GetComponentInParent<ScrapItem>();
                if(!s || s.held || s.sold) continue;
                float d=Vector3.Distance(s.transform.position,hand.position);
                if(d<=dist) {dist=d;nearest=s;}
            }
            if(nearest && nearest.Grab()) item=nearest;
        }
        void Drop(ref ScrapItem item,Vector3 velocity) {
            if(item) item.Drop(velocity);
            item=null;
        }
        void FixedUpdate() {
            MoveArm(leftHand,gripL,ref lastL,ref hadL,out velL);
            MoveArm(rightHand,gripR,ref lastR,ref hadR,out velR);
            if(heldL && leftHand) heldL.Move(leftHand.position,leftHand.rotation);
            if(heldR && rightHand) heldR.Move(rightHand.position,rightHand.rotation);
            if(!XRSettings.isDeviceActive) {
                Vector3 direction=Vector3.zero;
                if(Input.GetKey(KeyCode.W)) direction+=Vector3.forward;
                if(Input.GetKey(KeyCode.S)) direction+=Vector3.back;
                if(Input.GetKey(KeyCode.A)) direction+=Vector3.left;
                if(Input.GetKey(KeyCode.D)) direction+=Vector3.right;
                Vector3 v=direction.normalized*moveSpeed;
                rb.velocity=new Vector3(v.x,rb.velocity.y,v.z);
                if(jump&&Physics.Raycast(transform.position+Vector3.up*.1f,Vector3.down,.25f,handSurfaces,QueryTriggerInteraction.Ignore))rb.velocity=new Vector3(v.x,desktopJumpSpeed,v.z);
                jump=false;
                if(Input.GetKey(KeyCode.E) && leftHand) HandleGrab(leftHand,true,Vector3.zero,ref heldL);
                else Drop(ref heldL,rb.velocity);
            }
            if(rb.velocity.magnitude>maxSpeed) rb.velocity=Vector3.ClampMagnitude(rb.velocity,maxSpeed);
            if(new Vector3(rb.velocity.x,0,rb.velocity.z).magnitude>1.2f && Time.time>nextStep) {
                nextStep=Time.time+.4f; MokraNoise.Emit(transform.position,5);
            }
        }
        void MoveArm(Transform hand,bool grip,ref Vector3 last,ref bool had,out Vector3 velocity) {
            velocity=Vector3.zero;
            if(!hand) return;
            Vector3 local=hand.localPosition;
            if(had) {
                velocity=transform.TransformVector((local-last)/Time.fixedDeltaTime);
                if(!locomotion && grip && Physics.CheckSphere(hand.position,.12f,handSurfaces,QueryTriggerInteraction.Ignore))
                    rb.AddForce(-velocity*armStrength,ForceMode.Acceleration);
            }
            last=local;had=true;
        }
        public ScrapItem GetHeld(bool left) => left ? heldL : heldR;
        public void ClearConsumedHands() {
            if(!heldL || heldL.sold)heldL=null;
            if(!heldR || heldR.sold)heldR=null;
        }
        public void SellHeld(MokraRound round) {
            if(!round) return;
            if(heldL) {round.Sell(heldL);if(heldL.sold) heldL=null;}
            if(heldR) {round.Sell(heldR);if(heldR.sold) heldR=null;}
        }
    }
}