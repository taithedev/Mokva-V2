using UnityEngine;

namespace Mokra {
    public class SurvivalCourse : MonoBehaviour {
        public MokraRound round;
        public SinkingPlatform[] platforms;
        public Transform startPoint;
        public int maxStages=7;
        public int stage {get;private set;}
        public float firstStageSeconds=55, secondsLostPerStage=5;
        public float remaining {get;private set;}
        bool active;
        float nextFinish;
        public void Begin(){
            active=true;stage=1;ResetCourse();
        }
        void ResetCourse(){
            remaining=Mathf.Max(15,firstStageSeconds-(stage-1)*secondsLostPerStage);
            if(platforms!=null)foreach(var p in platforms)if(p)p.ResetPlatform();
            if(startPoint&&round.player){
                round.player.Teleport(startPoint.position,startPoint.rotation);
                var recovery=round.player.GetComponent<MokraRecovery>();if(recovery)recovery.SetCheckpoint(startPoint.position,startPoint.rotation);
            }
            nextFinish=Time.time+.8f;
        }
        void Update(){
            if(!active||!round||round.ended||round.mode!=MokraRound.Mode.DontSplash)return;
            remaining-=Time.deltaTime;
            if(remaining<=0){active=false;round.Caught();}
        }
        public void ReachFinish(){
            if(!active||!round||round.ended||round.mode!=MokraRound.Mode.DontSplash||Time.time<nextFinish)return;
            if(stage>=maxStages){active=false;round.WinSurvival();return;}
            stage++;ResetCourse();
        }
        public void WaterContact(){
            if(!active||!round||round.ended||round.mode!=MokraRound.Mode.DontSplash)return;
            active=false;round.Caught();
        }
    }
}