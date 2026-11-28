using UnityEngine;

namespace Mokra {
    public sealed class MokraFacilityLighting : MonoBehaviour {
        public Transform viewer;
        public Light[] fixtures;
        [Range(4,24)] public int maxRealtimeLights=8;
        public float refreshInterval=.2f;
        float nextRefresh;
        Light[] selected;
        float[] scores;

        void OnEnable() {
            int count=Mathf.Clamp(maxRealtimeLights,4,24);
            selected=new Light[count];scores=new float[count];
            nextRefresh=0;
            Refresh();
        }
        void LateUpdate() {
            if(Time.unscaledTime<nextRefresh)return;
            nextRefresh=Time.unscaledTime+Mathf.Max(.05f,refreshInterval);
            Refresh();
        }
        void Refresh() {
            if(!viewer || fixtures==null)return;
            int budget=Mathf.Clamp(maxRealtimeLights,4,24);
            if(selected==null||selected.Length!=budget){selected=new Light[budget];scores=new float[budget];}
            for(int i=0;i<selected.Length;i++){selected[i]=null;scores[i]=float.PositiveInfinity;}
            Vector3 position=viewer.position;
            foreach(var lamp in fixtures) {
                if(!lamp||lamp.bakingOutput.lightmapBakeType==LightmapBakeType.Baked||!lamp.gameObject.activeInHierarchy)continue;
                float distance=(lamp.transform.position-position).sqrMagnitude;
                float range=lamp.range+3;
                if(distance>range*range)continue;
                float score=distance/Mathf.Max(.01f,lamp.range*lamp.range)* (lamp.enabled ? .85f : 1f);
                for(int i=0;i<selected.Length;i++){
                    if(score>=scores[i])continue;
                    for(int j=selected.Length-1;j>i;j--){selected[j]=selected[j-1];scores[j]=scores[j-1];}
                    selected[i]=lamp;scores[i]=score;break;
                }
            }
            foreach(var lamp in fixtures) {
                if(!lamp||lamp.bakingOutput.lightmapBakeType==LightmapBakeType.Baked)continue;
                bool active=false;
                for(int i=0;i<selected.Length;i++)if(selected[i]==lamp){active=true;break;}
                if(lamp.enabled!=active)lamp.enabled=active;
            }
        }
        void OnDisable() {
            if(fixtures==null)return;
            foreach(var lamp in fixtures)if(lamp&&lamp.bakingOutput.lightmapBakeType!=LightmapBakeType.Baked)lamp.enabled=false;
        }
    }
}