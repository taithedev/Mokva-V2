using UnityEngine;

namespace Mokra {
    public class SurvivalGate : MonoBehaviour {
        public SurvivalCourse course;
        public bool water;
        void OnTriggerEnter(Collider c){
            if(!course||!c.GetComponentInParent<MokraPlayer>())return;
            if(water)course.WaterContact();else course.ReachFinish();
        }
    }
}