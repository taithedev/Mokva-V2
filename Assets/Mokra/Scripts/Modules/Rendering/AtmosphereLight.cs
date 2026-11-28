using UnityEngine;

namespace Mokra {
    [RequireComponent(typeof(Light))]
    public class AtmosphereLight : MonoBehaviour {
        public float variation=.1f, speed=1;
        Light lamp;
        float baseline,seed;
        void Awake(){lamp=GetComponent<Light>();baseline=lamp.intensity;seed=Random.Range(0f,500f);}
        void Update(){lamp.intensity=baseline*(1-Mathf.Clamp01(variation)*Mathf.PerlinNoise(seed,Time.time*speed));}
        void OnDisable(){if(lamp)lamp.intensity=baseline;}
    }
}