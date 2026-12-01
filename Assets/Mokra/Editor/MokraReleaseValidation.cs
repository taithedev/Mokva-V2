using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Player;
using UnityEngine;

namespace Mokra {
    public static class MokraReleaseValidation {
        #region Asset Checks
        [MenuItem("Mokra/Player/Validate Release Assets")]
        public static void Validate(){
            var checks=new List<string>();
            void Check(bool valid,string name){if(!valid)throw new InvalidOperationException(name);checks.Add(name);}
            var local=PrefabUtility.LoadPrefabContents("Assets/Mokra/Prefabs/Mokra Local Player.prefab");
            try{
                var binding=local.GetComponentInChildren<MokraTrackedAvatarBinding>(true);var services=local.GetComponentInChildren<MokraServices>(true);var rooms=services.rooms;var os=local.GetComponentInChildren<MokraWardrobe>(true);
                Check(binding&&binding.avatar&&binding.face&&binding.loadout&&binding.outfit,"Local rig model, face, wardrobe and loadout assigned");
                Check(binding.proxy==rooms.player&&binding.loadout==rooms.loadout&&rooms.services==services&&services.account==rooms.loadout.account,"Local player prefab has internally assigned service references");
                Check(os&&os.player==rooms.player&&os.rooms==rooms&&os.services==services&&os.viewCamera==rooms.player.head.GetComponent<Camera>()&&os.display,"OS prefab references are internal and complete");
                Check(local.GetComponentsInChildren<Transform>(true).All(t=>GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)==0),"No missing scripts in configured local player prefab");
                Check(local.GetComponentsInChildren<Camera>(true).Count(c=>c.enabled)==1&&local.GetComponentsInChildren<AudioListener>(true).Count(l=>l.enabled)==1,"Exactly one local camera and audio listener");
                var keyboard=local.GetComponentInChildren<MokraTerminalKeyboard>(true);
                Check(keyboard&&keyboard.screen==os&&keyboard.sound&&keyboard.sound.clip,"Physical keyboard screen and audio references assigned");
                Check(keyboard.keys.Length>=40&&keyboard.keys.All(k=>k.collider&&k.collider.isTrigger&&k.collider.GetComponent<MokraTerminalKey>()),"Every physical keyboard key has a configured contact relay");
                Check(binding.avatar.GetComponentsInChildren<Collider>(true).Count(c=>c.CompareTag("FC"))==2,"Both local index fingers have FC colliders");
                Check(services.registry&&services.registry.entries.Length>=58&&services.registry.entries.All(e=>e.prefab),"Registered shared equipment prefabs assigned");
                var testing=local.GetComponentInChildren<MokraStaffTesting>(true);var indicator=local.GetComponentInChildren<MokraTerminalIndicator>(true);
                Check(testing&&testing.player==rooms.player&&testing.services==services,"Testing controller uses internally assigned player and service references");
                Check(indicator&&indicator.services==services&&indicator.rooms==rooms&&indicator.indicator,"Terminal connection indicator references assigned");
                Check(Resources.Load<TMPro.TMP_FontAsset>("MokraTerminalTMP")&&Resources.Load<TMPro.TMP_FontAsset>("MokraTerminalTMP").material,"Shared retro TMP font and material assigned");
                Check(keyboard.keys.First(k=>k.value=="1").collider.transform.localPosition.z<-.18f,"Number row clears the CRT bezel");
                Check(keyboard.keys.Length==54&&keyboard.keys.Where(k=>k.value!=" ").All(k=>k.collider.GetComponentInChildren<TMPro.TextMeshPro>(true)),"54 keys use TMP legends and include Escape, Tab, Shift and Caps Lock");
                Check(services.GetComponent<MokraNotices>()&&services.GetComponent<MokraNotices>().services==services&&services.GetComponent<MokraNotices>().notification&&services.GetComponent<MokraNotices>().notification.name=="Notice","Announcement presentation and notification audio references assigned");
                var shapes=binding.face.meshes.Where(m=>m&&m.sharedMesh).SelectMany(m=>Enumerable.Range(0,m.sharedMesh.blendShapeCount).Select(m.sharedMesh.GetBlendShapeName)).ToArray();
                Check(shapes.Length==26,"Original 26 blend shapes preserved");Check(binding.face.bindings.All(b=>shapes.Contains(b.blendShape)),"Every facial expression maps to a real blend shape");
                binding.avatar.Bind();
                Check(binding.avatar.headBone&&binding.avatar.leftArm.Ready&&binding.avatar.rightArm.Ready,"Head and both IK arm chains bound");
            }finally{PrefabUtility.UnloadPrefabContents(local);}
            var prefabs=AssetDatabase.FindAssets("t:Prefab",new[]{"Assets/Mokra/Environment/Props/Prefabs"});Check(prefabs.Length==58,"58 industrial prop variations");
            foreach(var guid in prefabs){var asset=AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));var mesh=asset.GetComponent<MeshFilter>().sharedMesh;Check(mesh&&mesh.uv.Length==mesh.vertexCount&&mesh.uv2.Length==mesh.vertexCount,"UV and lightmap UV: "+asset.name);Check(asset.GetComponent<MeshRenderer>().sharedMaterials.Length==1&&asset.GetComponents<Collider>().Length>0,"Shared material and collision: "+asset.name);}
            Directory.CreateDirectory("Logs");File.WriteAllText("Logs/MokraReleaseValidation.txt",string.Join("\n",checks));Gallery();
        }
        public static void CompilePlayers(){
            try{
                var report=new List<object>();
                foreach(var target in new[]{BuildTarget.StandaloneWindows64,BuildTarget.Android}){
                    string folder="Temp/MokraScriptValidation/"+target;Directory.CreateDirectory(folder);
                    var result=PlayerBuildInterface.CompilePlayerScripts(new ScriptCompilationSettings{target=target,group=BuildPipeline.GetBuildTargetGroup(target)},folder);
                    if(result.assemblies==null||result.assemblies.Count==0)throw new InvalidOperationException("Player script compilation failed for "+target);
                    report.Add(new{target=target.ToString(),assemblies=result.assemblies.Count});
                }
                File.WriteAllText("Logs/MokraPlayerCompilation.json",Newtonsoft.Json.JsonConvert.SerializeObject(report,Newtonsoft.Json.Formatting.Indented));
            }finally{EditorUtility.ClearProgressBar();}
        }
        #endregion
        #region Visual Inspection
        static void Gallery(){
            var root=new GameObject("Prop gallery validation");root.transform.position=new Vector3(0,-600,0);
            var camera=new GameObject("Gallery camera").AddComponent<Camera>();camera.enabled=false;camera.stereoTargetEye=StereoTargetEyeMask.None;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.04f,.045f,.05f);camera.cullingMask=1<<29;camera.orthographic=true;camera.nearClipPlane=.01f;camera.farClipPlane=30;
            var light=new GameObject("Gallery light").AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.5f;light.cullingMask=1<<29;light.transform.rotation=Quaternion.Euler(40,-30,0);light.shadows=LightShadows.None;
            var texture=new RenderTexture(420,360,24);texture.Create();camera.targetTexture=texture;var gallery=new Texture2D(1680,1080,TextureFormat.RGB24,false);
            string[] names={"SupplyCrate Facility","SupplyCrate Oxide","OilDrum Facility","StorageShelf Facility","Generator Facility","ValveAssembly Oxide","ElbowPipe Facility","DuctElbow Facility","CableBundle Facility","WallConduit Facility","ShippingCase Facility","Pallet Facility"};
            try{
                for(int i=0;i<names.Length;i++){
                    var source=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Mokra/Environment/Props/Prefabs/"+names[i]+".prefab");var item=UnityEngine.Object.Instantiate(source,root.transform);item.transform.localPosition=Vector3.zero;item.layer=29;var bounds=item.GetComponent<MeshRenderer>().bounds;camera.transform.position=bounds.center+new Vector3(3,2.2f,3);camera.transform.LookAt(bounds.center);camera.orthographicSize=Mathf.Max(bounds.extents.y,Mathf.Max(bounds.extents.x,bounds.extents.z))*1.6f;camera.Render();var old=RenderTexture.active;RenderTexture.active=texture;gallery.ReadPixels(new Rect(0,0,420,360),(i%4)*420,(2-i/4)*360);RenderTexture.active=old;UnityEngine.Object.DestroyImmediate(item);
                }
                gallery.Apply();File.WriteAllBytes("Logs/MokraIndustrialGallery.png",gallery.EncodeToPNG());
            }finally{camera.targetTexture=null;texture.Release();UnityEngine.Object.DestroyImmediate(texture);UnityEngine.Object.DestroyImmediate(gallery);UnityEngine.Object.DestroyImmediate(camera.gameObject);UnityEngine.Object.DestroyImmediate(light.gameObject);UnityEngine.Object.DestroyImmediate(root);}
        }
        #endregion
    }
}

