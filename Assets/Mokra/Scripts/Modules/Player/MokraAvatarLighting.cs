using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Mokra {
    // Dynamic characters must remain readable even when a map has no baked
    // probes. This supplies only the avatar's indirect-light uniforms.
    [ExecuteAlways, DefaultExecutionOrder(250), DisallowMultipleComponent]
    public sealed class MokraAvatarLighting : MonoBehaviour {
        [Range(0, .5f)] public float minimumAmbient = .2f;
        static readonly Vector3[] Directions={Vector3.up,Vector3.down,Vector3.left,Vector3.right,Vector3.forward,Vector3.back};
        static readonly int[] SH={Shader.PropertyToID("unity_SHAr"),Shader.PropertyToID("unity_SHAg"),Shader.PropertyToID("unity_SHAb"),Shader.PropertyToID("unity_SHBr"),Shader.PropertyToID("unity_SHBg"),Shader.PropertyToID("unity_SHBb"),Shader.PropertyToID("unity_SHC")};
        sealed class Target {public Renderer renderer;public LightProbeUsage original;public Vector3 sampled;}
        readonly List<Target> targets=new List<Target>();
        readonly SphericalHarmonicsL2[] coefficients=new SphericalHarmonicsL2[1];
        readonly Color[] samples=new Color[6];
        readonly List<Vector4> converted=new List<Vector4>(1);
        MaterialPropertyBlock conversion,block;
        float nextRefresh,nextCollect;
        public static MokraAvatarLighting Ensure(GameObject root){var lighting=root.GetComponent<MokraAvatarLighting>();return lighting?lighting:root.AddComponent<MokraAvatarLighting>();}
        void OnEnable(){Collect();RefreshNow();}
        void Collect(){
            targets.RemoveAll(target=>!target.renderer);
            foreach(var renderer in GetComponentsInChildren<Renderer>(true)){
                if(!(renderer is SkinnedMeshRenderer)&&renderer.name!="Mokra_Body")continue;
                if(targets.Exists(target=>target.renderer==renderer))continue;
                targets.Add(new Target{renderer=renderer,original=renderer.lightProbeUsage,sampled=Vector3.positiveInfinity});
            }
            nextCollect=Time.realtimeSinceStartup+2;
        }
        void LateUpdate(){
            if(Time.realtimeSinceStartup>=nextCollect)Collect();
            bool moved=false;foreach(var target in targets)if(target.renderer&&(Anchor(target.renderer)-target.sampled).sqrMagnitude>.25f){moved=true;break;}
            if(moved||Time.realtimeSinceStartup>=nextRefresh)RefreshNow();
        }
        static Vector3 Anchor(Renderer renderer)=>renderer.probeAnchor?renderer.probeAnchor.position:renderer.bounds.center;
        public void RefreshNow(){
            if(conversion==null)conversion=new MaterialPropertyBlock();if(block==null)block=new MaterialPropertyBlock();
            foreach(var target in targets){
                var renderer=target.renderer;if(!renderer)continue;
                target.sampled=Anchor(renderer);
                LightProbes.GetInterpolatedProbe(target.sampled,renderer,out var probe);
                probe.Evaluate(Directions,samples);
                var least=new Vector3(float.PositiveInfinity,float.PositiveInfinity,float.PositiveInfinity);
                foreach(var sample in samples){least.x=Mathf.Min(least.x,sample.r);least.y=Mathf.Min(least.y,sample.g);least.z=Mathf.Min(least.z,sample.b);}
                // Retain probe direction and scene colour; lift only channels
                // whose darkest sampled direction would crush the avatar.
                probe.AddAmbientLight(new Color(Mathf.Max(0,minimumAmbient-least.x),Mathf.Max(0,minimumAmbient-least.y),Mathf.Max(0,minimumAmbient-least.z),1));
                coefficients[0]=probe;conversion.Clear();conversion.CopySHCoefficientArraysFrom(coefficients);
                renderer.lightProbeUsage=LightProbeUsage.CustomProvided;
                renderer.GetPropertyBlock(block);CopySH(block);renderer.SetPropertyBlock(block);
                var materials=renderer.sharedMaterials;
                for(int slot=0;slot<materials.Length;slot++){renderer.GetPropertyBlock(block,slot);CopySH(block);renderer.SetPropertyBlock(block,slot);}
            }
            nextRefresh=Time.realtimeSinceStartup+.25f;
        }
        void CopySH(MaterialPropertyBlock destination){
            for(int index=0;index<SH.Length;index++){converted.Clear();conversion.GetVectorArray(SH[index],converted);if(converted.Count>0)destination.SetVector(SH[index],converted[0]);}
        }
        void OnDisable(){foreach(var target in targets)if(target.renderer)target.renderer.lightProbeUsage=target.original;targets.Clear();}
    }
}
