using UnityEngine;
using UnityEngine.AI;

namespace Mokra {
    [RequireComponent(typeof(NavMeshAgent))]
    public class MonsterBrain : MonoBehaviour {
        public enum State { Patrol, Investigate, Search, Chase, Flee }
        public State state {get;private set;}
        public Transform target,eyes;
        public Transform[] patrol;
        public MokraRound round;
        public LayerMask occlusion=~0;
        public float visionRange=18, visionAngle=100, hearing=1, memorySeconds=6, chaseSpeed=4.5f, patrolSpeed=1.7f;
        NavMeshAgent agent;
        Vector3 lastKnown,home;
        float lastSeen=-100,lastNoise=-100,nextSearch,nextPath;
        Vector3 lastDestination;
        public float blockedHearingMultiplier=.45f, pathRefresh=.18f;
        int index;
        bool runner;
        void Awake() {agent=GetComponent<NavMeshAgent>();home=transform.position;}
        void OnEnable(){MokraNoise.Heard+=Hear;}
        void OnDisable(){MokraNoise.Heard-=Hear;}
        public void ResetBrain(bool flee) {
            runner=flee;state=flee?State.Flee:State.Patrol;
            lastSeen=lastNoise=-100;index=0;nextPath=0;
            if(agent.isOnNavMesh) agent.Warp(home);
        }
        void Hear(Vector3 pos,float radius) {
            if(runner || Time.time-lastSeen<.5f)return;
            Vector3 origin=eyes?eyes.position:transform.position+Vector3.up;
            float reach=radius*hearing;
            if(Physics.Linecast(origin,pos+Vector3.up*.2f,occlusion,QueryTriggerInteraction.Ignore))reach*=blockedHearingMultiplier;
            if(Vector3.Distance(origin,pos)>reach)return;
            lastNoise=Time.time; lastKnown=pos;state=State.Investigate;
        }
        bool Sees() {
            if(!target) return false;
            Vector3 origin=eyes?eyes.position:transform.position+Vector3.up;
            Vector3 delta=target.position+Vector3.up*.85f-origin;
            if(delta.magnitude>visionRange || Vector3.Angle(transform.forward,delta)>visionAngle*.5f) return false;
            if(Physics.Raycast(origin,delta.normalized,out RaycastHit hit,delta.magnitude,occlusion,QueryTriggerInteraction.Ignore))
                return hit.transform==target || hit.transform.IsChildOf(target) || target.IsChildOf(hit.transform);
            return true;
        }
        void Go(Vector3 p,float speed) {
            agent.speed=speed;
            if(Time.time<nextPath && (lastDestination-p).sqrMagnitude<1)return;
            nextPath=Time.time+pathRefresh;lastDestination=p;
            if(agent.isOnNavMesh && NavMesh.SamplePosition(p,out NavMeshHit hit,2,NavMesh.AllAreas)) agent.SetDestination(hit.position);
        }
        void Update() {
            if(!target || !agent.isOnNavMesh) return;
            if(round && round.ended) {agent.isStopped=true;return;}
            agent.isStopped=false;
            float distance=Vector3.Distance(transform.position,target.position);
            if(runner) {
                state=State.Flee;
                Vector3 away=(transform.position-target.position).normalized;
                Go(transform.position+away*5,chaseSpeed);
                if(distance<1.2f && round) round.TagRunner();
                return;
            }
            if(Sees()) {
                state=State.Chase;lastSeen=Time.time;lastKnown=target.position;
                Go(lastKnown,chaseSpeed);
                if(distance<1.3f && round) round.Caught();
                return;
            }
            if(Time.time-lastSeen<memorySeconds || Time.time-lastNoise<memorySeconds) {
                if(Vector3.Distance(transform.position,lastKnown)>1.2f) {
                    state=State.Investigate;Go(lastKnown,patrolSpeed*1.4f);
                } else {
                    state=State.Search;
                    if(Time.time>nextSearch) {
                        nextSearch=Time.time+1.8f;
                        Go(lastKnown+Random.insideUnitSphere*4,patrolSpeed);
                    }
                }
                return;
            }
            state=State.Patrol;
            if(patrol==null || patrol.Length==0) return;
            if(patrol[index] && Vector3.Distance(transform.position,patrol[index].position)<1.2f) index=(index+1)%patrol.Length;
            if(patrol[index]) Go(patrol[index].position,patrolSpeed);
        }
    }
}