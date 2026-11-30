using UnityEngine;
using UnityEngine.Rendering;
namespace Mokra {
    internal sealed class MokraObjectPreview {
        static int sequence;
        readonly GameObject root;
        readonly Transform pivot;
        readonly Camera camera;
        readonly RenderTexture texture;
        GameObject instance;
        GameObject source;
        float next;
        #region Preview
        public Texture Source=>texture;
        public MokraObjectPreview(){
            root=new GameObject("Equipment preview stage");root.transform.position=new Vector3(30*sequence++,-450,0);
            pivot=new GameObject("Preview pivot").transform;pivot.SetParent(root.transform,false);
            camera=new GameObject("Equipment preview camera").AddComponent<Camera>();camera.transform.SetParent(root.transform,false);camera.enabled=false;camera.stereoTargetEye=StereoTargetEyeMask.None;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.045f,.048f,.05f);camera.orthographic=true;camera.nearClipPlane=.01f;camera.farClipPlane=30;camera.cullingMask=1<<30;camera.allowHDR=false;camera.allowMSAA=false;camera.useOcclusionCulling=false;
            texture=new RenderTexture(256,192,16){name="Equipment preview",antiAliasing=1};texture.Create();camera.targetTexture=texture;
            var light=new GameObject("Equipment preview light").AddComponent<Light>();light.transform.SetParent(root.transform,false);light.type=LightType.Point;light.transform.localPosition=new Vector3(-3,4,-3);light.range=25;light.intensity=5;light.cullingMask=1<<30;light.shadows=LightShadows.None;
        }
        public void Show(GameObject prefab){
            if(source==prefab)return;source=prefab;if(instance)Object.Destroy(instance);if(!prefab)return;
            instance=Object.Instantiate(prefab,pivot,false);
            foreach(var t in instance.GetComponentsInChildren<Transform>(true)){t.gameObject.isStatic=false;t.gameObject.layer=30;}
            foreach(var c in instance.GetComponentsInChildren<Collider>(true))c.enabled=false;
            var renderers=instance.GetComponentsInChildren<Renderer>(true);if(renderers.Length==0)return;
            var bounds=renderers[0].bounds;foreach(var r in renderers){bounds.Encapsulate(r.bounds);r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;}
            instance.transform.position+=root.transform.position-bounds.center;pivot.localRotation=Quaternion.identity;
            float size=Mathf.Max(.15f,Mathf.Max(bounds.extents.x,Mathf.Max(bounds.extents.y,bounds.extents.z)));
            camera.orthographicSize=size*1.65f;camera.transform.localPosition=new Vector3(-3,2,-4).normalized*size*5;camera.transform.LookAt(root.transform.position);next=0;
        }
        public void Tick(bool visible){if(!camera)return;camera.enabled=visible&&instance&&Time.unscaledTime>=next;if(camera.enabled){pivot.Rotate(Vector3.up,24*Time.unscaledDeltaTime,Space.Self);next=Time.unscaledTime+.1f;}}
        public void Dispose(){if(camera)camera.targetTexture=null;texture.Release();Object.Destroy(texture);Object.Destroy(root);}
        #endregion
    }
}
