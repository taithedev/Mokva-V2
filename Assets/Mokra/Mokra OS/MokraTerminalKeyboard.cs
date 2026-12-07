using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
namespace Mokra {
    public sealed class MokraTerminalKeyboard : MonoBehaviour {
        [Serializable] public struct Key {public Collider collider;public string value;public AudioClip clip;}
        public MokraWardrobe screen;public Key[] keys=Array.Empty<Key>();public AudioSource sound;
        [Range(.04f,.5f)]public float cooldown=.12f;public float travel=.006f;
        [Range(0,.02f)]public float contactInset;public bool haptics=true;public float releaseSpeed=.12f;bool shift,caps;
        MokraLocalFinger[] trackedFingers;float nextFingerScan;
        readonly Dictionary<Collider,int> held=new Dictionary<Collider,int>();float[] next,depth,pulse;Vector3[] rest;
        #region Interaction
        void Awake(){Initialize();}
        void Initialize(){next=new float[keys.Length];depth=new float[keys.Length];pulse=new float[keys.Length];rest=new Vector3[keys.Length];for(int i=0;i<keys.Length;i++)if(keys[i].collider)rest[i]=keys[i].collider.transform.localPosition;}
        void Update(){
            if(!screen)return;
            if(screen.canvas&&screen.canvas.enabled&&screen.player&&screen.player.TrackingReady){
                if(trackedFingers==null||Time.unscaledTime>=nextFingerScan){trackedFingers=FindObjectsOfType<MokraLocalFinger>();nextFingerScan=Time.unscaledTime+2;}
                foreach(var finger in trackedFingers){if(!finger)continue;var collider=finger.GetComponent<Collider>();if(!MokraLocalFinger.Accept(collider,out _)||finger.owner.proxy!=screen.player)continue;
                    int target=-1;for(int key=0;key<keys.Length;key++)if(keys[key].collider&&keys[key].collider.enabled&&keys[key].collider.bounds.Intersects(collider.bounds)){target=key;break;}
                    if(held.TryGetValue(collider,out int old)&&old!=target)Exit(collider);
                    if(target>=0)Enter(target,collider);
                }
            }
            if(held.Count>0)foreach(var finger in held.Keys.Where(f=>!MokraLocalFinger.Accept(f,out _)).ToArray())Exit(finger);
            for(int i=0;i<keys.Length;i++)if(keys[i].collider){depth[i]=Mathf.MoveTowards(depth[i],held.ContainsValue(i)||Time.unscaledTime<pulse[i]?travel:0,Time.unscaledDeltaTime*Mathf.Max(.01f,releaseSpeed));keys[i].collider.transform.localPosition=rest[i]-Vector3.up*depth[i];}
            if(Application.isEditor&&(!screen.player||!screen.player.VRActive)&&Mouse.current!=null&&Mouse.current.leftButton.wasPressedThisFrame&&screen.viewCamera){var ray=screen.viewCamera.ScreenPointToRay(Mouse.current.position.ReadValue());if(Physics.Raycast(ray,out var hit,screen.reach,~(1<<2),QueryTriggerInteraction.Collide))for(int i=0;i<keys.Length;i++)if(hit.collider==keys[i].collider){Press(i);break;}}
        }
        public void Enter(int index,Collider finger){if(index<0||index>=keys.Length||!screen||!MokraLocalFinger.Accept(finger,out var local)||held.ContainsKey(finger)||!keys[index].collider)return;if(contactInset>0){var bounds=keys[index].collider.bounds;bounds.Expand(-contactInset*2);if(!bounds.Contains(finger.bounds.center))return;}held[finger]=index;Press(index);if(haptics)MokraHaptics.Pulse(local.left,.15f,.025f);}
        public void Exit(Collider finger){if(held.TryGetValue(finger,out int key)&&keys[key].value=="SHIFT")shift=false;held.Remove(finger);}
        public void Exit(int index,Collider finger){if(finger&&held.TryGetValue(finger,out int active)&&active==index)Exit(finger);}
        public void Press(int index){
            if(!screen||!isActiveAndEnabled||index<0||index>=keys.Length)return;if(next==null||next.Length!=keys.Length)Initialize();if(Time.unscaledTime<next[index])return;next[index]=Time.unscaledTime+cooldown;pulse[index]=Time.unscaledTime+.06f;if(sound&&sound.clip)sound.PlayOneShot(keys[index].clip?keys[index].clip:sound.clip,PlayerPrefs.GetFloat("Mokra.OS.Volume",.3f));
            string value=keys[index].value;if(value=="ENTER")screen.PhysicalEnter();else if(value=="BACK")screen.PhysicalBackspace();else if(value=="HOME")screen.OpenScreen(MokraOS.Screen.Home);else if(value=="ESC")screen.PhysicalEscape();else if(value=="TAB")screen.PhysicalTab();else if(value=="CAPS")caps=!caps;else if(value=="SHIFT")shift=!shift;else if(value.Length==1){char c=value[0];if(char.IsLetter(c))c=shift^caps?char.ToUpperInvariant(c):char.ToLowerInvariant(c);else if(shift){const string plain="1234567890-=[]\\;',./",symbols="!@#$%^&*()_+{}|:\"<>?";int symbol=plain.IndexOf(c);if(symbol>=0)c=symbols[symbol];}screen.PhysicalKey(c);if(!held.Values.Any(k=>keys[k].value=="SHIFT"))shift=false;}else screen.PhysicalCommand(value);
        }
        void OnDisable(){held.Clear();shift=false;if(rest!=null)for(int i=0;i<keys.Length&&i<rest.Length;i++)if(keys[i].collider)keys[i].collider.transform.localPosition=rest[i];if(depth!=null)Array.Clear(depth,0,depth.Length);if(pulse!=null)Array.Clear(pulse,0,pulse.Length);}
        #endregion
    }
}
