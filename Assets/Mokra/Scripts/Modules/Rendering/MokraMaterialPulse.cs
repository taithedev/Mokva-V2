using UnityEngine;
namespace Mokra {
    [DisallowMultipleComponent]
    public sealed class MokraMaterialPulse : MonoBehaviour {
        [SerializeField] Renderer target;
        [SerializeField] string property = "_Intensity";
        [SerializeField, Min(0)] float minimum = .5f, maximum = 1.2f, frequency = .4f;
        MaterialPropertyBlock block;
        int propertyId;
        float original;
        bool valid;
        void OnEnable() {
            if(!target) target=GetComponent<Renderer>();
            if(!target || !target.sharedMaterial || !target.sharedMaterial.HasProperty(property)) return;
            propertyId=Shader.PropertyToID(property);
            block=new MaterialPropertyBlock();
            target.GetPropertyBlock(block);
            original=block.HasFloat(propertyId)?block.GetFloat(propertyId):target.sharedMaterial.GetFloat(propertyId);
            valid=true;
        }
        void Update() {
            if(!valid||!target)return;
            target.GetPropertyBlock(block);
            float phase=.5f+.5f*Mathf.Sin(Time.time*frequency*Mathf.PI*2);
            block.SetFloat(propertyId,Mathf.Lerp(minimum,maximum,phase));
            target.SetPropertyBlock(block);
        }
        void OnDisable(){if(valid&&target){target.GetPropertyBlock(block);block.SetFloat(propertyId,original);target.SetPropertyBlock(block);}valid=false;}
    }
}
