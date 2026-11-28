using UnityEngine;
namespace Mokra {
    [DisallowMultipleComponent]
    public sealed class MokraDistanceRenderers : MonoBehaviour {
        [SerializeField] Transform viewer;
        [SerializeField] Renderer[] renderers;
        [SerializeField,Min(1)] float distance=35;
        [SerializeField,Min(0)] float hysteresis=5;
        [SerializeField,Min(.1f)] float interval=.5f;
        bool[] original;bool visible=true;float next;
        void OnEnable(){if(!viewer&&Camera.main)viewer=Camera.main.transform;if(renderers==null||renderers.Length==0)renderers=GetComponentsInChildren<Renderer>(true);original=new bool[renderers.Length];for(int i=0;i<renderers.Length;i++)original[i]=renderers[i]&&renderers[i].forceRenderingOff;visible=true;next=0;}
        void Update(){if(!viewer||Time.unscaledTime<next)return;next=Time.unscaledTime+interval;float limit=visible?distance+hysteresis:distance;bool show=(viewer.position-transform.position).sqrMagnitude<=limit*limit;if(show==visible)return;visible=show;for(int i=0;i<renderers.Length;i++)if(renderers[i])renderers[i].forceRenderingOff=original[i]||!visible;}
        void OnDisable(){if(original==null)return;for(int i=0;i<Mathf.Min(original.Length,renderers.Length);i++)if(renderers[i])renderers[i].forceRenderingOff=original[i];}
    }
}
