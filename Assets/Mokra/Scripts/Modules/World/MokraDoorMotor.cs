using UnityEngine;
namespace Mokra {
    [DisallowMultipleComponent]
    public sealed class MokraDoorMotor : MonoBehaviour {
        [SerializeField] Transform panel;
        [SerializeField] Vector3 openOffset=new Vector3(0,2.4f,0);
        [SerializeField,Min(.1f)] float seconds=1.2f;
        [SerializeField] bool locked;
        Vector3 closed;
        float travel;
        bool opening;
        void Awake(){if(panel)closed=panel.localPosition;}
        public void Unlock(){locked=false;}
        public void Lock(){locked=true;opening=false;}
        public void Open(){if(!locked)opening=true;}
        public void Close(){opening=false;}
        public void Toggle(){if(opening)Close();else Open();}
        void Update(){if(!panel)return;travel=Mathf.MoveTowards(travel,opening?1:0,Time.deltaTime/seconds);panel.localPosition=closed+openOffset*Mathf.SmoothStep(0,1,travel);}
    }
}
