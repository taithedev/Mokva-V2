using UnityEngine;

namespace Mokra {
    public class ExtractionZone : MonoBehaviour {
        public MokraRound round;
        void OnTriggerStay(Collider other) {
            if(!round) return;
            var player=other.GetComponentInParent<MokraPlayer>();
            if(player) player.SellHeld(round);
            var item=other.GetComponentInParent<ScrapItem>();
            if(item && !item.held) round.Sell(item);
        }
    }
}