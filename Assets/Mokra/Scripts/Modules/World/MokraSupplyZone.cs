using UnityEngine;

namespace Mokra {
    [RequireComponent(typeof(BoxCollider))]
    public sealed class MokraSupplyZone : MonoBehaviour {
        public Transform respawn;
        public bool rechargeFlashlight=true;
        public bool saveCheckpoint=true;
        public MokraRound round;
        void OnTriggerEnter(Collider other){
            var player=other.GetComponentInParent<MokraPlayer>();
            if(!player||!round||round.player!=player||round.mode==MokraRound.Mode.DontSplash)return;
            if(saveCheckpoint&&respawn){var recovery=player.GetComponent<MokraRecovery>();if(recovery)recovery.SetCheckpoint(respawn.position,respawn.rotation);}
            if(rechargeFlashlight){var lamp=player.GetComponent<MokraFlashlight>();if(lamp)lamp.Refill();}
            MokraHaptics.Pulse(true,.15f,.08f);MokraHaptics.Pulse(false,.15f,.08f);
        }
    }
}