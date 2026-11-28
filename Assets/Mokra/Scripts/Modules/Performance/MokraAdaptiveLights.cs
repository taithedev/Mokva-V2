using UnityEngine;
using UnityEngine.XR;
namespace Mokra {
    [DisallowMultipleComponent]
    public sealed class MokraAdaptiveLights : MonoBehaviour {
        [SerializeField] MokraFacilityLighting lighting;
        [SerializeField,Range(4,24)] int lowBudget=4,highBudget=8;
        [SerializeField,Min(1)] float interval=3;
        [SerializeField,Range(30,120)] float fallbackRefreshRate=72;
        float elapsed, total;
        int frames, original, good;
        void OnEnable(){if(!lighting)lighting=GetComponent<MokraFacilityLighting>();if(lighting){original=lighting.maxRealtimeLights;lighting.maxRealtimeLights=Mathf.Clamp(original,Mathf.Min(lowBudget,highBudget),Mathf.Max(lowBudget,highBudget));}elapsed=total=0;frames=good=0;}
        void Update(){
            if(!lighting)return;
            float dt=Time.unscaledDeltaTime;if(dt<=0||dt>.5f){elapsed=total=0;frames=0;good=0;return;}
            elapsed+=dt;total+=dt;frames++;
            if(elapsed<interval)return;
            float refresh=XRDevice.refreshRate;if(refresh<=0)refresh=fallbackRefreshRate;
            float fps=frames/Mathf.Max(.001f,total);
            int min=Mathf.Min(lowBudget,highBudget),max=Mathf.Max(lowBudget,highBudget);
            if(fps<refresh*.85f){lighting.maxRealtimeLights=Mathf.Max(min,lighting.maxRealtimeLights-1);good=0;}
            else if(fps>refresh*.97f){if(++good>=3){lighting.maxRealtimeLights=Mathf.Min(max,lighting.maxRealtimeLights+1);good=0;}}
            else good=0;
            elapsed=total=0;frames=0;
        }
        void OnDisable(){if(lighting)lighting.maxRealtimeLights=original;}
    }
}
