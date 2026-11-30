using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
namespace Mokra {
    public sealed class MokraTerminalKeyboard : MonoBehaviour {
        [Serializable] public struct Key {public Collider collider;public string value;}
        public MokraWardrobe screen;public Key[] keys=Array.Empty<Key>();public AudioSource sound;
        [Range(.04f,.5f)]public float cooldown=.12f;public float travel=.006f;
        readonly Dictionary<Collider,int> held=new Dictionary<Collider,int>();float[] next,depth;Vector3[] rest;
        #region Interaction
        void Awake(){next=new float[keys.Length];depth=new float[keys.Length];rest=new Vector3[keys.Length];for(int i=0;i<keys.Length;i++)if(keys[i].collider)rest[i]=keys[i].collider.transform.localPosition;}
        void Update(){
            if(!screen)return;
            for(int i=0;i<keys.Length;i++)if(keys[i].collider){depth[i]=Mathf.MoveTowards(depth[i],held.ContainsValue(i)?travel:0,Time.unscaledDeltaTime*.08f);keys[i].collider.transform.localPosition=rest[i]-Vector3.up*depth[i];}
            if(Mouse.current!=null&&Mouse.current.leftButton.wasPressedThisFrame&&screen.viewCamera){var ray=screen.viewCamera.ScreenPointToRay(Mouse.current.position.ReadValue());if(Physics.Raycast(ray,out var hit,screen.reach,~(1<<2),QueryTriggerInteraction.Collide))for(int i=0;i<keys.Length;i++)if(hit.collider==keys[i].collider){Press(i);break;}}
        }
        public void Enter(int index,Collider finger){if(index<0||index>=keys.Length||!screen||!finger||!finger.CompareTag("FC")||held.ContainsKey(finger))return;held[finger]=index;Press(index);}
        public void Exit(Collider finger){held.Remove(finger);}
        public void Exit(int index,Collider finger){if(finger&&held.TryGetValue(finger,out int active)&&active==index)held.Remove(finger);}
        public void Press(int index){
            if(!screen||index<0||index>=keys.Length||Time.unscaledTime<next[index])return;next[index]=Time.unscaledTime+cooldown;depth[index]=travel;if(sound&&sound.clip)sound.PlayOneShot(sound.clip,.3f);
            string value=keys[index].value;if(value=="ENTER")screen.PhysicalEnter();else if(value=="BACK")screen.PhysicalBackspace();else if(value=="HOME")screen.OpenScreen(MokraOS.Screen.Home);else if(value.Length==1)screen.PhysicalKey(value[0]);
        }
        void OnDisable(){held.Clear();}
        #endregion
    }
}
