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
        Color applied;bool hasApplied;float nextServices;
        #region Binding
        void Awake(){MokraAvatarLighting.Ensure(gameObject);if(bindings.Length==0)Configure(fur!=null&&fur.Length>0?fur:GetComponentsInChildren<Renderer>(true));else Rebind();}
        static string TintProperty(Material material)=>material.HasProperty("_BaseColor")?"_BaseColor":material.HasProperty("_Color")?"_Color":null;
        public void Configure(Renderer[] renderers){
            var list=new List<Binding>();foreach(var renderer in renderers){if(!renderer)continue;var materials=renderer.sharedMaterials;for(int slot=0;slot<materials.Length;slot++){var material=materials[slot];if(!material||material.name.IndexOf("Fur",StringComparison.OrdinalIgnoreCase)<0)continue;string property=TintProperty(material);if(property!=null)list.Add(new Binding{renderer=renderer,materialSlot=slot,shaderProperty=property});}}
            bindings=list.ToArray();Rebind();
        }
        public void Rebind(){
            block=new MaterialPropertyBlock();properties=new int[bindings.Length];valid=new bool[bindings.Length];hasApplied=false;
            for(int i=0;i<bindings.Length;i++){var binding=bindings[i];if(binding==null||!binding.renderer||string.IsNullOrEmpty(binding.shaderProperty))continue;var materials=binding.renderer.sharedMaterials;if(binding.materialSlot>=0&&binding.materialSlot<materials.Length&&materials[binding.materialSlot]&&(binding.shaderProperty=="_Color"||binding.shaderProperty=="_BaseColor"))binding.shaderProperty=TintProperty(materials[binding.materialSlot])??binding.shaderProperty;properties[i]=Shader.PropertyToID(binding.shaderProperty);valid[i]=binding.materialSlot>=0&&binding.materialSlot<materials.Length&&materials[binding.materialSlot]&&materials[binding.materialSlot].HasProperty(properties[i]);}
        }
        void OnEnable(){if(!followLocalPreferences)return;if(!services)services=FindObjectOfType<MokraServices>();if(services){services.Changed+=Refresh;Refresh();}}
        void OnDisable(){if(services)services.Changed-=Refresh;}
        void Refresh(){if(services)Apply(services.PlayerColor);}
        void LateUpdate(){
            if(!followLocalPreferences)return;
            if(!services&&Time.unscaledTime>=nextServices){nextServices=Time.unscaledTime+1;services=FindObjectOfType<MokraServices>();if(services){services.Changed-=Refresh;services.Changed+=Refresh;}}
            if(services&&(!hasApplied||applied!=services.PlayerColor))Refresh();
        }
        #endregion
        #region Color
        public void Select(int index){if(colors==null||colors.Length==0)return;selected=Mathf.Clamp(index,0,colors.Length-1);Apply(colors[selected]);}
        public void ApplyPacked(int packed){if(packed<0||packed>4095)return;Apply(MokraServices.DecodeColor(packed));}
        public void Apply(Color color){if(block==null||properties.Length!=bindings.Length)Rebind();for(int i=0;i<bindings.Length;i++){if(!valid[i]||!bindings[i].renderer)continue;var binding=bindings[i];binding.renderer.GetPropertyBlock(block,binding.materialSlot);block.SetColor(properties[i],color);binding.renderer.SetPropertyBlock(block,binding.materialSlot);}applied=color;hasApplied=true;}
        #endregion
    }
}
