using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class MokraDoorLightingSetup
{
    const string Request = "Temp/MokraDoorLightingRequest";
    const string Report = "Logs/MokraDoorLighting.txt";
    static MokraDoorLightingSetup() { EditorApplication.update += Tick; Lightmapping.bakeCompleted += BakeFinished; }
    static void Tick()
    {
        if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        string action = File.ReadAllText(Request).Trim(); File.Delete(Request);
        try { if (action == "fix") Fix(); else Inspect(); }
        catch (Exception e) { File.WriteAllText(Report, e.ToString()); Debug.LogException(e); }
    }
    static Transform Root()
    {
        return SceneManager.GetActiveScene().GetRootGameObjects()
            .SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Single(t => t.name == "Minecavesdoor");
    }
    static void Inspect()
    {
        var s = SceneManager.GetActiveScene(); var text = new StringBuilder();
        text.AppendLine("Scene: " + s.path + " play=" + EditorApplication.isPlaying + " baking=" + Lightmapping.isRunning);
        text.AppendLine("Pipeline: " + GraphicsSettings.currentRenderPipeline);
        text.AppendLine("Baked probes: " + (LightmapSettings.lightProbes ? LightmapSettings.lightProbes.count : 0));
        text.AppendLine("Lightmaps: " + LightmapSettings.lightmaps.Length);
        foreach (var r in Root().GetComponentsInChildren<MeshRenderer>(true))
        {
            var mf = r.GetComponent<MeshFilter>();
            text.AppendLine(r.name + " bounds=" + r.bounds + " GI=" + r.receiveGI + " probes=" + r.lightProbeUsage + " lightmap=" + r.lightmapIndex + " static=" + GameObjectUtility.GetStaticEditorFlags(r.gameObject));
            text.AppendLine("Mesh: " + AssetDatabase.GetAssetPath(mf.sharedMesh) + " uv2=" + mf.sharedMesh.uv2.Length);
            foreach (var m in r.sharedMaterials) if(m) text.AppendLine("Material: " + AssetDatabase.GetAssetPath(m) + " shader=" + m.shader.name + " base=" + m.GetTexture("_BaseMap"));
        }
        foreach (var p in UnityEngine.Object.FindObjectsOfType<LightProbeGroup>()) text.AppendLine("Probe group: " + p.name + " positions=" + p.probePositions.Length);
        File.WriteAllText(Report, text.ToString());
    }
    [MenuItem("Mokra/Tools/Fix Mine Door URP Lighting")]
    public static void Fix()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || Lightmapping.isRunning)
            throw new InvalidOperationException("Exit Play mode and finish the current bake first.");
        var root = Root(); var panel = root.Find("Door");
        if (!panel) throw new InvalidOperationException("Expected moving Door child.");
        var scene = root.gameObject.scene;
        // Keep a pre-change scene copy outside Assets.
        if (!File.Exists("Logs/Main_before_DoorLighting.unity")) File.Copy(scene.path, "Logs/Main_before_DoorLighting.unity");
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/bluh/Door_Combined_Albedo.png");
        var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/bluh/Door.mat");
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (!texture || !material || !shader) throw new InvalidOperationException("Missing atlas or URP Lit material.");
        Undo.RecordObject(material, "Set Door URP Material");
        material.shader = shader; material.SetTexture("_BaseMap", texture); material.SetColor("_BaseColor", Color.white);
        material.SetFloat("_Metallic", 0); material.SetFloat("_Smoothness", .04f);
        material.SetTexture("_MetallicGlossMap", null); material.DisableKeyword("_METALLICSPECGLOSSMAP");
        material.SetTexture("_OcclusionMap", null); material.DisableKeyword("_OCCLUSIONMAP");
        material.SetTexture("_EmissionMap", null); material.SetColor("_EmissionColor", Color.black); material.DisableKeyword("_EMISSION");
        material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
        material.enableInstancing = true; EditorUtility.SetDirty(material);
        var ti = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(texture));
        ti.sRGBTexture = true; ti.mipmapEnabled = true; ti.alphaIsTransparency = false;
        ti.wrapMode = TextureWrapMode.Clamp; ti.SaveAndReimport();
        var model = (ModelImporter)AssetImporter.GetAtPath("Assets/bluh/PhotoDoor_Atlas.fbx");
        model.generateSecondaryUV = true; model.SaveAndReimport();
        var anchor = root.Find("Door Lighting Anchor");
        if (!anchor)
        {
            var go = new GameObject("Door Lighting Anchor"); Undo.RegisterCreatedObjectUndo(go, "Create Door Probe Anchor");
            anchor = go.transform; anchor.SetParent(root, false);
        }
        var renderer = panel.GetComponent<MeshRenderer>();
        anchor.position = renderer.bounds.center;
        var probeTransform = root.Find("Door Baked Light Probes");
        if (!probeTransform)
        {
            var go = new GameObject("Door Baked Light Probes"); Undo.RegisterCreatedObjectUndo(go, "Create Door Light Probes");
            probeTransform = go.transform; probeTransform.SetParent(root, false);
        }
        var group = probeTransform.GetComponent<LightProbeGroup>();
        if (!group) group = Undo.AddComponent<LightProbeGroup>(probeTransform.gameObject);
        Undo.RecordObject(group, "Position Door Light Probes");
        var meshBounds = panel.GetComponent<MeshFilter>().sharedMesh.bounds;
        var probes = new System.Collections.Generic.List<Vector3>();
        // Probes sit in open space on both sides, away from the solid face and outer walls.
        foreach (float x in new[] { -.65f, 0f, .65f })
            foreach (float y in new[] { -.65f, 0f, .65f })
                foreach (float side in new[] { -1f, 1f })
                {
                    var local = meshBounds.center + new Vector3(meshBounds.extents.x*x, meshBounds.extents.y*y, 0);
                    var world = panel.TransformPoint(local) + panel.forward.normalized * (.4f*side);
                    probes.Add(probeTransform.InverseTransformPoint(world));
                }
        group.probePositions = probes.ToArray();
        foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            Undo.RecordObject(r, "Set Door Baked Probe Lighting");
            var flags = GameObjectUtility.GetStaticEditorFlags(r.gameObject);
            // The leaf must never be static or use a lightmap that stays behind when it moves.
            if (r.transform == panel || r.transform.IsChildOf(panel)) flags = 0;
            GameObjectUtility.SetStaticEditorFlags(r.gameObject, flags);
            r.receiveGI = ReceiveGI.LightProbes; r.lightProbeUsage = LightProbeUsage.BlendProbes;
            r.probeAnchor = anchor; r.lightmapIndex = -1;
            r.shadowCastingMode = ShadowCastingMode.On; r.receiveShadows = true;
            r.sharedMaterials = Enumerable.Repeat(material, r.sharedMaterials.Length).ToArray();
            PrefabUtility.RecordPrefabInstancePropertyModifications(r);
        }
        if (!Lightmapping.lightingSettings) Lightmapping.lightingSettings = new LightingSettings();
        Lightmapping.lightingSettings.bakedGI = true;
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
        Inspect();
        File.AppendAllText(Report, "\nConfigured atlas URP/Lit, UV2 generation, 18 probes and fixed lighting anchor. Starting probe bake.\n");
        SessionState.SetBool("MokraDoorProbeBake", true);
        // Probe-only bake preserves the existing room lightmaps.
        var method = typeof(Lightmapping).GetMethod("BakeLightProbesOnlyAsync", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
        if (method == null) throw new MissingMethodException("Probe-only light bake API unavailable.");
        var started = method.Invoke(null, null);
        if (started is bool && !(bool)started)
        {
            File.AppendAllText(Report, "Probe-only bake unavailable with this lightmapper; starting the scene bake.\n");
            if (!Lightmapping.BakeAsync())
            {
                SessionState.SetBool("MokraDoorProbeBake", false);
                throw new InvalidOperationException("Unity could not start the lighting bake.");
            }
        }
        SceneView.RepaintAll();
    }
    static void BakeFinished()
    {
        if (!SessionState.GetBool("MokraDoorProbeBake", false)) return;
        SessionState.SetBool("MokraDoorProbeBake", false);
        EditorApplication.delayCall += () =>
        {
            Inspect();
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene()); AssetDatabase.SaveAssets();
            File.AppendAllText(Report, "\nPASS: Door lighting bake completed.\n");
            SceneView.RepaintAll();
        };
    }
}
