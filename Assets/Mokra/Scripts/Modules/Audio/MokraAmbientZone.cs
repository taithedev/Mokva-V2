using System.Collections.Generic;
using UnityEngine;
namespace Mokra {
    [RequireComponent(typeof(Collider),typeof(AudioSource))]
    public sealed class MokraAmbientZone : MonoBehaviour {
        [SerializeField,Range(0,1)] float volume=.65f;
        [SerializeField,Min(.05f)] float fadeSeconds=1.2f;
        readonly HashSet<Collider> occupants=new HashSet<Collider>();
        AudioSource source;
        void Awake(){source=GetComponent<AudioSource>();source.playOnAwake=false;source.loop=true;source.volume=0;}
        void OnTriggerEnter(Collider other){if(other.GetComponentInParent<MokraPlayer>())occupants.Add(other);}
        void OnTriggerExit(Collider other){occupants.Remove(other);}
        void Update(){occupants.RemoveWhere(c=>!c||!c.gameObject.activeInHierarchy);float target=occupants.Count>0?volume:0;if(target>0&&!source.isPlaying&&source.clip)source.Play();source.volume=Mathf.MoveTowards(source.volume,target,Time.unscaledDeltaTime/fadeSeconds);if(target==0&&source.volume<=0&&source.isPlaying)source.Stop();}
        void OnDisable(){occupants.Clear();if(source){source.Stop();source.volume=0;}}
    }
}
