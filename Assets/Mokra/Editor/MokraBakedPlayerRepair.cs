using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Mokra {
 public static class MokraBakedPlayerRepair {
  const string GroupRoot="Mokra Map Probe Coverage";
  static readonly string[] Prefabs={"Assets/Mokra/Prefabs/Mokra Network Avatar.prefab","Assets/Mokra/Prefabs/Mokra Local Player.prefab","Assets/Mokra/Prefabs/Mokra Main Local Rig.prefab"};
  [MenuItem("Mokra/Lighting/Repair Player Baked Lighting")]
  public static void Repair() {
   if(EditorApplication.isPlaying||Lightmapping.isRunning)throw new InvalidOperationException("Stop Play Mode / bake before repair.");
   var scene=SceneManager.GetActiveScene(); var roots=scene.GetRootGameObjects();
   var report=new StringBuilder();
   // Snapshot the entire current scene, including unsaved user edits, before changing anything.
   Directory.CreateDirectory("Logs"); if(!File.Exists("Logs/Main-before-probe-repair.unity"))EditorSceneManager.SaveScene(scene,"Logs/Main-before-probe-repair.unity",true);
   var lights=roots.SelectMany(r=>r.GetComponentsInChildren<Light>(true)).ToDictionary(l=>l.GetInstanceID(),l=>EditorJsonUtility.ToJson(l));
   string environment=EditorJsonUtility.ToJson(Lightmapping.lightingSettings);
   string renderSettings=EditorJsonUtility.ToJson(Unsupported.GetSerializedAssetInterfaceSingleton("RenderSettings"));
   var bodies=roots.SelectMany(r=>r.GetComponentsInChildren<SkinnedMeshRenderer>(true)).Where(r=>r.name=="Mokra_Body").ToArray();
   var meshes=bodies.ToDictionary(r=>r.GetInstanceID(),r=>r.sharedMesh);
   var colliderState=roots.SelectMany(r=>r.GetComponentsInChildren<Collider>(true)).ToDictionary(c=>c.GetInstanceID(),c=>EditorJsonUtility.ToJson(c));
   foreach(var root in roots) Configure(root,report,true);
   foreach(string path in Prefabs) {
    if(!AssetDatabase.LoadAssetAtPath<GameObject>(path))continue;
    var prefab=PrefabUtility.LoadPrefabContents(path);
    try {Configure(prefab,report,false); PrefabUtility.SaveAsPrefabAsset(prefab,path);}finally{PrefabUtility.UnloadPrefabContents(prefab);}
   }
   Physics.SyncTransforms();
   var solids=new HashSet<Collider>(roots.Where(r=>r.name!=GroupRoot).SelectMany(r=>r.GetComponentsInChildren<Collider>(false)).Where(c=>c.enabled&&!c.isTrigger&&!c.GetComponentInParent<MokraPlayer>()&&!c.GetComponentInParent<MokraAvatar>()&&!c.GetComponentInParent<Prism.Locomotion.AYLYN.AYLYN>()));
   if(solids.Count==0)throw new InvalidOperationException("No active map collision geometry.");
   Bounds bounds=solids.First().bounds;foreach(var c in solids)bounds.Encapsulate(c.bounds);
   report.AppendLine("Active collision bounds="+bounds);
   var points=new Dictionary<Vector3Int,Vector3>(); int floors=0,uncovered=0;
   bool Clear(Vector3 p)=>!Physics.OverlapSphere(p,.18f,~0,QueryTriggerInteraction.Ignore).Any(solids.Contains);
   void Column(float x,float z) {
    var hits=Physics.RaycastAll(new Vector3(x,bounds.max.y+1,z),Vector3.down,bounds.size.y+2,~0,QueryTriggerInteraction.Ignore).Where(h=>solids.Contains(h.collider)&&h.normal.y>.75f).OrderBy(h=>h.point.y).ToArray();
    float previous=float.NegativeInfinity;
    foreach(var hit in hits) {
     if(hit.point.y-previous<1.5f)continue;
     var start=hit.point+Vector3.up*.25f;
     // A ceiling rejects roof exteriors and surfaces outside this indoor map.
     var ceiling=Physics.RaycastAll(start,Vector3.up,20,~0,QueryTriggerInteraction.Ignore).Where(h=>solids.Contains(h.collider)).OrderBy(h=>h.distance).FirstOrDefault();
     if(!ceiling.collider||ceiling.distance<1.5f||!Clear(hit.point+Vector3.up))continue;
     previous=hit.point.y; floors++;int added=0;
     foreach(float height in new[]{.35f,1.25f,2.25f,3.5f,5.5f,7.5f}) {
      if(height>ceiling.distance+.25f-.25f)break;
      var p=hit.point+Vector3.up*height;if(!Clear(p))continue;
      var key=Vector3Int.RoundToInt(p*10);if(!points.ContainsKey(key)){points.Add(key,p);added++;}
     }
     if(added==0)uncovered++;
    }
   }
   // Two metre spacing across all active indoor floors, including stacked levels.
   for(float x=Mathf.Floor(bounds.min.x/2)*2;x<=bounds.max.x;x+=2)
    for(float z=Mathf.Floor(bounds.min.z/2)*2;z<=bounds.max.z;z+=2)Column(x,z);
   // Centre lines of thin floor colliders catch corridors narrower than the main grid.
   foreach(var c in solids) {var s=c.bounds.size;if(s.y<.8f&&s.x>.5f&&s.z>.5f){Column(c.bounds.center.x,c.bounds.center.z);if(s.x<s.z){for(float z=c.bounds.min.z+.3f;z<c.bounds.max.z;z+=2)Column(c.bounds.center.x,z);}else{for(float x=c.bounds.min.x+.3f;x<c.bounds.max.x;x+=2)Column(x,c.bounds.center.z);}}}
   if(points.Count<4||points.Count>60000)throw new InvalidOperationException("Unexpected probe count "+points.Count+"; scene left unsaved for review.");
   var holder=roots.FirstOrDefault(r=>r.name==GroupRoot);if(!holder){holder=new GameObject(GroupRoot);Undo.RegisterCreatedObjectUndo(holder,"Map probe coverage");}
   // Reuse groups when regenerating; retain existing hand placed groups.
   var chunks=points.Values.GroupBy(p=>new Vector3Int(Mathf.FloorToInt(p.x/16),Mathf.FloorToInt(p.y/16),Mathf.FloorToInt(p.z/16))).ToArray();
   foreach(var old in holder.GetComponentsInChildren<LightProbeGroup>(true)){Undo.RecordObject(old,"Update map probes");old.probePositions=Array.Empty<Vector3>();}
   foreach(var chunk in chunks){string name="Probes "+chunk.Key;var t=holder.transform.Find(name);var go=t?t.gameObject:new GameObject(name);go.transform.SetParent(holder.transform,false);var group=go.GetComponent<LightProbeGroup>();if(!group)group=go.AddComponent<LightProbeGroup>();group.probePositions=chunk.Select(p=>group.transform.InverseTransformPoint(p)).ToArray();EditorUtility.SetDirty(group);}
   foreach(var l in roots.SelectMany(r=>r.GetComponentsInChildren<Light>(true)))if(lights[l.GetInstanceID()]!=EditorJsonUtility.ToJson(l))throw new InvalidOperationException("Light changed: "+l.name);
   if(environment!=EditorJsonUtility.ToJson(Lightmapping.lightingSettings)||renderSettings!=EditorJsonUtility.ToJson(Unsupported.GetSerializedAssetInterfaceSingleton("RenderSettings")))throw new InvalidOperationException("Lighting settings changed");
   foreach(var c in roots.SelectMany(r=>r.GetComponentsInChildren<Collider>(true)))if(colliderState[c.GetInstanceID()]!=EditorJsonUtility.ToJson(c))throw new InvalidOperationException("Collider changed");
   foreach(var body in bodies)if(body.sharedMesh!=meshes[body.GetInstanceID()])throw new InvalidOperationException("Player mesh changed");
   report.AppendLine("Generated "+points.Count+" probes in "+chunks.Length+" groups. Floor samples="+floors+" without probes="+uncovered);
   report.AppendLine("PASS: all scene lights, RenderSettings, LightingSettings, colliders and player mesh references preserved. No bake started.");
   EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
   File.WriteAllText("Logs/MokraBakedPlayerRepair.txt",report.ToString());MokraProbeAudit.Audit();Debug.Log("Mokra baked player repair complete. "+points.Count+" probes placed; bake required.");
  }
  static void Configure(GameObject root,StringBuilder report,bool undo) {
   foreach(var body in root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r=>r.name=="Mokra_Body")) {
    if(undo)Undo.RecordObject(body,"Player probe anchor");
    var anchor=body.bones.FirstOrDefault(b=>b&&b.name.IndexOf("chest",StringComparison.OrdinalIgnoreCase)>=0)??body.bones.FirstOrDefault(b=>b&&b.name.IndexOf("spine",StringComparison.OrdinalIgnoreCase)>=0)??body.rootBone;
    if(!anchor)throw new InvalidOperationException("Missing torso bone on "+body.name);
    body.lightProbeUsage=LightProbeUsage.BlendProbes;body.probeAnchor=anchor;
    EditorUtility.SetDirty(body);if(PrefabUtility.IsPartOfPrefabInstance(body))PrefabUtility.RecordPrefabInstancePropertyModifications(body);
    report.AppendLine("Anchored "+root.name+"/"+body.name+" at "+anchor.name+" "+anchor.position);
   }
   foreach(var tint in root.GetComponentsInChildren<MokraAvatarColor>(true)) {
    if(undo)Undo.RecordObject(tint,"Repair RGB bindings");
    tint.Configure(tint.GetComponentsInChildren<Renderer>(true));EditorUtility.SetDirty(tint);
    if(PrefabUtility.IsPartOfPrefabInstance(tint))PrefabUtility.RecordPrefabInstancePropertyModifications(tint);
    report.AppendLine("RGB "+tint.name+" valid fur bindings="+tint.bindings.Length);
   }
  }
 }
}
