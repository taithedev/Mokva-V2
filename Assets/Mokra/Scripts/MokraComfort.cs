using UnityEngine;
using UnityEngine.XR;

namespace Mokra {
    [RequireComponent(typeof(MokraPlayer))]
    public sealed class MokraComfort : MonoBehaviour {
        [Range(15,60)] public float snapDegrees=30;
        public bool snapEnabled=true,hapticsEnabled=true;
        public bool contactFeedback=true;
        MokraPlayer player;
        bool armed=true,lastL,lastR;
        void Awake(){
            player=GetComponent<MokraPlayer>();
            snapDegrees=Mathf.Clamp(PlayerPrefs.GetFloat("Mokra.SnapDegrees",snapDegrees),15,60);
            snapEnabled=PlayerPrefs.GetInt("Mokra.SnapEnabled",snapEnabled?1:0)!=0;
            hapticsEnabled=PlayerPrefs.GetInt("Mokra.Haptics",hapticsEnabled?1:0)!=0;
            MokraHaptics.Enabled=hapticsEnabled;
        }
        public void Configure(bool snap,float degrees,bool haptics){
            snapEnabled=snap;snapDegrees=Mathf.Clamp(degrees,15,60);hapticsEnabled=haptics;
            MokraHaptics.Enabled=haptics;
            PlayerPrefs.SetInt("Mokra.SnapEnabled",snap?1:0);
            PlayerPrefs.SetFloat("Mokra.SnapDegrees",snapDegrees);
            PlayerPrefs.SetInt("Mokra.Haptics",haptics?1:0);PlayerPrefs.Save();
        }
        void LateUpdate(){
            var loco=player.Locomotion;
            if(!player.TrackingReady||!loco){armed=false;lastL=lastR=false;return;}
            var device=InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            if(snapEnabled&&device.TryGetFeatureValue(CommonUsages.primary2DAxis,out Vector2 axis)){
                if(Mathf.Abs(axis.x)<.3f)armed=true;
                if(armed&&Mathf.Abs(axis.x)>.75f&&Mathf.Abs(axis.y)<.55f){armed=false;loco.Turn(Mathf.Sign(axis.x)*snapDegrees);}
            }
            bool l=loco.IsHandTouching(true),r=loco.IsHandTouching(false);
            if(contactFeedback){if(l&&!lastL)MokraHaptics.Pulse(true,.12f,.035f);if(r&&!lastR)MokraHaptics.Pulse(false,.12f,.035f);}
            lastL=l;lastR=r;
        }
    }
}