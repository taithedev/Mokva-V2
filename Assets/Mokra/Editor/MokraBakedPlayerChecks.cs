using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Mokra {
 public static class MokraBakedPlayerChecks {
  class TestPeer:Photon.Realtime.Player { public TestPeer():base("Lighting test",9876,false){} }
  [MenuItem("Mokra/Lighting/Verify Player Baked Lighting")]
  public static void Verify() {
   var b=new StringBuilder();var roots=SceneManager.GetActiveScene().GetRootGameObjects();
   void Require(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
   foreach(var body in roots.SelectMany(r=>r.GetComponentsInChildren<SkinnedMeshRenderer>(true)).Where(r=>r.name=="Mokra_Body")) {
    Require((body.lightProbeUsage==LightProbeUsage.BlendProbes||body.lightProbeUsage==LightProbeUsage.CustomProvided&&body.GetComponentInParent<MokraAvatarLighting>())&&body.probeAnchor,"Invalid probe settings");
    var m=body.sharedMesh;Require(m&&m.normals.Length==m.vertexCount&&m.tangents.Length==m.vertexCount,"Missing normals/tangents");
    Require(m.normals.All(n=>n.sqrMagnitude>.5f&&n.sqrMagnitude<1.5f),"Invalid normals");
    Require(body.bones.All(t=>t)&&body.bones.Length==m.bindposes.Length,"Missing skin bone");
    foreach(var mat in body.sharedMaterials)Require(mat&&mat.shader&&mat.shader.isSupported&&!ShaderUtil.ShaderHasError(mat.shader),"Broken material/shader");
    b.AppendLine("PASS mesh/rig/materials/Blend Probes/torso anchor: "+body.name+" at "+body.bounds.center);
   }
   foreach(var root in roots.Where(r=>r.name=="Rig"||r.name=="Mokra Live Services"))foreach(var t in root.GetComponentsInChildren<Transform>(true)) {
    Require(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)==0,"Missing player script: "+t.name);
    foreach(var c in t.GetComponents<Component>().Where(c=>c)) {var so=new SerializedObject(c);var p=so.GetIterator();while(p.NextVisible(true))if(p.propertyType==SerializedPropertyType.ObjectReference)Require(p.objectReferenceValue||p.objectReferenceInstanceIDValue==0,"Broken reference "+t.name+"/"+p.propertyPath);}
   }
   var remoteAsset=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Mokra/Prefabs/Mokra Network Avatar.prefab");
   var host=new GameObject("Temporary RGB verification"){hideFlags=HideFlags.HideAndDontSave};host.SetActive(false);
   MokraRemoteRig remote=null;
   try {
    var rooms=host.AddComponent<MokraRooms>();rooms.remoteRig=remoteAsset.GetComponent<MokraRemoteRig>();
    var peer=new TestPeer();var method=typeof(MokraRooms).GetMethod("UpdatePeer",BindingFlags.Instance|BindingFlags.NonPublic);
    var peers=(Dictionary<int,MokraRemoteRig>)typeof(MokraRooms).GetField("peers",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(rooms);
    for(int red=0;red<=9;red++)for(int green=0;green<=9;green++)for(int blue=0;blue<=9;blue++) {
     int digits=MokraServices.PackDigits(red,green,blue);peer.CustomProperties["mokra-rgb9"]=digits;
     // Exercise decimal-only updates, with the old legacy property absent.
     method.Invoke(rooms,new object[]{peer});remote=peers[9876];
     var color=remote.avatar.GetComponent<MokraAvatarColor>();var expected=new Color(red/9f,green/9f,blue/9f,1);
     Require(color&&color.bindings.Length>0,"Remote RGB bindings absent");
     foreach(var binding in color.bindings){var block=new MaterialPropertyBlock();binding.renderer.GetPropertyBlock(block,binding.materialSlot);Require(Vector4.Distance(block.GetColor(binding.shaderProperty),expected)<.0001f,"Remote color mismatch");}
     int legacy=MokraServices.DigitsToLegacy(red,green,blue);Require(Mathf.RoundToInt(((legacy>>8)&15)*.6f)==red&&Mathf.RoundToInt(((legacy>>4)&15)*.6f)==green&&Mathf.RoundToInt((legacy&15)*.6f)==blue,"OS digit round trip mismatch");
    }
    peer.CustomProperties.Remove("mokra-rgb9");peer.CustomProperties["mokra-color"]=0xf08;method.Invoke(rooms,new object[]{peer});
    var tint=remote.avatar.GetComponent<MokraAvatarColor>();foreach(var binding in tint.bindings){var block=new MaterialPropertyBlock();binding.renderer.GetPropertyBlock(block,binding.materialSlot);Require(Vector4.Distance(block.GetColor(binding.shaderProperty),MokraServices.DecodeColor(0xf08))<.0001f,"Legacy color fallback failed");}
    b.AppendLine("PASS all 1000 OS RGB combinations through Photon remote update handler, repeated cached-outfit updates, decimal-only updates and legacy fallback (offline simulation).");
    var rb=remote.avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true);Require(rb.All(r=>r.probeAnchor&&(r.lightProbeUsage==LightProbeUsage.BlendProbes||r.lightProbeUsage==LightProbeUsage.CustomProvided&&r.GetComponentInParent<MokraAvatarLighting>())),"Remote prefab lost probe anchors");
   } finally {if(remote)UnityEngine.Object.DestroyImmediate(remote.gameObject);UnityEngine.Object.DestroyImmediate(host);}
   var coverage=roots.FirstOrDefault(r=>r.name=="Mokra Map Probe Coverage");Require(coverage,"Generated probes missing");
   var groups=coverage.GetComponentsInChildren<LightProbeGroup>();var points=groups.SelectMany(g=>g.probePositions.Select(p=>g.transform.TransformPoint(p))).ToArray();
   int blocked=points.Count(p=>Physics.CheckSphere(p,.14f,~0,QueryTriggerInteraction.Ignore));
   b.AppendLine("PROBES="+points.Length+" groups="+groups.Length+" occupied probe positions="+blocked);
   int bakedCount=LightmapSettings.lightProbes?LightmapSettings.lightProbes.count:0;
   b.AppendLine("Baked probe count="+bakedCount);
   if(bakedCount>18) {
    foreach(var body in roots.SelectMany(r=>r.GetComponentsInChildren<SkinnedMeshRenderer>(true)).Where(r=>r.name=="Mokra_Body"&&r.gameObject.activeInHierarchy)) {
     SphericalHarmonicsL2 sh;LightProbes.GetInterpolatedProbe(body.probeAnchor.position,body,out sh);
     Require(sh[0,0]+sh[1,0]+sh[2,0]>.0001f,"Active player still receives zero baked lighting");
     b.AppendLine("PASS active player baked irradiance at torso: "+sh[0,0]+", "+sh[1,0]+", "+sh[2,0]);
    }
    b.AppendLine("Bake present. Live two-client and Quest device performance remain untested.");
   } else b.AppendLine("Bake required before final appearance can be verified.");
   File.WriteAllText("Logs/MokraBakedPlayerChecks.txt",b.ToString());Debug.Log("Mokra baked player checks passed. See Logs/MokraBakedPlayerChecks.txt");
  }
 }
}
