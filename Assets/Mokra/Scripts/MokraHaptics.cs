using UnityEngine;
using UnityEngine.XR;

namespace Mokra {
    public static class MokraHaptics {
        public static bool Enabled {get;set;}=true;
        public static void Pulse(bool left,float strength,float seconds){
            if(!Enabled||!XRSettings.isDeviceActive)return;
            var device=InputDevices.GetDeviceAtXRNode(left?XRNode.LeftHand:XRNode.RightHand);
            if(device.isValid&&device.TryGetHapticCapabilities(out var caps)&&caps.supportsImpulse&&caps.numChannels>0)
                device.SendHapticImpulse(0,Mathf.Clamp01(strength),Mathf.Clamp(seconds,.01f,.25f));
        }
    }
}