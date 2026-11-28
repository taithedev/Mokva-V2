using UnityEngine;

namespace Mokra {
    public class MokraNoiseTrigger : MonoBehaviour {
        public float noiseRadius=12,cooldown=2;
        public AudioSource sound;
        float next;
        void OnTriggerEnter(Collider c){
            if(Time.time<next||!c.GetComponentInParent<MokraPlayer>())return;
            next=Time.time+cooldown;MokraNoise.Emit(transform.position,noiseRadius);
            if(sound)sound.Play();
        }
    }
}