using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Mokra {
    [InitializeOnLoad]
    public static class MokraPlayerAppearanceFix {
        static double playStarted;
        static MokraPlayerAppearanceFix(){EditorApplication.update+=Poll;EditorApplication.update+=PlayAuditTick;}
        static void Poll(){
            const string request="Temp/MokraPlayerAppearance.request";
            if(!File.Exists(request)||EditorApplication.isCompiling||EditorApplication.isUpdating)return;
            string action=File.ReadAllText(request).Trim();File.Delete(request);
            try{if(action=="audit")Audit();if(action=="apply")ApplyAndVerify();if(action=="playaudit"){SessionState.SetBool("Mokra.Appearance.PlayAudit",true);playStarted=0;EditorApplication.EnterPlaymode();}}
            catch(Exception error){File.WriteAllText("Logs/MokraPlayerAppearance.error",error.ToString());Debug.LogException(error);}
        }
        static void PlayAuditTick(){
            if(!SessionState.GetBool("Mokra.Appearance.PlayAudit",false)||!EditorApplication.isPlaying)return;
            if(playStarted==0){playStarted=EditorApplication.timeSinceStartup;return;}
            if(EditorApplication.timeSinceStartup-playStarted<8)return;
            try{Audit();}finally{SessionState.SetBool("Mokra.Appearance.PlayAudit",false);EditorApplication.ExitPlaymode();}
        }
        [MenuItem("Mokra/Player/Audit Appearance")]
        public static void Audit(){
            var scene=SceneManager.GetActiveScene();var services=UnityEngine.Object.FindObjectOfType<MokraServices>();
            File.WriteAllText("Logs/MokraPlayerAppearance.json",JsonConvert.SerializeObject(new{
                scene=scene.path,playing=Application.isPlaying,ambient=RenderSettings.ambientMode.ToString(),ambientIntensity=RenderSettings.ambientIntensity,
                ambientLight=C(RenderSettings.ambientLight),bakedProbes=LightmapSettings.lightProbes?LightmapSettings.lightProbes.count:0,
                color=services?new{packed=services.PackedColor,loaded=services.ColorLoaded,rgb=C(services.PlayerColor)}:null,
                bodies=scene.GetRootGameObjects().SelectMany(go=>go.GetComponentsInChildren<SkinnedMeshRenderer>(true)).Where(body=>body.name=="Mokra_Body").Select(body=>new{
                    body.name,active=body.gameObject.activeInHierarchy,body.enabled,probeUsage=body.lightProbeUsage.ToString(),probeAnchor=body.probeAnchor?body.probeAnchor.name:"none",probe=Probe(body),
                    materials=body.sharedMaterials.Select((material,slot)=>MaterialInfo(body,material,slot))
                })
            },Formatting.Indented));
        }
        static object MaterialInfo(Renderer body,Material material,int slot){
            if(!material)return new{missing=true};var block=new MaterialPropertyBlock();body.GetPropertyBlock(block,slot);
            return new{material=AssetDatabase.GetAssetPath(material),shader=material.shader.name,supported=material.shader.isSupported,errors=ShaderUtil.ShaderHasError(material.shader),
                color=material.HasProperty("_Color")?C(material.GetColor("_Color")):null,baseColor=material.HasProperty("_BaseColor")?C(material.GetColor("_BaseColor")):null,
                hasOverride=!block.isEmpty,overrideColor=C(block.GetColor("_Color")),overrideBase=C(block.GetColor("_BaseColor"))};
        }
        static float[] Probe(Renderer body){LightProbes.GetInterpolatedProbe(body.probeAnchor?body.probeAnchor.position:body.bounds.center,body,out var sh);return new[]{sh[0,0],sh[1,0],sh[2,0]};}
        static float[] C(Color color)=>new[]{color.r,color.g,color.b,color.a};
        [MenuItem("Mokra/Player/Fix Shared Avatar Appearance")]
        public static void ApplyAndVerify(){
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Stop Play Mode before applying the shared appearance fix");
            Directory.CreateDirectory("Logs/PlayerAppearance");int prefabs=0,avatars=0;
            foreach(string guid in AssetDatabase.FindAssets("t:Prefab",new[]{"Assets/Mokra"})){
                string path=AssetDatabase.GUIDToAssetPath(guid);var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if(!asset||(!asset.GetComponentInChildren<MokraAvatar>(true)&&!asset.GetComponentInChildren<MokraAvatarColor>(true)))continue;
                var root=PrefabUtility.LoadPrefabContents(path);
                try{
                    foreach(var avatar in root.GetComponentsInChildren<MokraAvatar>(true)){MokraAvatarLighting.Ensure(avatar.gameObject).RefreshNow();avatars++;}
                    foreach(var color in root.GetComponentsInChildren<MokraAvatarColor>(true)){MokraAvatarLighting.Ensure(color.gameObject).RefreshNow();color.Rebind();}
                    PrefabUtility.SaveAsPrefabAsset(root,path);prefabs++;
                }finally{PrefabUtility.UnloadPrefabContents(root);}
            }
            var scene=SceneManager.GetActiveScene();
            foreach(var avatar in scene.GetRootGameObjects().SelectMany(go=>go.GetComponentsInChildren<MokraAvatar>(true))){MokraAvatarLighting.Ensure(avatar.gameObject).RefreshNow();avatars++;}
            foreach(var color in scene.GetRootGameObjects().SelectMany(go=>go.GetComponentsInChildren<MokraAvatarColor>(true))){MokraAvatarLighting.Ensure(color.gameObject).RefreshNow();color.Rebind();}
            AssetDatabase.SaveAssets();
            // Record a copy first so current user edits are preserved alongside the fix.
            if(!string.IsNullOrEmpty(scene.path)){EditorSceneManager.SaveScene(scene,"Logs/PlayerAppearance/Before-final-save.unity",true);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);}
            VerifyRendering(prefabs,avatars);Audit();SceneView.RepaintAll();
        }
        static void VerifyRendering(int prefabs,int avatars){
            var original=SceneManager.GetActiveScene();var preview=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);SceneManager.SetActiveScene(preview);
            GameObject sphere=null,cameraObject=null;Material material=null;Texture2D image=null;
            int checks=0;void Require(bool value,string message){if(!value)throw new InvalidOperationException(message);checks++;}
            Color before=Color.black,after=Color.black,red=Color.black,blue=Color.black;
            try{
                RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=Color.black;RenderSettings.ambientIntensity=0;RenderSettings.skybox=null;
                sphere=GameObject.CreatePrimitive(PrimitiveType.Sphere);sphere.name="Mokra_Body";SceneManager.MoveGameObjectToScene(sphere,preview);
                var renderer=sphere.GetComponent<Renderer>();renderer.shadowCastingMode=ShadowCastingMode.Off;
                material=new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/Mokra/Art/Player/Materials/Mokra_Fur.mat"));material.SetColor("_Color",new Color(.44f,.33f,.22f,1));renderer.sharedMaterial=material;
                cameraObject=new GameObject("Appearance verification camera",typeof(Camera));SceneManager.MoveGameObjectToScene(cameraObject,preview);
                var camera=cameraObject.GetComponent<Camera>();camera.scene=preview;camera.transform.position=new Vector3(0,0,-3);camera.orthographic=true;camera.orthographicSize=.65f;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;
                image=new Texture2D(256,256,TextureFormat.RGB24,false);
                Color Render(string file){
                    var target=RenderTexture.GetTemporary(256,256,24);var previous=RenderTexture.active;
                    try{camera.targetTexture=target;camera.Render();RenderTexture.active=target;image.ReadPixels(new Rect(0,0,256,256),0,0);image.Apply();if(file!=null)File.WriteAllBytes("Logs/PlayerAppearance/"+file+".png",image.EncodeToPNG());var pixels=image.GetPixels(80,80,96,96);Color mean=Color.black;foreach(var pixel in pixels)mean+=pixel;return mean/pixels.Length;}
                    finally{camera.targetTexture=null;RenderTexture.active=previous;RenderTexture.ReleaseTemporary(target);}
                }
                before=Render("Before");var lighting=MokraAvatarLighting.Ensure(sphere);lighting.minimumAmbient=.2f;lighting.RefreshNow();after=Render("After");
                Require(after.grayscale>.025f&&after.grayscale>before.grayscale+.015f,"Avatar must remain visibly coloured with zero scene lights and ambient");
                Require(renderer.lightProbeUsage==LightProbeUsage.CustomProvided,"Avatar receives its sampled/fallback light probe");
                Require(preview.GetRootGameObjects().SelectMany(go=>go.GetComponentsInChildren<Light>()).Count()==0,"Appearance fix adds no lights");
                UnityEngine.Object.DestroyImmediate(material);material=new Material(Shader.Find("Universal Render Pipeline/Lit")){name="Verification Fur"};renderer.sharedMaterial=material;
                var tint=sphere.AddComponent<MokraAvatarColor>();tint.bindings=new[]{new MokraAvatarColor.Binding{renderer=renderer,materialSlot=0,shaderProperty="_Color"}};tint.Rebind();
                Require(tint.bindings[0].shaderProperty=="_BaseColor","URP tint resolves the active BaseColor property");
                tint.Apply(Color.red);lighting.RefreshNow();red=Render("URP-Red");tint.Apply(Color.blue);lighting.RefreshNow();blue=Render("URP-Blue");
                Require(red.r>red.b*2&&red.r>.05f&&blue.b>blue.r*2&&blue.b>.05f,"Actual rendered colour changes between red and blue");
                var block=new MaterialPropertyBlock();
                for(int r=0;r<10;r++)for(int g=0;g<10;g++)for(int b=0;b<10;b++){
                    var color=new Color(r/9f,g/9f,b/9f,1);tint.Apply(color);renderer.GetPropertyBlock(block,0);Require(Vector4.Distance(block.GetColor("_BaseColor"),color)<.0001f,"Saved RGB must be preserved");
                    Require(block.GetVector("unity_SHAr").w>0,"RGB updates must preserve avatar lighting");
                }
                tint.Apply(Color.black);lighting.RefreshNow();renderer.GetPropertyBlock(block,0);Require(block.GetColor("_BaseColor")==Color.black,"An intentionally selected black tint is not overwritten");
                Require(!ShaderUtil.ShaderHasError(Shader.Find("Mokra/Fur")),"Shared fur shader compiles");
            }finally{
                if(image)UnityEngine.Object.DestroyImmediate(image);if(sphere)UnityEngine.Object.DestroyImmediate(sphere);if(cameraObject)UnityEngine.Object.DestroyImmediate(cameraObject);if(material)UnityEngine.Object.DestroyImmediate(material);
                SceneManager.SetActiveScene(original);EditorSceneManager.CloseScene(preview,true);
            }
            File.WriteAllText("Logs/PlayerAppearance/Verification.json",JsonConvert.SerializeObject(new{passed=true,checks,prefabs,avatars,before=C(before),after=C(after),red=C(red),blue=C(blue),sceneLightsAdded=0},Formatting.Indented));
        }
    }
}
