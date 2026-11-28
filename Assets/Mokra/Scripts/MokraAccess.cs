using UnityEngine;

namespace Mokra {
    public class MokraAccess : MonoBehaviour {
        public string cardId="Vault";
        public bool reader;
        public MokraDoor door;
        public AudioSource sound;
        public Renderer status;
        public Color unlockedColor=Color.green;
        void OnTriggerEnter(Collider c){
            var p=c.GetComponentInParent<MokraPlayer>();
            if(!p)return;
            var inventory=p.GetComponent<MokraInventory>();
            if(!inventory)return;
            if(!reader){
                inventory.cards.Add(cardId);
                if(sound)sound.Play();
                gameObject.SetActive(false);
            }else if(door&&inventory.cards.Contains(cardId)){
                door.locked=false;
                if(status)status.material.color=unlockedColor;
                if(sound)sound.Play();
            }
        }
    }
}