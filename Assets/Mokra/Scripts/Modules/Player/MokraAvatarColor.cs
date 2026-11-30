using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mokra {
    [DisallowMultipleComponent]
    public sealed class MokraAvatarColor : MonoBehaviour {
        [Serializable] public sealed class Binding {public Renderer renderer; public int materialSlot; public string shaderProperty="_Color";}
        public Binding[] bindings=Array.Empty<Binding>();
        public Renderer[] fur;
        public Color[] colors={Color.white,Color.gray,new Color(.4f,.3f,.2f)};
        public bool followLocalPreferences;
        public MokraServices services;
        public int selected {get;private set;}
        MaterialPropertyBlock block;int[] properties;bool[] valid;
        #region Binding
        void Awake(){if(bindings.Length==0)Configure(fur!=null&&fur.Length>0?fur:GetComponentsInChildren<Renderer>(true));else Rebind();}
        public void Configure(Renderer[] renderers){
            var list=new List<Binding>();foreach(var renderer in renderers){if(!renderer)continue;var materials=renderer.sharedMaterials;for(int slot=0;slot<materials.Length;slot++){var material=materials[slot];if(!material||material.name.IndexOf("Fur",StringComparison.OrdinalIgnoreCase)<0)continue;string property=material.HasProperty("_Color")?"_Color":material.HasProperty("_BaseColor")?"_BaseColor":null;if(property!=null)list.Add(new Binding{renderer=renderer,materialSlot=slot,shaderProperty=property});}}
            bindings=list.ToArray();Rebind();
        }
        public void Rebind(){
            block=new MaterialPropertyBlock();properties=new int[bindings.Length];valid=new bool[bindings.Length];
            for(int i=0;i<bindings.Length;i++){var binding=bindings[i];if(binding==null||!binding.renderer||string.IsNullOrEmpty(binding.shaderProperty))continue;properties[i]=Shader.PropertyToID(binding.shaderProperty);var materials=binding.renderer.sharedMaterials;valid[i]=binding.materialSlot>=0&&binding.materialSlot<materials.Length&&materials[binding.materialSlot]&&materials[binding.materialSlot].HasProperty(properties[i]);}
        }
        void OnEnable(){if(!followLocalPreferences)return;if(!services)services=FindObjectOfType<MokraServices>();if(services){services.Changed+=Refresh;Refresh();}}
        void OnDisable(){if(services)services.Changed-=Refresh;}
        void Refresh(){if(services)ApplyPacked(services.PackedColor);}
        #endregion
        #region Color
        public void Select(int index){if(colors==null||colors.Length==0)return;selected=Mathf.Clamp(index,0,colors.Length-1);Apply(colors[selected]);}
        public void ApplyPacked(int packed){if(packed<0||packed>4095)return;Apply(MokraServices.DecodeColor(packed));}
        public void Apply(Color color){if(block==null||properties.Length!=bindings.Length)Rebind();for(int i=0;i<bindings.Length;i++){if(!valid[i]||!bindings[i].renderer)continue;var binding=bindings[i];binding.renderer.GetPropertyBlock(block,binding.materialSlot);block.SetColor(properties[i],color);binding.renderer.SetPropertyBlock(block,binding.materialSlot);}}
        #endregion
    }
}
