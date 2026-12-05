using UnityEngine;
using UnityEngine.XR;

namespace Mokra {
    [RequireComponent(typeof(MokraPlayer))]
    public sealed class MokraComfort : MonoBehaviour {
        [Range(15,60)] public float snapDegrees=30;
        public bool snapEnabled=true,hapticsEnabled=true;
        public bool contactFeedback=true;
        public int volume=100, turnHand=1, detail=1, sensitivity=1;
        MokraPlayer player;
        Prism.Locomotion.AYLYN.AYLYN aylyn;
        MokraDesktopView desktop;
        MokraFacilityLighting lighting;
        bool armed=true,lastL,lastR;
        void Awake(){
            player=GetComponent<MokraPlayer>();aylyn=GetComponent<Prism.Locomotion.AYLYN.AYLYN>();
            snapDegrees=Mathf.Clamp(PlayerPrefs.GetFloat("Mokra.SnapDegrees",snapDegrees),15,60);
            snapEnabled=PlayerPrefs.GetInt("Mokra.SnapEnabled",snapEnabled?1:0)!=0;
            hapticsEnabled=PlayerPrefs.GetInt("Mokra.Haptics",hapticsEnabled?1:0)!=0;
            MokraHaptics.Enabled=hapticsEnabled;
            contactFeedback=PlayerPrefs.GetInt("Mokra.ContactFeedback",1)!=0;
            volume=Mathf.Clamp(PlayerPrefs.GetInt("Mokra.Volume",100),0,100);
            turnHand=Mathf.Clamp(PlayerPrefs.GetInt("Mokra.TurnHand",1),0,1);
            detail=Mathf.Clamp(PlayerPrefs.GetInt("Mokra.Detail",1),0,2);
            sensitivity=Mathf.Clamp(PlayerPrefs.GetInt("Mokra.Sensitivity",1),0,2);
        }
        void Start(){
            desktop=GetComponent<MokraDesktopView>();
            lighting=FindObjectOfType<MokraFacilityLighting>();
            ApplyExtras();
        }
        void ApplyExtras(){
            AudioListener.volume=volume/100f;
            if(aylyn&&aylyn.enabled){aylyn.turnMode=snapEnabled?Prism.Locomotion.AYLYN.TurnMode.Snap:Prism.Locomotion.AYLYN.TurnMode.None;aylyn.snapDegreesOverride=snapDegrees;aylyn.turnController=turnHand==0?Prism.Locomotion.AYLYN.ControllerChoice.Left:Prism.Locomotion.AYLYN.ControllerChoice.Right;aylyn.pcMouseSensitivity=sensitivity==0?1:sensitivity==1?1.6f:2.4f;}
            if(desktop)desktop.mouseSensitivity=sensitivity==0?.075f:sensitivity==1?.125f:.2f;
            if(lighting)lighting.maxRealtimeLights=detail==0?4:detail==1?5:8;
            if(player&&player.head){
                var cam=player.head.GetComponent<Camera>();
                if(cam)cam.farClipPlane=detail==0?64:detail==1?90:120;
            }
            RenderSettings.fogEndDistance=detail==0?58:detail==1?82:110;
        }
        public void ChangeExtra(int index){
            switch(index){
                case 0: volume=volume==0?100:volume-25;break;
                case 1: contactFeedback=!contactFeedback;break;
                case 2: turnHand=1-turnHand;armed=false;break;
                case 3: detail=(detail+1)%3;break;
                case 4: sensitivity=(sensitivity+1)%3;break;
            }
            SaveExtras();
        }
        void SaveExtras(){
            PlayerPrefs.SetInt("Mokra.Volume",volume);
            PlayerPrefs.SetInt("Mokra.ContactFeedback",contactFeedback?1:0);
            PlayerPrefs.SetInt("Mokra.TurnHand",turnHand);
            PlayerPrefs.SetInt("Mokra.Detail",detail);
            PlayerPrefs.SetInt("Mokra.Sensitivity",sensitivity);
            PlayerPrefs.Save();ApplyExtras();
        }
        public void ReloadSaved(){
            volume=Mathf.Clamp(PlayerPrefs.GetInt("Mokra.Volume",100),0,100);turnHand=Mathf.Clamp(PlayerPrefs.GetInt("Mokra.TurnHand",1),0,1);detail=Mathf.Clamp(PlayerPrefs.GetInt("Mokra.Detail",1),0,2);sensitivity=Mathf.Clamp(PlayerPrefs.GetInt("Mokra.Sensitivity",1),0,2);contactFeedback=PlayerPrefs.GetInt("Mokra.ContactFeedback",1)!=0;
            Configure(PlayerPrefs.GetInt("Mokra.SnapEnabled",1)!=0,PlayerPrefs.GetFloat("Mokra.SnapDegrees",30),PlayerPrefs.GetInt("Mokra.Haptics",1)!=0);SaveExtras();
        }
        public void Restore(){
            Configure(true,30,true);
            volume=100;turnHand=1;detail=1;sensitivity=1;contactFeedback=true;
            SaveExtras();
        }
        public void Configure(bool snap,float degrees,bool haptics){
            snapEnabled=snap;snapDegrees=Mathf.Clamp(degrees,15,60);hapticsEnabled=haptics;
            MokraHaptics.Enabled=haptics;
            PlayerPrefs.SetInt("Mokra.SnapEnabled",snap?1:0);
            PlayerPrefs.SetFloat("Mokra.SnapDegrees",snapDegrees);
            PlayerPrefs.SetInt("Mokra.Haptics",haptics?1:0);PlayerPrefs.Save();ApplyExtras();
        }
        void LateUpdate(){
            if(aylyn&&aylyn.enabled){
                bool left=aylyn.wasLeftHandTouching,right=aylyn.wasRightHandTouching;
                if(contactFeedback&&!GetComponent<MokraHitFeedback>()){if(left&&!lastL)MokraHaptics.Pulse(true,.12f,.035f);if(right&&!lastR)MokraHaptics.Pulse(false,.12f,.035f);}
                lastL=left;lastR=right;return;
            }
            var loco=player.Locomotion;
            if(!player.TrackingReady||!loco){armed=false;lastL=lastR=false;return;}
            var device=InputDevices.GetDeviceAtXRNode(turnHand==0?XRNode.LeftHand:XRNode.RightHand);
            if(snapEnabled&&device.TryGetFeatureValue(CommonUsages.primary2DAxis,out Vector2 axis)){
                if(Mathf.Abs(axis.x)<.3f)armed=true;
                if(armed&&Mathf.Abs(axis.x)>.75f&&Mathf.Abs(axis.y)<.55f){armed=false;loco.Turn(Mathf.Sign(axis.x)*snapDegrees);}
            }
            bool l=loco.IsHandTouching(true),r=loco.IsHandTouching(false);
            if(contactFeedback&&!GetComponent<MokraHitFeedback>()){if(l&&!lastL)MokraHaptics.Pulse(true,.12f,.035f);if(r&&!lastR)MokraHaptics.Pulse(false,.12f,.035f);}
            lastL=l;lastR=r;
        }
    }
}