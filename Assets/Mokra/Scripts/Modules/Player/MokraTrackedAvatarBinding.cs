using UnityEngine;
using Photon.Voice.Unity;

namespace Mokra {
    [DefaultExecutionOrder(-20)]
    public sealed class MokraTrackedAvatarBinding : MonoBehaviour {
        public Prism.Locomotion.AYLYN.AYLYN locomotion;
        public MokraPlayer proxy;
        public MokraAvatar avatar;
        public Transform leftTarget,rightTarget;
        public MokraFacialAnimation face;
        public MokraLoadout loadout;
        public MokraCosmeticDisplay outfit;
        Recorder recorder;float nextRecorderCheck; bool desktopConfigured; Vector3 originalBodyPosition; float originalBodyHeight,originalBodyRadius;
        [Range(1,2)] public float desktopEyeHeight=1.6f;
        #region Lifecycle
        void Awake(){MokraLocalFinger.BindExisting(this);if(locomotion&&locomotion.bodyCollider){originalBodyPosition=locomotion.bodyCollider.transform.localPosition;originalBodyHeight=locomotion.bodyCollider.height;originalBodyRadius=locomotion.bodyCollider.radius;}if(proxy)proxy.enabled=true; if(avatar&&proxy){avatar.head=proxy.head;avatar.leftHand=leftTarget?leftTarget:proxy.leftHand;avatar.rightHand=rightTarget?rightTarget:proxy.rightHand;avatar.useLocalFingerInput=true;}}
        void Start(){recorder=FindObjectOfType<Recorder>();ApplyOutfit();}
        void OnEnable(){if(loadout)loadout.Changed+=ApplyOutfit;}
        void OnDisable(){if(loadout)loadout.Changed-=ApplyOutfit;}
        void ApplyOutfit(){if(outfit&&loadout)outfit.Apply(loadout.Snapshot());}
        void Update(){
            bool desktop=!UnityEngine.XR.XRSettings.isDeviceActive;
            if(locomotion)locomotion.desktopInputBlocked=MokraInput.EditingText;
            if(proxy&&desktop!=desktopConfigured){
                desktopConfigured=desktop;
                foreach(var tracker in locomotion.GetComponentsInChildren<UnityEngine.SpatialTracking.TrackedPoseDriver>(true))tracker.enabled=!desktop;
                if(desktop){float heightDelta=desktopEyeHeight-proxy.head.localPosition.y;var body=locomotion.GetComponent<Rigidbody>();body.position-=Vector3.up*heightDelta;locomotion.transform.position=body.position;proxy.head.localPosition=Vector3.up*desktopEyeHeight;proxy.CaptureExternalSpawn();locomotion.bodyCollider.transform.localPosition=new Vector3(0,-desktopEyeHeight*.5f,0);locomotion.bodyCollider.height=desktopEyeHeight;locomotion.bodyCollider.radius=.22f;}
                else{locomotion.bodyCollider.transform.localPosition=originalBodyPosition;locomotion.bodyCollider.height=originalBodyHeight;locomotion.bodyCollider.radius=originalBodyRadius;}
                locomotion.InitializeValues();
            }
if(proxy&&!UnityEngine.XR.XRSettings.isDeviceActive&&proxy.head){proxy.leftHand.SetPositionAndRotation(proxy.head.TransformPoint(new Vector3(-.32f,-.4f,.48f)),proxy.head.rotation);proxy.rightHand.SetPositionAndRotation(proxy.head.TransformPoint(new Vector3(.32f,-.4f,.48f)),proxy.head.rotation);}if(!recorder&&Time.unscaledTime>=nextRecorderCheck){nextRecorderCheck=Time.unscaledTime+1;recorder=FindObjectOfType<Recorder>();}if(face)face.Amplitude=recorder&&recorder.IsCurrentlyTransmitting&&recorder.LevelMeter!=null?recorder.LevelMeter.CurrentAvgAmp:0;}
        void LateUpdate(){
            if(!proxy||!locomotion)return;
            if(leftTarget)leftTarget.SetPositionAndRotation(locomotion.IsPCActive?proxy.leftHand.position:locomotion.leftHandFollower.position,proxy.leftHand.rotation);
            if(rightTarget)rightTarget.SetPositionAndRotation(locomotion.IsPCActive?proxy.rightHand.position:locomotion.rightHandFollower.position,proxy.rightHand.rotation);
        }
        #endregion
    }
}

