using UnityEngine;
namespace Mokra {
    [DisallowMultipleComponent]
    public sealed class MokraTextureScroll : MonoBehaviour {
        [SerializeField] Renderer target;
        [SerializeField] Vector2 speed=new Vector2(.04f,0);
        MaterialPropertyBlock block;
        Vector4 original;
        bool valid;
        static readonly int ST=Shader.PropertyToID("_MainTex_ST");
        void OnEnable(){
            if(!target)target=GetComponent<Renderer>();
            if(!target||!target.sharedMaterial||!target.sharedMaterial.HasProperty("_MainTex"))return;
            block=new MaterialPropertyBlock();
            target.GetPropertyBlock(block);
            var scale=target.sharedMaterial.GetTextureScale("_MainTex");var offset=target.sharedMaterial.GetTextureOffset("_MainTex");
            original=block.HasVector(ST)?block.GetVector(ST):new Vector4(scale.x,scale.y,offset.x,offset.y);
            valid=true;
        }
        void Update(){if(!valid||!target)return;target.GetPropertyBlock(block);block.SetVector(ST,new Vector4(original.x,original.y,Mathf.Repeat(original.z+Time.time*speed.x,1),Mathf.Repeat(original.w+Time.time*speed.y,1)));target.SetPropertyBlock(block);}
        void OnDisable(){if(valid&&target){target.GetPropertyBlock(block);block.SetVector(ST,original);target.SetPropertyBlock(block);}valid=false;}
    }
}
