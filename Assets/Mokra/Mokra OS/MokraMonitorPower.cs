using UnityEngine;

namespace Mokra {
    [ExecuteAlways]
    public sealed class MokraMonitorPower : MonoBehaviour {
        public Canvas screen;
        void OnEnable(){Apply();}
        void LateUpdate(){if(!Application.isPlaying)Apply();}
        void OnDisable(){if(screen)screen.enabled=false;}
        void Apply(){if(screen&&!Application.isPlaying)screen.enabled=false;}
    }
}
