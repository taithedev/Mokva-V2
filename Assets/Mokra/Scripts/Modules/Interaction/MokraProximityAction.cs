using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR;
namespace Mokra {
    [DisallowMultipleComponent]
    public sealed class MokraProximityAction : MonoBehaviour {
        [SerializeField] Transform leftHand,rightHand,desktopViewer;
        [SerializeField,Min(.05f)] float radius=.22f,desktopRadius=2;
        [SerializeField,Min(.1f)] float cooldown=.35f;
        [SerializeField] KeyCode desktopKey=KeyCode.E;
        [SerializeField] UnityEvent action=new UnityEvent();
        bool leftHeld,rightHeld;
        float next;
        void OnEnable(){leftHeld=rightHeld=true;next=Time.unscaledTime;}
        void Update(){
            if(!XRSettings.isDeviceActive){if(MokraInput.Down(MokraInput.FromLegacy(desktopKey))&&Near(desktopViewer,desktopRadius))Activate();return;}
            var l=InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);var r=InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            bool lp=Pressed(l),rp=Pressed(r);
            if(lp&&!leftHeld&&Tracked(l)&&Near(leftHand,radius))Activate();
            if(rp&&!rightHeld&&Tracked(r)&&Near(rightHand,radius))Activate();
            leftHeld=lp;rightHeld=rp;
        }
        static bool Pressed(InputDevice d)=>d.isValid&&d.TryGetFeatureValue(CommonUsages.primaryButton,out bool p)&&p;
        static bool Tracked(InputDevice d)=>d.isValid&&d.TryGetFeatureValue(CommonUsages.isTracked,out bool t)&&t;
        bool Near(Transform t,float r)=>t&&(t.position-transform.position).sqrMagnitude<=r*r;
        void Activate(){if(Time.unscaledTime<next)return;next=Time.unscaledTime+cooldown;action.Invoke();}
    }
}
