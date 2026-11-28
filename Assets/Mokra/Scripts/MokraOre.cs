using UnityEngine;

namespace Mokra {
    public class MokraOre : MonoBehaviour {
        public ScrapItem reward;
        public int taps=4;
        public float cooldown=.6f;
        public Transform dropPoint;
        int progress;
        float next;
        public void Mine(){
            if(Time.time<next||!reward)return;
            next=Time.time+cooldown;
            MokraNoise.Emit(transform.position,8);
            if(++progress<Mathf.Max(1,taps))return;
            progress=0;
            Instantiate(reward,dropPoint?dropPoint.position:transform.position+Vector3.up,Quaternion.identity);
            gameObject.SetActive(false);
        }
    }
}