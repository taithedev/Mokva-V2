using UnityEngine;

namespace Mokra {
    [RequireComponent(typeof(Rigidbody))]
    public class SinkingPlatform : MonoBehaviour {
        public float delay=.8f, depth=1.8f, sinkSpeed=.7f;
        Rigidbody body;
        Vector3 home;
        float started=-1;
        bool sinking;
        void Awake(){body=GetComponent<Rigidbody>();body.isKinematic=true;home=body.position;}
        void OnCollisionStay(Collision c){
            if(started>=0 || !c.collider.GetComponentInParent<MokraPlayer>())return;
            foreach(var contact in c.contacts)if(Vector3.Dot(contact.normal,Vector3.down)>.4f){started=Time.time;break;}
        }
        void FixedUpdate(){
            if(started>=0&&Time.time-started>=delay)sinking=true;
            if(sinking)body.MovePosition(Vector3.MoveTowards(body.position,home-Vector3.up*depth,sinkSpeed*Time.fixedDeltaTime));
        }
        public void ResetPlatform(){started=-1;sinking=false;body.position=home;}
    }
}