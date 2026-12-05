using UnityEngine;
using System.Collections.Generic;
using UnityEngine.Rendering;
using Item = Mokra.MokraCosmeticCatalog.Item;

namespace Mokra {
    internal sealed class MokraPreviewStage {
        internal const int Layer = 30;
        static int stageCount;
        readonly GameObject root;
        readonly MokraCosmeticDisplay avatar;
        readonly Camera camera;
        readonly RenderTexture texture;
        readonly Transform turntable;
        readonly MokraAvatarColor color;
        float next;
        bool dirty = true;

        public Texture Source => texture;

        public MokraPreviewStage(MokraCosmeticDisplay prefab, MokraAvatar localAvatar = null) {
            root = new GameObject("Mokra portrait lighting") { hideFlags = HideFlags.DontSave };
            root.transform.position = new Vector3(20 * stageCount++, -300, 0);
            turntable = new GameObject("Portrait turntable").transform;
            turntable.SetParent(root.transform, false);
            avatar = localAvatar ? CopyLocalAvatar(prefab,turntable) : Object.Instantiate(prefab, turntable, false);
            avatar.transform.localPosition = Vector3.zero;
            avatar.transform.localRotation = Quaternion.identity;
            avatar.transform.localScale = Vector3.one;
            avatar.gameObject.SetActive(true);
            foreach(var component in avatar.GetComponentsInChildren<MonoBehaviour>(true))if(!(component is MokraCosmeticDisplay)&&!(component is MokraAvatarColor))component.enabled=false;
            foreach(var collider in avatar.GetComponentsInChildren<Collider>(true))collider.enabled=false;
            foreach(var listener in avatar.GetComponentsInChildren<AudioListener>(true))listener.enabled=false;
            color=avatar.GetComponent<MokraAvatarColor>()??avatar.gameObject.AddComponent<MokraAvatarColor>();color.followLocalPreferences=false;color.Configure(avatar.GetComponentsInChildren<Renderer>(true));
            var renderers = avatar.GetComponentsInChildren<Renderer>(true);
            Bounds bounds = renderers.Length > 0 ? renderers[0].bounds : new Bounds(root.transform.position, Vector3.one);
            foreach (var renderer in renderers) {
                bounds.Encapsulate(renderer.bounds);
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                if (renderer is SkinnedMeshRenderer skinned) skinned.updateWhenOffscreen = true;
            }
            Vector3 center = bounds.center;
            turntable.position = center;
            avatar.transform.position = root.transform.position + (avatar.transform.position - center);
            turntable.localPosition = Vector3.zero;
            if (avatar.face) {
                var direction = Vector3.ProjectOnPlane(avatar.face.forward, Vector3.up);
                if (localAvatar && localAvatar.headBone && localAvatar.eyeL && localAvatar.eyeR) {
                    var localDirection=localAvatar.transform.InverseTransformDirection(
                        (localAvatar.eyeL.position+localAvatar.eyeR.position)*.5f-localAvatar.headBone.position);
                    direction=Vector3.ProjectOnPlane(avatar.transform.TransformDirection(localDirection),Vector3.up);
                }
                if (direction.sqrMagnitude > .01f) turntable.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(direction,Vector3.back,Vector3.up),Vector3.up);
            }
            var cameraObject = new GameObject("Mokra portrait camera");
            cameraObject.transform.SetParent(root.transform, false);
            camera = cameraObject.AddComponent<Camera>();
            camera.enabled = false;
            camera.cameraType = CameraType.Game;
            camera.stereoTargetEye = StereoTargetEyeMask.None;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.055f,.055f,.06f);
            camera.orthographic = true;
            camera.orthographicSize = Mathf.Max(.25f, Mathf.Max(bounds.extents.y, bounds.extents.x) * 1.15f);
            camera.nearClipPlane = .05f;
            camera.farClipPlane = 12;
            camera.cullingMask = 1 << Layer;
            camera.allowHDR = false;
            camera.allowMSAA = false;
            camera.useOcclusionCulling = false;
            cameraObject.transform.localPosition = new Vector3(.35f, .22f,-5.5f);
            cameraObject.transform.LookAt(root.transform.position);
            texture = new RenderTexture(Application.isMobilePlatform ? 256 : 384, Application.isMobilePlatform ? 256 : 384, 16) {
                name = "Mokra rotating portrait", useMipMap = false, antiAliasing = 1
            };
            texture.Create();
            camera.targetTexture = texture;
            Lamp("Key", new Vector3(-2,3,-4), new Color(.87f,.92f,1), 2.3f);
            Lamp("Rim", new Vector3(2,2,3), new Color(.89f,.93f,.86f), 1.55f);
        }

        static MokraCosmeticDisplay CopyLocalAvatar(MokraCosmeticDisplay source, Transform parent) {
            var preview = new GameObject(source.gameObject.name + " Preview").transform;
            preview.SetParent(parent,false);
            var bones = new Dictionary<Transform, Transform> { [source.transform] = preview };
            Transform CopyTransform(Transform original) {
                if (!original || !original.IsChildOf(source.transform)) return null;
                if (bones.TryGetValue(original,out var target)) return target;
                target = new GameObject(original.name).transform;
                target.SetParent(CopyTransform(original.parent),false);
                target.localPosition=original.localPosition;
                target.localRotation=original.localRotation;
                target.localScale=original.localScale;
                bones.Add(original,target);
                return target;
            }
            foreach (var renderer in source.GetComponentsInChildren<Renderer>(true)) {
                if (!renderer.gameObject.activeSelf || source.IsEquippedVisual(renderer.transform)) continue;
                var target=CopyTransform(renderer.transform);
                if (renderer is SkinnedMeshRenderer skin && skin.sharedMesh) {
                    var copy=target.gameObject.AddComponent<SkinnedMeshRenderer>();
                    copy.sharedMesh=skin.sharedMesh;
                    copy.bones=System.Array.ConvertAll(skin.bones, CopyTransform);
                    copy.rootBone=CopyTransform(skin.rootBone);
                    copy.localBounds=skin.localBounds;
                    copy.sharedMaterials=skin.sharedMaterials;
                } else if (renderer is MeshRenderer && renderer.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh) {
                    target.gameObject.AddComponent<MeshFilter>().sharedMesh=filter.sharedMesh;
                    target.gameObject.AddComponent<MeshRenderer>().sharedMaterials=renderer.sharedMaterials;
                }
            }
            var outfit=preview.gameObject.AddComponent<MokraCosmeticDisplay>();
            outfit.catalog=source.catalog;
            outfit.hat=CopyTransform(source.hat);outfit.body=CopyTransform(source.body);
            outfit.leftHand=CopyTransform(source.leftHand);outfit.rightHand=CopyTransform(source.rightHand);
            outfit.back=CopyTransform(source.back);outfit.face=CopyTransform(source.face);
            return outfit;
        }

        void Lamp(string name, Vector3 at, Color color, float intensity) {
            var lamp = new GameObject(name).AddComponent<Light>();
            lamp.transform.SetParent(root.transform, false);
            lamp.transform.localPosition = at;
            lamp.type = LightType.Point;
            lamp.range = 12;
            lamp.color = color;
            lamp.intensity = intensity;
            lamp.cullingMask = 1 << Layer;
            lamp.shadows = LightShadows.None;
        }

        public void Apply(string[] equipped, Item selected) {
            avatar.Apply(equipped, selected);
            foreach (var transform in avatar.GetComponentsInChildren<Transform>(true)) transform.gameObject.layer = Layer;
            dirty = true;
        }

        public string Expression(int index,bool active){
            var meshes=avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true);int at=0;string name="";
            foreach(var mesh in meshes)if(mesh.sharedMesh)for(int i=0;i<mesh.sharedMesh.blendShapeCount;i++){bool selected=at++==index;mesh.SetBlendShapeWeight(i,selected&&active?100:0);if(selected)name=mesh.sharedMesh.GetBlendShapeName(i);}
            dirty=true;return name;
        }
        readonly Dictionary<Renderer,Material[]> originalSurfaces=new Dictionary<Renderer,Material[]>();
        public void TestSurface(Material material){
            foreach(var renderer in avatar.GetComponentsInChildren<Renderer>(true)){
                if(!originalSurfaces.TryGetValue(renderer,out var original)){original=renderer.sharedMaterials;originalSurfaces[renderer]=original;}
                var surfaces=(Material[])original.Clone();for(int i=0;i<surfaces.Length;i++)if(material&&original[i]&&original[i].name.Contains("Fur"))surfaces[i]=material;renderer.sharedMaterials=surfaces;
            }
            dirty=true;
        }
        public void Tint(Color tint){color.Apply(tint);}

        public void Tick(bool visible, bool animate) {
            if (!camera) return;
            if (!visible) { camera.enabled = false; return; }
            if (animate) turntable.Rotate(0, 24f * Time.unscaledDeltaTime, 0);
            bool frame = dirty || (animate && Time.unscaledTime >= next);
            camera.enabled = frame;
            if (frame) { next = Time.unscaledTime + .095f; dirty = false; }
        }

        public void Dispose() {
            if (camera) camera.targetTexture = null;
            texture.Release();
            Object.Destroy(texture);
            Object.Destroy(root);
        }
    }
}
