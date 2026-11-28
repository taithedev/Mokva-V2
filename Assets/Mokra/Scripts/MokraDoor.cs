using System.Collections.Generic;
using UnityEngine;

namespace Mokra {
    public class MokraDoor : MonoBehaviour {
        public Transform panel;
        public Vector3 travel=new Vector3(0,2.5f,0);
        public float speed=2.5f, closeDelay=1, noiseRadius=7;
        public bool locked;
        Vector3 start;
        float until;
        bool open;
        readonly HashSet<Collider> inside=new HashSet<Collider>();
        void Awake(){if(panel)start=panel.localPosition;}
        void OnTriggerStay(Collider c){if(c.GetComponentInParent<MokraPlayer>())inside.Add(c);}
        void OnTriggerExit(Collider c){if(inside.Remove(c))until=Time.time+closeDelay;}
        void FixedUpdate(){
            if(!panel)return;
            inside.RemoveWhere(c=>!c||!c.enabled||!c.gameObject.activeInHierarchy);
            bool next=!locked&&(inside.Count>0||Time.time<until);
            if(next!=open){open=next;MokraNoise.Emit(panel.position,noiseRadius);}
            Vector3 pos=Vector3.MoveTowards(panel.localPosition,start+(open?travel:Vector3.zero),speed*Time.fixedDeltaTime);
            var rb=panel.GetComponent<Rigidbody>();
            if(rb)rb.MovePosition(panel.parent?panel.parent.TransformPoint(pos):pos);else panel.localPosition=pos;
        }
    }
}