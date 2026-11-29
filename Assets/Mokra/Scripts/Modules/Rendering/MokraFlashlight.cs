using UnityEngine;
using Key = UnityEngine.InputSystem.Key;
using UnityEngine.XR;

namespace Mokra {
    public class MokraFlashlight : MonoBehaviour {
        public Light beam;
        public XRNode controller=XRNode.RightHand;
        public float batterySeconds=120,rechargeRate=.5f;
        public bool startOn=true;
        public float charge {get;private set;}
        bool on,previous;
        void Start(){charge=batterySeconds;on=startOn;}
        void Update(){
            InputDevices.GetDeviceAtXRNode(controller).TryGetFeatureValue(CommonUsages.secondaryButton,out bool pressed);
            if((pressed&&!previous)||MokraInput.Down(Key.F))on=!on;
            previous=pressed;
            charge=Mathf.Clamp(charge+(on?-1:rechargeRate)*Time.deltaTime,0,batterySeconds);
            if(charge<=0)on=false;
            if(beam)beam.enabled=on&&charge>0;
        }
        public void Refill(){charge=batterySeconds;}
    }
}