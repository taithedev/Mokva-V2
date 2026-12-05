using UnityEngine;
using Key = UnityEngine.InputSystem.Key;
using UnityEngine.XR;
using System.Collections.Generic;

namespace Mokra {
    [DefaultExecutionOrder(-100)]
    [RequireComponent(typeof(Rigidbody),typeof(CapsuleCollider))]
    public class MokraPlayer : MonoBehaviour {
        public Transform head,leftHand,rightHand;
        public LayerMask handSurfaces=1;
        [Header("Unity Editor testing only")]
        [Range(1,2)]public float editorSprintMultiplier=1.5f;
        public float armStrength=1.2f,moveSpeed=3.5f,maxSpeed=7,grabRadius=.18f,desktopJumpSpeed=4.6f;
        public bool isMonster {get;private set;}
        MokraXRTracking xrTracking; public bool externalTracking; bool trackedInternally; public bool TrackingReady {get=>externalTracking?xrTracking&&xrTracking.Ready:trackedInternally;private set=>trackedInternally=value;}
        public GorillaLocomotion.Player Locomotion => locomotion;
        public bool VRActive => xrTracking ? xrTracking.VRActive : XRSettings.isDeviceActive;
        public CapsuleCollider BodyCollider => locomotion?locomotion.bodyCollider:body;
        public Vector3 SpawnPosition => spawn;
        [Header("VR tracking and locomotion")]
        public bool preferFloorTracking=true;
        [Range(.8f,2.2f)] public float deviceOriginEyeHeight=1.6f;
        [Range(.5f,1.5f)] public float armReach=1.05f;
        [Range(.025f,.15f)] public float handRadius=.075f;
        [Range(.5f,2f)] public float launchMultiplier=1.15f;
        [Range(.03f,.2f)] public float momentumWindow=.075f;
        [Range(3f,12f)] public float handCorrectionSpeed=8f;
        [Range(.1f,1f)] public float launchThreshold=.35f;
        [Range(2f,30f)] public float desktopAcceleration=16f;
        Prism.Locomotion.AYLYN.AYLYN externalLocomotion;
        public Prism.Locomotion.AYLYN.AYLYN aylyn => externalLocomotion;
        MokraPlayerGrab playerGrab;
        public Transform LeftContact => playerGrab && playerGrab.Contact(true) ? playerGrab.Contact(true) : externalTracking&&externalLocomotion&&externalLocomotion.enabled&&!externalLocomotion.IsPCActive?externalLocomotion.leftHandFollower:locomotion && (!externalTracking || VRActive) ? locomotion.leftHandFollower : leftHand;
        public Transform RightContact => playerGrab && playerGrab.Contact(false) ? playerGrab.Contact(false) : externalTracking&&externalLocomotion&&externalLocomotion.enabled&&!externalLocomotion.IsPCActive?externalLocomotion.rightHandFollower:locomotion && (!externalTracking || VRActive) ? locomotion.rightHandFollower : rightHand;
        readonly List<XRInputSubsystem> xrInputs=new List<XRInputSubsystem>();
        XRInputSubsystem trackingInput;
        bool originDirty=true,focused=true,paused;
        float originOffset,nextOriginCheck;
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
            externalLocomotion=GetComponent<Prism.Locomotion.AYLYN.AYLYN>();
            xrTracking=GetComponent<MokraXRTracking>();
            locomotion=GetComponent<GorillaLocomotion.Player>();
            playerGrab=GetComponent<MokraPlayerGrab>();if(!playerGrab)playerGrab=gameObject.AddComponent<MokraPlayerGrab>();
            if(!GetComponent<MokraHitFeedback>())gameObject.AddComponent<MokraHitFeedback>();
            if(!GetComponent<MokraCloudBackup>())gameObject.AddComponent<MokraCloudBackup>();
            rb=GetComponent<Rigidbody>();body=locomotion&&locomotion.bodyCollider?locomotion.bodyCollider:GetComponent<CapsuleCollider>();
            spawn=rb.position;spawnRotation=rb.rotation;
            rb.freezeRotation=true;rb.interpolation=RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
            rb.solverIterations=Mathf.Max(rb.solverIterations,8);
            rb.solverVelocityIterations=Mathf.Max(rb.solverVelocityIterations,3);
            if(externalLocomotion&&externalLocomotion.enabled){externalTracking=true;}
            if(locomotion){handSurfaces=locomotion.locomotionEnabledLayers;}
            else if(externalLocomotion&&externalLocomotion.enabled)handSurfaces=externalLocomotion.locomotionEnabledLayers;
            else handSurfaces &= ~(1<<gameObject.layer);
        }
        void Start() {
            if(externalTracking)return;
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
            locomotion.velocityHistorySize=10;locomotion.velocityLimit=launchThreshold;
            locomotion.momentumWindow=momentumWindow;locomotion.maxCorrectionSpeed=handCorrectionSpeed;
            locomotion.maxJumpSpeed=Mathf.Max(1,maxSpeed);locomotion.jumpMultiplier=launchMultiplier;
            locomotion.maxArmLength=armReach;locomotion.minimumRaycastDistance=handRadius;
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
            if(playerGrab)playerGrab.ReleaseAll();
            TrackingReady=false;hadL=hadR=false;jump=false;
            velL=velR=Vector3.zero;
            if(locomotion&&!externalTracking)locomotion.enabled=false;
            rb.velocity=Vector3.zero;rb.angularVelocity=Vector3.zero;
            rb.position=position;rb.rotation=rotation;transform.SetPositionAndRotation(position,rotation);
            Physics.SyncTransforms();
            if(locomotion)locomotion.InitializeValues();
            if(externalTracking&&externalLocomotion)externalLocomotion.SynchronizeTrackingState();
        }
        static bool Tracked(XRNode node){var device=InputDevices.GetDeviceAtXRNode(node);return device.isValid&&device.TryGetFeatureValue(CommonUsages.isTracked,out bool tracked)&&tracked;}
        public void CaptureExternalSpawn(){if(externalTracking){spawn=transform.position;spawnRotation=transform.rotation;}}
        void Update() {
            if(!focused||paused){SuspendTracking();return;}
            if(externalTracking){ExternalInteraction();return;}
            if(!VRActive) {
                if(!Application.isEditor)return;
                if(locomotion&&!externalTracking)locomotion.enabled=false;
                if(trackingInput!=null)DetachTracking();
                TrackingReady=false;hadL=hadR=false;
                if(MokraInput.Down(Key.Space))jump=true;
                Drop(ref heldR,Vector3.zero);
                return;
            }
            EnsureTrackingOrigin();
            if(originDirty){SuspendTracking();originDirty=false;}
            bool h=Track(XRNode.Head,head,out _);
            leftTracked=Track(XRNode.LeftHand,leftHand,out bool lGrip);
            rightTracked=Track(XRNode.RightHand,rightHand,out bool rGrip);
            bool ready=h&&leftTracked&&rightTracked;
            if(ready && (!head || !leftHand || !rightHand || !locomotion))ready=false;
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
                HandleGrab(LeftContact,lGrip,velL,ref heldL,true);
                HandleGrab(RightContact,rGrip,velR,ref heldR,false);
            }else {
                Drop(ref heldL,Vector3.zero);Drop(ref heldR,Vector3.zero);
            }
        }
        void ExternalInteraction(){
            bool vr=VRActive;
            if(Application.isEditor&&!vr&&MokraInput.Down(Key.Space))jump=true;
            if(vr&&!TrackingReady){SuspendTracking();return;}
            bool leftGrip=vr&&InputDevices.GetDeviceAtXRNode(XRNode.LeftHand).TryGetFeatureValue(CommonUsages.gripButton,out var leftPressed)&&leftPressed;
            bool rightGrip=vr&&InputDevices.GetDeviceAtXRNode(XRNode.RightHand).TryGetFeatureValue(CommonUsages.gripButton,out var rightPressed)&&rightPressed;
            SampleHand(leftHand,true,ref lastL,ref hadL,ref velL);SampleHand(rightHand,true,ref lastR,ref hadR,ref velR);
            HandleGrab(LeftContact,vr?leftGrip:Application.isEditor&&MokraInput.Held(Key.E),velL,ref heldL,true);
            HandleGrab(RightContact,rightGrip,velR,ref heldR,false);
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
            p.y+=originOffset;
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
            if(!focused||paused)return;
            if(externalTracking&&VRActive){
                if(heldL&&LeftContact)heldL.Move(LeftContact.position,leftHand.rotation);
                if(heldR&&RightContact)heldR.Move(RightContact.position,rightHand.rotation);
                return;
            }
            if(!VRActive) {
                if(!Application.isEditor)return;
                if(MokraInput.EditingText){rb.velocity=new Vector3(0,rb.velocity.y,0);jump=false;return;}
                Vector3 direction=new Vector3((MokraInput.Held(Key.D)?1:0)-(MokraInput.Held(Key.A)?1:0),0,(MokraInput.Held(Key.W)?1:0)-(MokraInput.Held(Key.S)?1:0));
                float speed=moveSpeed*(MokraInput.Held(Key.LeftShift)?editorSprintMultiplier:1);
                Vector3 target=transform.TransformDirection(Vector3.ClampMagnitude(direction,1))*Mathf.Min(speed,maxSpeed);
                Vector3 v=Vector3.MoveTowards(new Vector3(rb.velocity.x,0,rb.velocity.z),target,desktopAcceleration*Time.fixedDeltaTime);
                rb.velocity=new Vector3(v.x,rb.velocity.y,v.z);
                if(jump&&Grounded())
                    rb.velocity=new Vector3(v.x,desktopJumpSpeed,v.z);
                jump=false;
                HandleGrab(leftHand,MokraInput.Held(Key.E),Vector3.zero,ref heldL,true);
            }
            var l=VRActive?LeftContact:leftHand;var r=VRActive?RightContact:rightHand;
            if(heldL&&l&&leftHand)heldL.Move(l.position,leftHand.rotation);
            if(heldR&&r&&rightHand)heldR.Move(r.position,rightHand.rotation);
            Vector3 planar=new Vector3(rb.velocity.x,0,rb.velocity.z);
            if(planar.magnitude>maxSpeed){planar=Vector3.ClampMagnitude(planar,maxSpeed);rb.velocity=new Vector3(planar.x,rb.velocity.y,planar.z);}
            if(planar.sqrMagnitude>1.44f&&Time.time>nextStep){nextStep=Time.time+.4f;MokraNoise.Emit(transform.position,5);}
        }
        bool Grounded(){
            Vector3 center=body.transform.TransformPoint(body.center);
            Vector3 scale=body.transform.lossyScale;
            float radius=body.radius*Mathf.Max(Mathf.Abs(scale.x),Mathf.Abs(scale.z));
            float half=Mathf.Max(0f,body.height*Mathf.Abs(scale.y)*.5f-radius);
            return Physics.SphereCast(center-Vector3.up*half,Mathf.Max(.01f,radius*.9f),Vector3.down,out _,Mathf.Max(.08f,radius*.15f),handSurfaces,QueryTriggerInteraction.Ignore);
        }
        public ScrapItem GetHeld(bool left)=>left?heldL:heldR;
        public void ClearConsumedHands(){if(!heldL||heldL.sold)heldL=null;if(!heldR||heldR.sold)heldR=null;}
        public void SellHeld(MokraRound round){
            if(!round)return;
            if(heldL)round.Sell(heldL);
            if(heldR)round.Sell(heldR);
            ClearConsumedHands();
        }
        void EnsureTrackingOrigin(){
            if(Time.unscaledTime<nextOriginCheck&&trackingInput!=null&&trackingInput.running)return;
            nextOriginCheck=Time.unscaledTime+1;
            if(trackingInput!=null&&trackingInput.running)return;
            DetachTracking();
            xrInputs.Clear();SubsystemManager.GetInstances(xrInputs);
            foreach(var input in xrInputs){
                if(!input.running)continue;
                trackingInput=input;
                if(preferFloorTracking&&(input.GetSupportedTrackingOriginModes()&TrackingOriginModeFlags.Floor)!=0)input.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor);
                input.trackingOriginUpdated+=OnOriginChanged;
                OnOriginChanged(input);break;
            }
        }
        void OnOriginChanged(XRInputSubsystem input){
            originOffset=(input.GetTrackingOriginMode()&TrackingOriginModeFlags.Floor)!=0?0:deviceOriginEyeHeight;
            originDirty=true;
        }
        void DetachTracking(){
            if(trackingInput!=null)trackingInput.trackingOriginUpdated-=OnOriginChanged;
            trackingInput=null;originOffset=0;originDirty=true;nextOriginCheck=0;
        }
        void SuspendTracking(){
            if(playerGrab)playerGrab.ReleaseAll();
            if(locomotion&&!externalTracking)locomotion.enabled=false;
            if(TrackingReady&&rb){rb.velocity=Vector3.zero;rb.angularVelocity=Vector3.zero;}
            TrackingReady=false;hadL=hadR=false;velL=velR=Vector3.zero;
            Drop(ref heldL,Vector3.zero);Drop(ref heldR,Vector3.zero);
        }
        void OnApplicationFocus(bool value){focused=value;if(!value)SuspendTracking();else originDirty=true;}
        void OnApplicationPause(bool value){paused=value;if(value)SuspendTracking();else originDirty=true;}
        void OnDisable(){DetachTracking();SuspendTracking();}

    }
}

