using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Mokra {
 [InitializeOnLoad] public static class MokraProbeAudit {
  static MokraProbeAudit() { EditorApplication.delayCall += Auto; }
  static void Auto() { if(!SessionState.GetBool("MokraProbeAuditRan",false)) { SessionState.SetBool("MokraProbeAuditRan",true); Audit(); } }
  [MenuItem("Mokra/Lighting/Audit Player Probes")]
  public static void Audit() {
   var b=new StringBuilder(); var scene=SceneManager.GetActiveScene();
   b.AppendLine("Scene="+scene.path+" pipeline="+GraphicsSettings.currentRenderPipeline);
   var roots=scene.GetRootGameObjects();
   foreach(var g in roots.SelectMany(r=>r.GetComponentsInChildren<LightProbeGroup>(true))) b.AppendLine("GROUP "+g.name+" count="+g.probePositions.Length+" bounds="+(g.probePositions.Length>0?g.transform.TransformPoint(g.probePositions[0]).ToString():"empty"));
   b.AppendLine("BAKED PROBES="+(LightmapSettings.lightProbes?LightmapSettings.lightProbes.count:0));
   foreach(var r in roots.SelectMany(o=>o.GetComponentsInChildren<SkinnedMeshRenderer>(true))) {
    b.AppendLine("RENDERER "+r.name+" position="+r.bounds.center+" probes="+r.lightProbeUsage+" anchor="+r.probeAnchor+" root="+r.rootBone+" active="+r.gameObject.activeInHierarchy);
    var mesh=r.sharedMesh; if(mesh) b.AppendLine("MESH verts="+mesh.vertexCount+" normals="+mesh.normals.Length+" tangents="+mesh.tangents.Length+" bones="+r.bones.Length+" blendshapes="+mesh.blendShapeCount);
    SphericalHarmonicsL2 sh; LightProbes.GetInterpolatedProbe(r.bounds.center,r,out sh); b.AppendLine("SH DC="+sh[0,0]+","+sh[1,0]+","+sh[2,0]);
    var block=new MaterialPropertyBlock();
    for(int i=0;i<r.sharedMaterials.Length;i++) { var m=r.sharedMaterials[i]; if(!m) {b.AppendLine("MISSING material="+i);continue;} r.GetPropertyBlock(block,i); b.AppendLine("MAT "+i+" "+AssetDatabase.GetAssetPath(m)+" shader="+m.shader.name+" supported="+m.shader.isSupported+" errors="+ShaderUtil.ShaderHasError(m.shader)+" color="+(m.HasProperty("_Color")?m.GetColor("_Color").ToString():m.HasProperty("_BaseColor")?m.GetColor("_BaseColor").ToString():"none")+" block="+!block.isEmpty+" overrideColor="+block.GetColor("_Color")); }
   }
   foreach(var color in roots.SelectMany(o=>o.GetComponentsInChildren<MokraAvatarColor>(true))) b.AppendLine("COLOR "+color.name+" bindings="+color.bindings.Length+" local="+color.followLocalPreferences+" services="+color.services);
   foreach(var c in roots.SelectMany(o=>o.GetComponentsInChildren<Collider>(true)).Where(c=>c.enabled&&!c.isTrigger).GroupBy(c=>c.GetType().Name))b.AppendLine("COLLIDERS "+c.Key+"="+c.Count());
   Directory.CreateDirectory("Logs"); File.WriteAllText("Logs/MokraProbeAudit.txt",b.ToString()); Debug.Log("Mokra probe audit written to Logs/MokraProbeAudit.txt");
  }
 }
}
