#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public sealed class MokraBuildTools : EditorWindow
{
    const string BaseFolder = "Assets/Mokra/Generated Meshes";
    const string ManifestName = "MokraBatch.json";
    const string UndoName = "Mokra Mesh Combine";
    [Serializable] sealed class Manifest { public string scene; public string[] sources; public string[] meshes; public bool singleObject; }
    sealed class Source { public MeshRenderer renderer; public Mesh mesh; public Material[] materials; public string key; }
    sealed class Scan { public List<Source> sources = new List<Source>(); public Dictionary<string,int> skipped = new Dictionary<string,int>(); }
    sealed class Output { public Mesh mesh; public Material[] materials; public List<Source> sources; }
    string groupName = "Mokra Combined";
    bool children = true, generateUV2 = true, allowBaked = true, split = false;
    int vertexBudget = 60000;
    Vector2 scroll;
    string status = "Select static environment objects or a room in the Hierarchy.";
    MessageType statusType = MessageType.Info;

    [MenuItem("Mokra/Build Tools", false, 10)]
    static void Open() { var w = GetWindow<MokraBuildTools>("Mokra Build Tools"); w.minSize = new Vector2(360, 430); }
    void OnEnable() { Selection.selectionChanged += Repaint; }
    void OnDisable() { Selection.selectionChanged -= Repaint; }
    void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        GUILayout.Space(8);
        EditorGUILayout.LabelField("MOKRA / BUILD TOOLS", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("Environment optimization / V3", EditorStyles.miniLabel);
        GUILayout.Space(8);
        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || PrefabStageUtility.GetCurrentPrefabStage() != null))
        {
            EditorGUILayout.LabelField("Mesh combine", EditorStyles.boldLabel);
            groupName = EditorGUILayout.TextField("Combined name", groupName);
            children = EditorGUILayout.ToggleLeft("Include children", children);
            generateUV2 = EditorGUILayout.ToggleLeft("Generate lightmap UV2", generateUV2);
            allowBaked = EditorGUILayout.ToggleLeft("Allow baked meshes (requires rebake)", allowBaked);
            split = EditorGUILayout.ToggleLeft("Split into smaller mesh chunks (optional)", split);
            if (split) vertexBudget = EditorGUILayout.IntSlider("Vertex budget (estimated)", vertexBudget, 10000, 65000);
            EditorGUILayout.HelpBox(split
                ? "Chunk mode: groups compatible renderers into smaller meshes."
                : "Single object mode: creates one GameObject, one MeshFilter and one MeshRenderer. Different materials become submeshes, not child objects. Uses the first eligible renderer's settings.", MessageType.Info);
            EditorGUILayout.HelpBox("Read/Write-disabled meshes are copied temporarily in the editor without changing import settings. Original objects and colliders remain for uncombining. Rebake lighting afterward.", MessageType.None);
            using (new EditorGUI.DisabledScope(Selection.gameObjects.Length == 0))
            {
                if (GUILayout.Button("Analyze selection", GUILayout.Height(28))) Run(Analyze);
                if (GUILayout.Button("Combine into ONE object", GUILayout.Height(36))) { split = false; Run(Combine); }
                if (split && GUILayout.Button("Combine into chunks", GUILayout.Height(28))) Run(Combine);
            }
            GUILayout.Space(12);
            EditorGUILayout.LabelField("Restore / manage", EditorStyles.boldLabel);
            if (GUILayout.Button("Uncombine selected batch(es)", GUILayout.Height(32))) Run(Restore);
            if (GUILayout.Button("Select original objects", GUILayout.Height(25))) Run(SelectOriginals);
            if (GUILayout.Button("Select combined batch roots", GUILayout.Height(25))) Run(SelectBatches);
            if (GUILayout.Button("Open generated mesh assets", GUILayout.Height(25))) Run(() => { EnsureFolder(BaseFolder); EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(BaseFolder)); });
            GUILayout.Space(8);
            if (GUILayout.Button("Mark selected objects static", GUILayout.Height(25))) Run(MarkStatic);
        }
        if (EditorApplication.isPlayingOrWillChangePlaymode || PrefabStageUtility.GetCurrentPrefabStage() != null)
            EditorGUILayout.HelpBox("Use this tool in a normal scene in Edit Mode.", MessageType.Warning);
        GUILayout.Space(8);
        EditorGUILayout.HelpBox(status, statusType);
        EditorGUILayout.EndScrollView();
    }
    void SetStatus(string s, MessageType type = MessageType.Info) { status = s; statusType = type; Repaint(); }
    void Run(Action action) { try { action(); } catch (Exception e) { Debug.LogException(e); SetStatus(e.Message, MessageType.Error); } }
    static bool IsBaked(Renderer r) { return r.lightmapIndex >= 0 && r.lightmapIndex < 65534 || r.realtimeLightmapIndex >= 0 && r.realtimeLightmapIndex < 65534; }
    static bool IsGenerated(Mesh mesh) { return mesh && AssetDatabase.GetAssetPath(mesh).StartsWith(BaseFolder + "/", StringComparison.Ordinal); }
    static string Key(MeshRenderer r)
    {
        return string.Join("|", new object[] { r.gameObject.layer, (int)GameObjectUtility.GetStaticEditorFlags(r.gameObject),
            (int)r.shadowCastingMode, r.receiveShadows, (int)r.lightProbeUsage, (int)r.reflectionProbeUsage,
            r.probeAnchor ? r.probeAnchor.GetInstanceID() : 0, (int)r.motionVectorGenerationMode,
            r.renderingLayerMask, r.sortingLayerID, r.sortingOrder, r.allowOcclusionWhenDynamic,
            r.scaleInLightmap, (int)r.receiveGI, r.stitchLightmapSeams });
    }
    Scan Collect()
    {
        var result = new Scan();
        var seen = new HashSet<MeshRenderer>();
        foreach (var go in Selection.gameObjects)
        {
            if (!go || EditorUtility.IsPersistent(go) || !go.scene.IsValid()) continue;
            var renderers = children ? go.GetComponentsInChildren<MeshRenderer>(true) : go.GetComponents<MeshRenderer>();
            foreach (var r in renderers)
            {
                if (!seen.Add(r)) continue;
                var f = r.GetComponent<MeshFilter>();
                var mesh = f ? f.sharedMesh : null;
                var mats = r.sharedMaterials;
                string reason = null;
                if (!r.enabled || !r.gameObject.activeInHierarchy) reason = "Disabled or inactive";
                else if (!mesh) reason = "No mesh";
                else if (IsGenerated(mesh)) reason = "Already combined";
                else if (mesh.vertexCount == 0 || mesh.subMeshCount == 0) reason = "Empty mesh";
                else if (r.GetComponentInParent<Rigidbody>() || r.GetComponentInParent<Animator>() || r.GetComponentInParent<Animation>() || r.GetComponentInParent<LODGroup>()) reason = "Dynamic, animated or LOD object";
                else if (r.HasPropertyBlock() || r.additionalVertexStreams || r.lightProbeProxyVolumeOverride || r.forceRenderingOff) reason = "Custom renderer data";
                else if (r.localToWorldMatrix.determinant <= 0f) reason = "Mirrored or degenerate transform";
                else if (!allowBaked && IsBaked(r)) reason = "Already lightmapped";
                else if (mats.Length != mesh.subMeshCount || mats.Any(m => !m)) reason = "Material/submesh mismatch";
                else if (Enumerable.Range(0, mesh.subMeshCount).Any(i => mesh.GetTopology(i) != MeshTopology.Triangles)) reason = "Non-triangle topology";
                else if (mats.Any(m => m.renderQueue >= 3000)) reason = "Transparent material (sorting)";
                if (reason != null) { result.skipped.TryGetValue(reason, out int count); result.skipped[reason] = count + 1; continue; }
                result.sources.Add(new Source { renderer = r, mesh = mesh, materials = mats, key = Key(r) });
            }
        }
        return result;
    }
    static long Cost(Source s) { return (long)s.mesh.vertexCount * s.mesh.subMeshCount; }
    List<List<Source>> Chunks(Scan scan)
    {
        var output = new List<List<Source>>();
        if (!split)
        {
            foreach (var sceneGroup in scan.sources.GroupBy(s => s.renderer.gameObject.scene.handle))
            {
                var all = sceneGroup.ToList();
                if (all.Count > 1) output.Add(all);
            }
            return output;
        }
        foreach (var group in scan.sources.GroupBy(s => new { scene = s.renderer.gameObject.scene.handle, s.key }))
        {
            var chunk = new List<Source>(); long count = 0;
            foreach (var s in group)
            {
                long cost = Cost(s);
                if (split && chunk.Count > 0 && count + cost > vertexBudget) { if (chunk.Count > 1) output.Add(chunk); chunk = new List<Source>(); count = 0; }
                chunk.Add(s); count += cost;
            }
            if (chunk.Count > 1) output.Add(chunk);
        }
        return output;
    }
    static string Skips(Scan scan) { return scan.skipped.Count == 0 ? "" : "\nSkipped: " + string.Join(", ", scan.skipped.Select(p => p.Key + " (" + p.Value + ")")); }
    void Analyze()
    {
        var scan = Collect(); var chunks = Chunks(scan); int eligible = chunks.Sum(c => c.Count);
        long verts = scan.sources.Sum(s => (long)s.mesh.vertexCount);
        int unreadable = scan.sources.Count(s => !s.mesh.isReadable);
        int before = chunks.Sum(c => c.Sum(s => s.materials.Length));
        int after = chunks.Sum(c => c.SelectMany(s => s.materials).Distinct().Count());
        SetStatus($"Eligible: {scan.sources.Count} renderers | {verts:N0} source vertices\nRead/Write disabled: {unreadable} (supported)\nPlan: {eligible} renderers → {chunks.Count} combined renderers\nMaterial slots: {before} → {after} (not measured draw calls)\n{scan.sources.Count - eligible} eligible renderer(s) left alone due to grouping or chunk size." + Skips(scan));
    }
    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        if (string.IsNullOrEmpty(AssetDatabase.CreateFolder(parent, Path.GetFileName(path)))) throw new Exception("Cannot create " + path);
    }
    static string GlobalId(UnityEngine.Object obj)
    {
        var id = GlobalObjectId.GetGlobalObjectIdSlow(obj);
        if (id.targetObjectId == 0 || GlobalObjectId.GlobalObjectIdentifierToObjectSlow(id) != obj)
            throw new Exception("Save the scene and try again; could not record " + obj.name + ".");
        return id.ToString();
    }
    static MeshRenderer Resolve(string value)
    {
        return GlobalObjectId.TryParse(value, out var id) ? GlobalObjectId.GlobalObjectIdentifierToObjectSlow(id) as MeshRenderer : null;
    }
    static void CopySettings(MeshRenderer a, MeshRenderer b)
    {
        b.shadowCastingMode = a.shadowCastingMode; b.receiveShadows = a.receiveShadows;
        b.lightProbeUsage = a.lightProbeUsage; b.reflectionProbeUsage = a.reflectionProbeUsage; b.probeAnchor = a.probeAnchor;
        b.motionVectorGenerationMode = a.motionVectorGenerationMode; b.renderingLayerMask = a.renderingLayerMask;
        b.sortingLayerID = a.sortingLayerID; b.sortingOrder = a.sortingOrder; b.allowOcclusionWhenDynamic = a.allowOcclusionWhenDynamic;
        b.scaleInLightmap = a.scaleInLightmap; b.receiveGI = a.receiveGI; b.stitchLightmapSeams = a.stitchLightmapSeams;
        b.lightmapIndex = -1; b.realtimeLightmapIndex = -1;
        GameObjectUtility.SetStaticEditorFlags(b.gameObject, GameObjectUtility.GetStaticEditorFlags(a.gameObject));
        b.gameObject.layer = a.gameObject.layer;
    }
    static Mesh ReadableCopy(Mesh source)
    {
        var clone = new Mesh { name = source.name + " (temporary readable copy)" };
        try
        {
            using (var input = MeshUtility.AcquireReadOnlyMeshData(source))
            {
                var src = input[0];
                var output = Mesh.AllocateWritableMeshData(1);
                bool applied = false;
                try
                {
                    var dst = output[0];
                    dst.SetVertexBufferParams(src.vertexCount, source.GetVertexAttributes());
                    if (dst.vertexBufferCount != src.vertexBufferCount)
                        throw new Exception("Vertex stream layout mismatch: " + source.name);
                    for (int stream = 0; stream < src.vertexBufferCount; stream++)
                    {
                        var from = src.GetVertexData<byte>(stream);
                        var to = dst.GetVertexData<byte>(stream);
                        if (from.Length != to.Length || src.GetVertexBufferStride(stream) != dst.GetVertexBufferStride(stream))
                            throw new Exception("Vertex stream size mismatch: " + source.name);
                        to.CopyFrom(from);
                    }
                    if (src.indexFormat == IndexFormat.UInt16)
                    {
                        var indices = src.GetIndexData<ushort>();
                        dst.SetIndexBufferParams(indices.Length, IndexFormat.UInt16);
                        dst.GetIndexData<ushort>().CopyFrom(indices);
                    }
                    else
                    {
                        var indices = src.GetIndexData<uint>();
                        dst.SetIndexBufferParams(indices.Length, IndexFormat.UInt32);
                        dst.GetIndexData<uint>().CopyFrom(indices);
                    }
                    dst.subMeshCount = src.subMeshCount;
                    for (int i = 0; i < src.subMeshCount; i++)
                        dst.SetSubMesh(i, src.GetSubMesh(i), MeshUpdateFlags.DontRecalculateBounds);
                    Mesh.ApplyAndDisposeWritableMeshData(output, clone, MeshUpdateFlags.DontRecalculateBounds);
                    applied = true;
                }
                finally { if (!applied) output.Dispose(); }
            }
            clone.bounds = source.bounds;
            if (!clone.isReadable || clone.vertexCount != source.vertexCount || clone.subMeshCount != source.subMeshCount)
                throw new Exception("Could not copy mesh: " + source.name);
            return clone;
        }
        catch { DestroyImmediate(clone); throw; }
    }
    Output Build(List<Source> sources, Matrix4x4 worldToRoot, string name)
    {
        var buckets = new Dictionary<Material, List<CombineInstance>>();
        var copies = new Dictionary<Mesh, Mesh>();
        var temporary = new List<Mesh>();
        Mesh final = null;
        try
        {
            foreach (var s in sources)
            {
                var input = s.mesh;
                if (!input.isReadable)
                {
                    if (!copies.TryGetValue(input, out var readable))
                    {
                        readable = ReadableCopy(input);
                        temporary.Add(readable);
                        copies.Add(input, readable);
                    }
                    input = readable;
                }
                for (int i = 0; i < s.materials.Length; i++)
                {
                    if (!buckets.TryGetValue(s.materials[i], out var list)) buckets.Add(s.materials[i], list = new List<CombineInstance>());
                    list.Add(new CombineInstance { mesh = input, subMeshIndex = i, transform = worldToRoot * s.renderer.localToWorldMatrix });
                }
            }
            var mats = buckets.Keys.ToArray();
            var intermediates = new List<Mesh>();
            var expectedCounts = new List<long>();
            foreach (var mat in mats)
            {
                var instances = buckets[mat];
                long expected = instances.Sum(i => (long)i.mesh.GetIndexCount(i.subMeshIndex));
                var intermediate = new Mesh { indexFormat = IndexFormat.UInt32 };
                temporary.Add(intermediate);
                intermediates.Add(intermediate);
                intermediate.CombineMeshes(instances.ToArray(), true, true, false);
                if (intermediate.subMeshCount != 1 || intermediate.GetIndexCount(0) != expected)
                    throw new Exception("Unity omitted geometry while combining material " + mat.name + ". Original objects were not changed.");
                expectedCounts.Add(expected);
            }
            long count = intermediates.Sum(m => (long)m.vertexCount);
            long indexCount = expectedCounts.Sum();
            final = new Mesh { name = name, indexFormat = count > 65535 || (generateUV2 && indexCount > 65535) ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            final.CombineMeshes(intermediates.Select(m => new CombineInstance { mesh = m, subMeshIndex = 0, transform = Matrix4x4.identity }).ToArray(), false, false, false);
            final.RecalculateBounds();
            if (generateUV2) { UnwrapParam.SetDefaults(out var settings); if (!Unwrapping.GenerateSecondaryUVSet(final, settings)) throw new Exception("Lightmap UV generation failed for " + name + "."); }
            if (final.subMeshCount != mats.Length || final.vertexCount == 0)
                throw new Exception("Combined mesh is incomplete. Original objects were not changed.");
            for (int i = 0; i < mats.Length; i++)
                if (final.GetIndexCount(i) != expectedCounts[i])
                    throw new Exception("Combined geometry count mismatch. Original objects were not changed.");
            return new Output { mesh = final, materials = mats, sources = sources };
        }
        catch { if (final) DestroyImmediate(final); throw; }
        finally { foreach (var mesh in temporary) if (mesh) DestroyImmediate(mesh); }
    }
    void Combine()
    {
        var scan = Collect(); var chunks = Chunks(scan);
        if (chunks.Count == 0) { SetStatus("Nothing combined. Select at least two eligible renderers in the same scene. " + (split ? "Try turning off chunk mode. " : "") + Skips(scan), MessageType.Warning); return; }
        var scenes = chunks.Select(c => c[0].renderer.gameObject.scene).Distinct().ToArray();
        if (scenes.Length != 1) throw new Exception("Combine one scene at a time.");
        var scene = scenes[0];
        if (string.IsNullOrEmpty(scene.path) || scene.isDirty) { if (!EditorSceneManager.SaveScene(scene)) throw new Exception("Scene must be saved before combining."); }
        var sources = chunks.SelectMany(c => c).ToList();
        var ids = sources.Select(s => GlobalId(s.renderer)).ToArray();
        bool mixed = chunks.Any(c => c.Select(s => s.key).Distinct().Count() > 1);
        string warning = mixed ? "\n\nMixed renderer settings: each output uses its first source's layer, static flags, shadow and probe settings. Original colliders keep their own layers." : "";
        if (!EditorUtility.DisplayDialog("Mokra Build Tools", $"Combine {sources.Count} renderers into {chunks.Count} mesh(es)? Only combine objects that never move. Original renderers will be disabled, not deleted. Save and rebake lighting afterward if needed." + warning + Skips(scan), "Combine", "Cancel")) return;
        var bounds = sources[0].renderer.bounds; foreach (var s in sources) bounds.Encapsulate(s.renderer.bounds);
        Vector3 pivot = bounds.center;
        Matrix4x4 inverse = Matrix4x4.Translate(-pivot);
        string folder = BaseFolder + "/Batch_" + Guid.NewGuid().ToString("N");
        var outputs = new List<Output>(); var paths = new List<string>(); GameObject root = null; bool undoStarted = false; int undoGroup = -1;
        try
        {
            for (int i = 0; i < chunks.Count; i++)
            {
                EditorUtility.DisplayProgressBar("Mokra Build Tools", "Combining mesh " + (i + 1), (float)i / chunks.Count);
                outputs.Add(Build(chunks[i], inverse, "Combined_" + (i + 1).ToString("000")));
            }
            EnsureFolder(folder);
            foreach (var output in outputs) { string path = folder + "/" + output.mesh.name + ".asset"; AssetDatabase.CreateAsset(output.mesh, path); paths.Add(path); }
            var manifest = new Manifest { scene = AssetDatabase.AssetPathToGUID(scene.path), sources = ids, meshes = paths.Select(p => AssetDatabase.AssetPathToGUID(p)).ToArray(), singleObject = outputs.Count == 1 };
            File.WriteAllText(folder + "/" + ManifestName, JsonUtility.ToJson(manifest, true));
            AssetDatabase.ImportAsset(folder + "/" + ManifestName, ImportAssetOptions.ForceSynchronousImport);
            AssetDatabase.SaveAssets();
            Undo.IncrementCurrentGroup(); undoGroup = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName(UndoName); undoStarted = true;
            root = new GameObject(string.IsNullOrWhiteSpace(groupName) ? "Mokra Combined" : groupName.Trim());
            SceneManager.MoveGameObjectToScene(root, scene); root.transform.position = pivot;
            Undo.RegisterCreatedObjectUndo(root, UndoName);
            foreach (var output in outputs)
            {
                // A single output lives on the root itself, never on a child.
                var go = root;
                if (outputs.Count > 1)
                {
                    go = new GameObject(output.mesh.name);
                    SceneManager.MoveGameObjectToScene(go, scene);
                    go.transform.SetParent(root.transform, false);
                    Undo.RegisterCreatedObjectUndo(go, UndoName);
                }
                var filter = Undo.AddComponent<MeshFilter>(go); Undo.RecordObject(filter, UndoName); filter.sharedMesh = output.mesh;
                var renderer = Undo.AddComponent<MeshRenderer>(go); Undo.RecordObject(renderer, UndoName); Undo.RecordObject(go, UndoName); renderer.sharedMaterials = output.materials; CopySettings(output.sources[0].renderer, renderer);
            }
            foreach (var s in sources)
            {
                Undo.RecordObject(s.renderer, UndoName); s.renderer.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(s.renderer); EditorUtility.SetDirty(s.renderer);
            }
            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(scene); Selection.activeGameObject = root;
            SetStatus($"Combined {sources.Count} renderers into {outputs.Count} mesh(es)." + (outputs.Count == 1 ? " One GameObject with a MeshFilter and MeshRenderer." : " Chunked output.") + " Save the scene. Original objects and colliders are intact." + Skips(scan));
        }
        catch
        {
            if (undoStarted) Undo.RevertAllDownToGroup(undoGroup);
            if (root) DestroyImmediate(root);
            foreach (var output in outputs) if (output.mesh && !EditorUtility.IsPersistent(output.mesh)) DestroyImmediate(output.mesh);
            if (AssetDatabase.IsValidFolder(folder)) AssetDatabase.DeleteAsset(folder);
            throw;
        }
        finally { EditorUtility.ClearProgressBar(); }
    }
    sealed class Batch { public GameObject root; public Manifest manifest; public string folder; }
    static string MeshFolder(GameObject go)
    {
        var filter = go.GetComponent<MeshFilter>();
        if (!filter || !IsGenerated(filter.sharedMesh)) return null;
        return Path.GetDirectoryName(AssetDatabase.GetAssetPath(filter.sharedMesh)).Replace('\\', '/');
    }
    static Batch FindBatch(GameObject go)
    {
        if (!go || !go.scene.IsValid() || EditorUtility.IsPersistent(go)) return null;
        var folder = MeshFolder(go);
        GameObject root = go;
        if (folder == null)
        {
            foreach (Transform child in go.transform) { folder = MeshFolder(child.gameObject); if (folder != null) break; }
        }
        if (folder == null) return null;
        var asset = AssetDatabase.LoadAssetAtPath<TextAsset>(folder + "/" + ManifestName);
        if (!asset) return null;
        var manifest = JsonUtility.FromJson<Manifest>(asset.text);
        if (manifest == null || manifest.sources == null || manifest.meshes == null) return null;
        if (manifest.singleObject)
        {
            if (MeshFolder(go) != folder) return null;
        }
        else if (MeshFolder(go) != null)
        {
            if (!go.transform.parent) return null;
            root = go.transform.parent.gameObject;
        }
        if (manifest.scene != AssetDatabase.AssetPathToGUID(root.scene.path)) return null;
        return new Batch { root = root, manifest = manifest, folder = folder };
    }
    static List<Batch> SelectedBatches()
    {
        var batches = new List<Batch>(); var seen = new HashSet<GameObject>();
        foreach (var go in Selection.gameObjects)
        {
            var batch = FindBatch(go);
            if (batch != null && seen.Add(batch.root)) batches.Add(batch);
        }
        return batches;
    }
    static List<MeshRenderer> ValidateBatch(Batch batch)
    {
        var original = batch.manifest.sources.Select(Resolve).ToList();
        if (original.Any(r => !r || r.gameObject.scene != batch.root.scene))
            throw new Exception("Some originals for " + batch.root.name + " are missing or moved to another scene. Nothing was restored.");
        var expected = new HashSet<string>(batch.manifest.meshes);
        var found = new HashSet<string>();
        var rootFilter = batch.root.GetComponent<MeshFilter>();
        var meshObjects = new List<GameObject>();
        if (rootFilter)
        {
            meshObjects.Add(batch.root);
        }
        else
        {
            if (batch.root.GetComponents<Component>().Length != 1) throw new Exception("Combined root has extra components. Move or remove them before restoring.");
            foreach (Transform child in batch.root.transform) meshObjects.Add(child.gameObject);
        }
        foreach (var go in meshObjects)
        {
            var f = go.GetComponent<MeshFilter>();
            if (go.transform.childCount != 0 || !f || !f.sharedMesh || !go.GetComponent<MeshRenderer>() || go.GetComponents<Component>().Length != 3)
                throw new Exception("Combined hierarchy has been modified. Move extra objects/components out before restoring.");
            string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(f.sharedMesh));
            if (!expected.Contains(guid) || !found.Add(guid)) throw new Exception("Unexpected combined mesh in batch. Nothing was restored.");
        }
        if (!expected.SetEquals(found)) throw new Exception("Some combined mesh objects are missing. Use Undo or restore them before uncombining.");
        return original;
    }
    void Restore()
    {
        var batches = SelectedBatches();
        if (batches.Count == 0) { SetStatus("Select a combined batch root or one of its mesh children.", MessageType.Warning); return; }
        var original = batches.SelectMany(ValidateBatch).Distinct().ToList();
        if (!EditorUtility.DisplayDialog("Mokra Build Tools", $"Restore {original.Count} original renderers and remove {batches.Count} combined batch(es) from the scene? Mesh assets remain for Undo. Rebake lighting if needed.", "Restore", "Cancel")) return;
        Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup(); const string label = "Mokra Mesh Uncombine"; Undo.SetCurrentGroupName(label);
        try
        {
            foreach (var r in original) { Undo.RecordObject(r, label); r.enabled = true; PrefabUtility.RecordPrefabInstancePropertyModifications(r); EditorUtility.SetDirty(r); }
            foreach (var batch in batches) { var scene = batch.root.scene; Undo.DestroyObjectImmediate(batch.root); EditorSceneManager.MarkSceneDirty(scene); }
            Undo.CollapseUndoOperations(group);
            Selection.objects = original.Select(r => (UnityEngine.Object)r.gameObject).ToArray();
            SetStatus($"Restored {original.Count} renderers. Generated assets retained for Undo. Save the scene.");
        }
        catch { Undo.RevertAllDownToGroup(group); throw; }
    }
    void SelectOriginals()
    {
        var batches = SelectedBatches();
        if (batches.Count == 0) { SetStatus("Select a combined batch first.", MessageType.Warning); return; }
        var objects = batches.SelectMany(b => b.manifest.sources).Select(Resolve).Where(r => r).Select(r => (UnityEngine.Object)r.gameObject).Distinct().ToArray();
        Selection.objects = objects; SetStatus("Selected " + objects.Length + " original objects.");
    }
    void SelectBatches()
    {
        var results = new HashSet<GameObject>();
        foreach (var filter in Resources.FindObjectsOfTypeAll<MeshFilter>())
        {
            if (!filter || EditorUtility.IsPersistent(filter) || !filter.gameObject.scene.IsValid() || !filter.gameObject.scene.isLoaded || !IsGenerated(filter.sharedMesh)) continue;
            var batch = FindBatch(filter.gameObject); if (batch != null) results.Add(batch.root);
        }
        Selection.objects = results.Cast<UnityEngine.Object>().ToArray(); SetStatus("Selected " + results.Count + " combined batch roots in open scenes.");
    }
    void MarkStatic()
    {
        var objects = new HashSet<GameObject>();
        foreach (var go in Selection.gameObjects)
        {
            if (!go || EditorUtility.IsPersistent(go) || !go.scene.IsValid()) continue;
            if (children) { foreach (var t in go.GetComponentsInChildren<Transform>(true)) objects.Add(t.gameObject); }
            else objects.Add(go);
        }
        var safe = objects.Where(go => go.GetComponent<MeshRenderer>() && !go.GetComponentInParent<Rigidbody>() && !go.GetComponentInParent<Animator>() && !go.GetComponentInParent<Animation>() && !go.GetComponentInParent<LODGroup>()).ToArray();
        if (safe.Length == 0) { SetStatus("No eligible mesh objects selected.", MessageType.Warning); return; }
        if (!EditorUtility.DisplayDialog("Mark static", "Mark " + safe.Length + " mesh objects as Batching Static and Contribute GI? Only use this on objects that never move.", "Mark static", "Cancel")) return;
        Undo.RecordObjects(safe.Cast<UnityEngine.Object>().ToArray(), "Mokra Mark Static");
        foreach (var go in safe) { GameObjectUtility.SetStaticEditorFlags(go, GameObjectUtility.GetStaticEditorFlags(go) | StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI); PrefabUtility.RecordPrefabInstancePropertyModifications(go); EditorSceneManager.MarkSceneDirty(go.scene); }
        SetStatus("Marked " + safe.Length + " mesh objects static.");
    }
}
#endif
