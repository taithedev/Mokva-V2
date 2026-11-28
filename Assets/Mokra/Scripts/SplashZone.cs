using System.Collections.Generic;
using UnityEngine;

namespace Mokra {
    public class SplashZone : MonoBehaviour {
        public float speedThreshold=.65f, noiseRadius=14;
        public float dragFactor=.9f;
        Dictionary<Rigidbody,float> cooldown=new Dictionary<Rigidbody,float>();
        void OnTriggerStay(Collider c) {
            var rb=c.attachedRigidbody;
            if(!rb || rb.isKinematic) return;
            float speed=rb.velocity.magnitude;
            rb.velocity=new Vector3(rb.velocity.x*dragFactor,rb.velocity.y,rb.velocity.z*dragFactor);
            if(speed<speedThreshold) return;
            if(cooldown.TryGetValue(rb,out float last) && Time.time-last<.35f) return;
            cooldown[rb]=Time.time;
            MokraNoise.Emit(rb.position,noiseRadius*Mathf.Clamp(speed/2,.4f,1.8f));
        }
        void OnTriggerExit(Collider c) {
            if(c.attachedRigidbody) cooldown.Remove(c.attachedRigidbody);
        }
    }
}