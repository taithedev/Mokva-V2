using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public class ChristmasLightBuilder : EditorWindow
{
    [SerializeField] GameObject bulb;
    [SerializeField] Material cableMaterial;
    [SerializeField] Material bulbMaterial;
    [SerializeField] float glow = 2.5f;
    [SerializeField] bool showAdvanced;
    [SerializeField] GameObject collection;
    [SerializeField] bool newCollection;
    [SerializeField] float wallTilt = 20f;
    [SerializeField] int tipAxis = 0;
    Vector3 startNormal, endNormal;
    [SerializeField] Color[] Colors = { new Color(1f,0.045f,0.07f), new Color(0.035f,0.25f,1f), new Color(0.03f,1f,0.16f) };
    [SerializeField] int paletteMode;
    [SerializeField] bool avoidRepeat = true;
    [SerializeField] float scale = 1f, scaleVariation = 0f, twistVariation = 0f;
    [SerializeField] Vector3 bulbOffset;
    [SerializeField] int curveMode = 1, alignment = 1;
    Vector3 sagDirection = Vector3.down;
    [SerializeField] bool makeCable = true, snap, markStatic = true;
    [SerializeField] float gridSize = 0.1f;
    [SerializeField] int cableSides = 8;
    [SerializeField] string strandName = "Christmas Lights";
    [SerializeField] Color wireColor = new Color(0.025f,0.09f,0.035f);
    [SerializeField] bool prepareAnimation = false;
    [SerializeField] int simpleSetupVersion;

    Vector2 scroll;
    const string Folder = "Assets/MokraGenerated/WinterV5/Lights";
    int colorSeed;
    [SerializeField] float spacing = 0.25f;
    [SerializeField] float sag = 0.25f;
    [SerializeField] float width = 0.018f;
    [SerializeField] float offset = 0.045f;
    [SerializeField] Vector3 rotation;
    [SerializeField] bool chain = true;

    [SerializeField] bool groundFallback;
    [SerializeField] float groundHeight;
    bool building, hasStart, continuing;
    Vector3 start;
    const int MaxBulbs = 500;

    [MenuItem("Tools/Mokra/Christmas Light Builder")]
    static void Open() => GetWindow<ChristmasLightBuilder>("Light Builder");

    void OnEnable()
    {
        SceneView.duringSceneGui += SceneGUI;
        minSize = new Vector2(330, 450);
        if (simpleSetupVersion < 52)
        {
            simpleSetupVersion = 52;
            collection = null; bulbMaterial = null; prepareAnimation = false; markStatic = true;
            showAdvanced = false; alignment = 1;
        }
        if (Colors == null || Colors.Length != 3) Colors = new[] { Color.red, Color.blue, Color.green };
    }

    void OnDisable()
    {
        SceneView.duringSceneGui -= SceneGUI;
        building = false;
        hasStart = false;
        continuing = false;
        SceneView.RepaintAll();
    }

    void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        GUILayout.Label("MOKRA / WINTER TOOLS V5.3", EditorStyles.miniBoldLabel);
        GUILayout.Label("Christmas Light Builder", EditorStyles.largeLabel);
        EditorGUILayout.HelpBox("Drag in your bulb model, press Start Building, then click two points. Collections, colors and static settings are automatic.", MessageType.Info);
        using (new EditorGUI.DisabledScope(building))
        {
            var chosen = (GameObject)EditorGUILayout.ObjectField("Bulb model", bulb, typeof(GameObject), true);
            if (chosen != bulb) { bulb = chosen; bulbMaterial = null; }
            if (IsModel(Selection.activeGameObject) && GUILayout.Button("Use selected model")) { bulb = Selection.activeGameObject; bulbMaterial = null; }
        }
        EditorGUILayout.LabelField("Output", collection ? collection.name : "Automatic Christmas Lights object");
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Wall / roof")) { curveMode = 0; spacing = 0.2f; alignment = 1; }
            if (GUILayout.Button("Hanging")) { curveMode = 1; sag = 0.35f; spacing = 0.25f; alignment = 1; }
            if (GUILayout.Button("Garland")) { curveMode = 2; sag = 0.18f; spacing = 0.16f; alignment = 1; }
        }
        spacing = Mathf.Clamp(EditorGUILayout.FloatField("Bulb spacing (m)", spacing), 0.02f, 50f);
        curveMode = EditorGUILayout.Popup("Cable shape", curveMode, new[] { "Straight", "Hanging", "Soft garland" });
        if (curveMode != 0) sag = Mathf.Clamp(EditorGUILayout.FloatField("Cable sag (m)", sag), 0, 100);
        scale = Mathf.Max(0.001f, EditorGUILayout.FloatField("Bulb size", scale));
        alignment = EditorGUILayout.Popup("Orientation", alignment, new[] { "Manual world rotation", "Auto hang / wall tilt", "Follow cable" });
        if (alignment == 1)
        {
            tipAxis = EditorGUILayout.Popup("Prefab points toward", tipAxis, new[]{"-Y (down)", "+Y (up)", "+Z", "-Z", "+X", "-X"});
            wallTilt = EditorGUILayout.Slider("Tilt away from wall", wallTilt, 0, 65);
        }
        rotation = EditorGUILayout.Vector3Field("Extra rotation XYZ", rotation);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("X +90")) rotation.x += 90;
            if (GUILayout.Button("Y +90")) rotation.y += 90;
            if (GUILayout.Button("Z +90")) rotation.z += 90;
            if (GUILayout.Button("Reset")) rotation = Vector3.zero;
        }
        offset = Mathf.Max(0, EditorGUILayout.FloatField("Surface clearance (m)", offset));
        glow = EditorGUILayout.Slider("Emission", glow, 0, 20);
        paletteMode = EditorGUILayout.Popup("Colors", paletteMode, new[] { "Random RGB", "Repeating RGB", "Red", "Blue", "Green" });
        prepareAnimation = EditorGUILayout.Toggle("Animate lights (optional)", prepareAnimation);
        if (collection && collection.GetComponent<ChristmasLightManager>() && GUILayout.Button("Open manager Inspector")) Selection.activeGameObject = collection;
        chain = EditorGUILayout.Toggle("Keep building", chain);
        showAdvanced = EditorGUILayout.Foldout(showAdvanced,"Advanced settings",true);
        if (showAdvanced)
        {
            using (new EditorGUI.DisabledScope(building))
            {
                if (GUILayout.Button("New separate collection")) { collection = null; newCollection = true; }
                if (collection && GUILayout.Button("Select generated lights")) Selection.activeGameObject = collection;
                bulbMaterial = (Material)EditorGUILayout.ObjectField("Color material override (optional)", bulbMaterial, typeof(Material), false);
            }
            strandName = EditorGUILayout.TextField("Collection name", strandName);
            for (int i=0;i<3;i++) Colors[i] = EditorGUILayout.ColorField(new[]{"Red","Blue","Green"}[i],Colors[i]);
            avoidRepeat = EditorGUILayout.Toggle("Avoid adjacent repeats", avoidRepeat);
            bulbOffset = EditorGUILayout.Vector3Field("Local bulb offset", bulbOffset);
            scaleVariation = EditorGUILayout.Slider("Random scale",scaleVariation,0,0.65f);
            twistVariation = EditorGUILayout.Slider("Random twist",twistVariation,0,180);
            makeCable = EditorGUILayout.Toggle("Generate cable",makeCable);
            if(makeCable)
            {
                cableMaterial = (Material)EditorGUILayout.ObjectField("Cable material",cableMaterial,typeof(Material),false);
                if(!cableMaterial) wireColor=EditorGUILayout.ColorField("Cable color",wireColor);
                width=Mathf.Max(0.001f,EditorGUILayout.FloatField("Cable diameter",width));
                cableSides=EditorGUILayout.IntSlider("Cable detail",cableSides,4,16);
            }
            snap=EditorGUILayout.Toggle("Grid snap",snap);
            if(snap)gridSize=Mathf.Max(0.001f,EditorGUILayout.FloatField("Grid size",gridSize));
            groundFallback=EditorGUILayout.Toggle("Ground fallback",groundFallback);
            if(groundFallback)groundHeight=EditorGUILayout.FloatField("Ground height",groundHeight);
            markStatic=EditorGUILayout.Toggle("Mark generated lights static",markStatic);
        }
        bool valid = IsModel(bulb) && !EditorApplication.isPlayingOrWillChangePlaymode;
        if (!IsModel(bulb)) EditorGUILayout.HelpBox("Select or drag in a bulb model with a mesh. An FBX, prefab, or scene object works.", MessageType.None);
        if(building && !valid) Stop();
        using (new EditorGUI.DisabledScope(!valid && !building))
        {
            if(GUILayout.Button(building?"STOP BUILDING":"START BUILDING",GUILayout.Height(40)))
            {
                if(building) Stop();
                else { WinterMeshTools.StopOther(this); building=true; hasStart=false; continuing=false; colorSeed=System.Guid.NewGuid().GetHashCode(); SceneView.lastActiveSceneView?.Focus(); }
            }
        }
        if(building) EditorGUILayout.HelpBox(hasStart?"Click next anchor. Esc ends the chain.":"Click first anchor. Q/E rotate; R resets.",MessageType.None);
        EditorGUILayout.EndScrollView();
        if(GUI.changed) SceneView.RepaintAll();
    }

    Vector3 SnapPoint(Vector3 p)
    {
        if (!snap) return p;
        return new Vector3(Mathf.Round(p.x/gridSize), Mathf.Round(p.y/gridSize), Mathf.Round(p.z/gridSize)) * gridSize;
    }

    internal void Stop()
    {
        building = false;
        hasStart = false;
        continuing = false;
        Repaint();
        SceneView.RepaintAll();
    }

    bool GetPoint(Vector2 mouse, out Vector3 point, out Vector3 normal)
    {
        if (PlaceSurface(mouse, out point, out normal))
        {
            point = SnapPoint(point) + normal * offset;
            return true;
        }
        if (groundFallback)
        {
            var ray = HandleUtility.GUIPointToWorldRay(mouse);
            var plane = new Plane(Vector3.up, Vector3.up * groundHeight);
            if (plane.Raycast(ray, out float distance))
            {
                normal = Vector3.up;
                point = SnapPoint(ray.GetPoint(distance)) + normal * offset;
                return true;
            }
        }
        point = Vector3.zero; normal = Vector3.up;
        return false;
    }

    Vector3 Curve(Vector3 a, Vector3 b, float t)
    {
        float dip = curveMode == 0 ? 0 : curveMode == 1 ? 4f * t * (1f - t) : Mathf.Sin(t * Mathf.PI);
        return Vector3.Lerp(a, b, t) + (sagDirection.sqrMagnitude > 0.0001f ? sagDirection.normalized : Vector3.down) * (sag * dip);
    }

    Vector3[] Cable(Vector3 a, Vector3 b)
    {
        int steps = curveMode == 0 ? 1 : Mathf.Clamp(Mathf.CeilToInt((Vector3.Distance(a, b) + 2f * sag) / Mathf.Max(0.05f, spacing * 0.5f)), 12, 1024);
        var points = new Vector3[steps + 1];
        for (int i = 0; i <= steps; i++) points[i] = Curve(a, b, (float)i / steps);
        return points;
    }

    List<Vector3> Bulbs(Vector3[] path, out bool limited)
    {
        var lengths = new float[path.Length];
        for (int i = 1; i < path.Length; i++) lengths[i] = lengths[i - 1] + Vector3.Distance(path[i - 1], path[i]);
        float length = lengths[lengths.Length - 1];
        int intervals = Mathf.Max(1, Mathf.CeilToInt(length / spacing));
        limited = intervals >= MaxBulbs;
        intervals = Mathf.Min(intervals, MaxBulbs - 1);
        var result = new List<Vector3>(intervals + 1);
        int segment = 1;
        for (int i = 0; i <= intervals; i++)
        {
            float target = length * i / intervals;
            while (segment < lengths.Length - 1 && lengths[segment] < target) segment++;
            float t = Mathf.InverseLerp(lengths[segment - 1], lengths[segment], target);
            result.Add(Vector3.Lerp(path[segment - 1], path[segment], t));
        }
        return result;
    }

    void SceneGUI(SceneView view)
    {
        if (!building) return;
        if (!IsModel(bulb) || EditorApplication.isPlayingOrWillChangePlaymode) { Stop(); return; }
        var e = Event.current;
        if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
        {
            if (hasStart) { hasStart = false; continuing = false; Repaint(); view.Repaint(); }
            else Stop();
            e.Use();
            return;
        }
        if (e.alt) return;
        if (e.type == EventType.KeyDown && (e.keyCode == KeyCode.Q || e.keyCode == KeyCode.E || e.keyCode == KeyCode.R))
        {
            if (e.keyCode == KeyCode.R) rotation = Vector3.zero;
            else rotation.z += e.keyCode == KeyCode.Q ? -15f : 15f;
            e.Use(); Repaint(); view.Repaint(); return;
        }
        if (e.type == EventType.Layout) HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));
        if (e.type == EventType.MouseMove) view.Repaint();
        if (e.type != EventType.Repaint && e.type != EventType.MouseDown) return;
        if (!GetPoint(e.mousePosition, out Vector3 point, out Vector3 hitNormal)) return;
        endNormal = hitNormal;
        if (e.type == EventType.Repaint)
        {
            Handles.color = new Color(0.2f, 1f, 0.65f);
            Handles.SphereHandleCap(0, point, Quaternion.identity, HandleUtility.GetHandleSize(point) * 0.09f, EventType.Repaint);
            if (hasStart)
            {
                var path = Cable(start, point);
                var bulbs = Bulbs(path, out bool limited);
                Handles.color = limited ? Color.yellow : new Color(0.2f, 1f, 0.65f);
                Handles.DrawAAPolyLine(3f, path);
                for (int i = continuing ? 1 : 0; i < bulbs.Count; i++)
                {
                    var rot = BulbRotation(bulbs, i);
                    var p = bulbs[i] + rot * bulbOffset;
                    Handles.color = Colors[ColorIndex(i)];
                    float size = Mathf.Clamp(HandleUtility.GetHandleSize(p) * 0.045f, 0.015f, 0.16f) * Mathf.Min(scale, 3f);
                    Handles.SphereHandleCap(0, p, rot, size, EventType.Repaint);
                    Handles.DrawLine(p, p + rot * TipDirection() * size * 1.8f);
                }
                Handles.Label(point, limited ? "500 bulb limit" : (bulbs.Count - (continuing ? 1 : 0)) + " bulbs");
            }
        }
        if (e.type == EventType.MouseDown && e.button == 0)
        {
            if (!hasStart) { start = point; startNormal = hitNormal; hasStart = true; continuing = false; }
            else if (Vector3.Distance(start, point) > 0.001f)
            {
                var path = Cable(start, point);
                if (Build(path))
                {
                    colorSeed = System.Guid.NewGuid().GetHashCode();
                    hasStart = chain;
                    continuing = chain;
                    if (chain) { start = point; startNormal = hitNormal; }
                }
            }
            e.Use();
            Repaint();
            view.Repaint();
        }
    }

    float Random01(int index, int salt)
    {
        unchecked
        {
            uint n = (uint)colorSeed + (uint)index * 0x9e3779b9u + (uint)salt * 0x85ebca6bu;
            n ^= n >> 16; n *= 0x7feb352du; n ^= n >> 15; n *= 0x846ca68bu; n ^= n >> 16;
            return (n & 0xffffff) / 16777216f;
        }
    }

    int ColorIndex(int index)
    {
        if (paletteMode >= 2) return paletteMode - 2;
        if (paletteMode == 1) return index % 3;
        if (!avoidRepeat) return (int)(Random01(index, 0)*3);
        int c = (int)(Random01(0, 0)*3);
        for (int i = 1; i <= index; i++) c = (c + 1 + (int)(Random01(i, 1)*2)) % 3;
        return c;
    }

    Vector3 TipDirection() => new[] { Vector3.down, Vector3.up, Vector3.forward, Vector3.back, Vector3.right, Vector3.left }[Mathf.Clamp(tipAxis,0,5)];

    bool PlaceSurface(Vector2 mouse, out Vector3 point, out Vector3 normal)
    {
        var ray = HandleUtility.GUIPointToWorldRay(mouse);
        float closest = float.PositiveInfinity; point = Vector3.zero; normal = Vector3.up;
        foreach (var h in Physics.RaycastAll(ray,10000f,~0,QueryTriggerInteraction.Ignore))
        {
            if (WinterMeshTools.IsGenerated(h.collider.gameObject) || h.distance >= closest) continue;
            closest=h.distance; point=h.point; normal=h.normal;
        }
        if (!float.IsPositiveInfinity(closest)) return true;
        if (!HandleUtility.PlaceObject(mouse,out point,out normal)) return false;
        var picked=HandleUtility.PickGameObject(mouse,false);
        return picked && !WinterMeshTools.IsGenerated(picked);
    }

    Quaternion BulbRotation(List<Vector3> positions, int i)
    {
        Quaternion basis = Quaternion.identity;
        Vector3 tangent = (positions[Mathf.Min(i+1,positions.Count-1)]-positions[Mathf.Max(i-1,0)]).normalized;
        if(alignment == 1)
        {
            Vector3 n = Vector3.Lerp(startNormal,endNormal,i/(float)Mathf.Max(1,positions.Count-1)).normalized;
            if(n.sqrMagnitude < 0.01f) n=startNormal;
            Vector3 down = n.y > 0.75f ? n : n.y < -0.75f ? Vector3.down : (Vector3.ProjectOnPlane(Vector3.down,n).normalized+n*Mathf.Tan(wallTilt*Mathf.Deg2Rad)).normalized;
            Vector3 up = -down;
            Vector3 front = Vector3.ProjectOnPlane(n,up).normalized;
            if(front.sqrMagnitude<0.01f) front=Vector3.Cross(tangent,up).normalized;
            if(front.sqrMagnitude<0.01f) front=Vector3.ProjectOnPlane(Vector3.forward,up).normalized;
            if(front.sqrMagnitude<0.01f) front=Vector3.ProjectOnPlane(Vector3.right,up).normalized;
            basis=Quaternion.LookRotation(front,up)*Quaternion.FromToRotation(TipDirection(),Vector3.down);
        }
        else if(alignment == 2 && tangent.sqrMagnitude>0.001f)
            basis=Quaternion.LookRotation(tangent,Mathf.Abs(tangent.y)>0.99f?Vector3.forward:Vector3.up);
        return basis*Quaternion.Euler(rotation)*Quaternion.AngleAxis((Random01(i,2)*2-1)*twistVariation,TipDirection());
    }

    void EnsureFolder() => WinterMeshTools.EnsureFolder(Folder);

    Material WireMaterial()
    {
        if (cableMaterial) return cableMaterial;
        EnsureFolder();
        var pipeline = GraphicsSettings.currentRenderPipeline;
        string name = pipeline ? pipeline.GetType().Name : "BuiltIn";
        string path = Folder + "/Wire_" + Hash128.Compute(name + wireColor.ToString("F5")) + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat) return mat;
        Shader shader = Shader.Find(name.Contains("Universal") ? "Universal Render Pipeline/Lit" : name.Contains("HDRender") ? "HDRP/Lit" : "Standard");
        if (!shader) return null;
        mat = new Material(shader) { name = "Christmas Cable" };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor",wireColor);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color",wireColor);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness",0.25f);
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness",0.25f);
        AssetDatabase.CreateAsset(mat,path);
        return mat;
    }

    Mesh Tube(Vector3[] path)
    {
        var vertices = new List<Vector3>(); var normals = new List<Vector3>(); var uv = new List<Vector2>(); var indices = new List<int>();
        Vector3 side = Vector3.zero;
        float distance = 0;
        for (int i = 0; i < path.Length; i++)
        {
            Vector3 tangent = (path[Mathf.Min(i+1,path.Length-1)] - path[Mathf.Max(i-1,0)]).normalized;
            if (tangent.sqrMagnitude < 0.001f) tangent = Vector3.right;
            if (i > 0) distance += Vector3.Distance(path[i],path[i-1]);
            side = Vector3.ProjectOnPlane(side,tangent).normalized;
            if (side.sqrMagnitude < 0.001f) side = Vector3.Cross(tangent,Mathf.Abs(tangent.y)>0.95f?Vector3.right:Vector3.up).normalized;
            Vector3 other = Vector3.Cross(tangent,side).normalized;
            for (int j = 0; j <= cableSides; j++)
            {
                float angle = j * Mathf.PI*2/cableSides;
                Vector3 n = side*Mathf.Cos(angle)+other*Mathf.Sin(angle);
                vertices.Add(path[i]-path[0]+n*width*0.5f); normals.Add(n); uv.Add(new Vector2((float)j/cableSides,distance));
                if (i == 0 || j == cableSides) continue;
                int a = (i-1)*(cableSides+1)+j, b = i*(cableSides+1)+j;
                indices.Add(a); indices.Add(a+1); indices.Add(b);
                indices.Add(a+1); indices.Add(b+1); indices.Add(b);
            }
        }
        var mesh = new Mesh { name = "Christmas Cable", indexFormat = IndexFormat.UInt32 };
        mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetUVs(0,uv); mesh.SetTriangles(indices,0); mesh.RecalculateTangents(); mesh.RecalculateBounds();
        return mesh;
    }

    static bool IsModel(GameObject go)
    {
        if (!go || WinterMeshTools.IsGenerated(go)) return false;
        foreach (var f in go.GetComponentsInChildren<MeshFilter>(true))
            if (f.sharedMesh && f.GetComponent<MeshRenderer>() && !WinterMeshTools.IsGenerated(f.gameObject)) return true;
        foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if (r.sharedMesh) return true;
        return false;
    }

    class ModelPart
    {
        public Mesh mesh;
        public Material[] materials;
        public Matrix4x4 transform;
        public string name;
    }

    List<ModelPart> ModelParts(List<Mesh> temporary)
    {
        var parts = new List<ModelPart>();
        foreach (var f in bulb.GetComponentsInChildren<MeshFilter>(true))
        {
            var r = f.GetComponent<MeshRenderer>();
            if (!r || !f.sharedMesh || WinterMeshTools.IsGenerated(f.gameObject)) continue;
            parts.Add(new ModelPart { mesh = f.sharedMesh, materials = r.sharedMaterials, transform = bulb.transform.worldToLocalMatrix * f.transform.localToWorldMatrix, name = f.name });
        }
        foreach (var r in bulb.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (!r.sharedMesh) continue;
            Mesh staticMesh = r.sharedMesh;
            if (!EditorUtility.IsPersistent(r) && r.gameObject.activeInHierarchy)
            {
                var baked = new Mesh { name = r.sharedMesh.name + " (Static)" };
                temporary.Add(baked);
                try { r.BakeMesh(baked); if (baked.vertexCount > 0) staticMesh = baked; }
                catch (System.Exception) { }
            }
            parts.Add(new ModelPart { mesh = staticMesh, materials = r.sharedMaterials, transform = bulb.transform.worldToLocalMatrix * r.transform.localToWorldMatrix, name = r.name });
        }
        return parts;
    }

    Material DefaultBulbMaterial()
    {
        EnsureFolder();
        var pipeline = GraphicsSettings.currentRenderPipeline;
        string name = pipeline ? pipeline.GetType().Name : "BuiltIn";
        string path = Folder + "/AutoBulb_" + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat) return mat;
        var shader = Shader.Find(name.Contains("Universal") ? "Universal Render Pipeline/Lit" : name.Contains("HDRender") ? "HDRP/Lit" : "Standard");
        if (!shader) shader = Shader.Find("Standard");
        if (!shader) throw new System.InvalidOperationException("No compatible Lit shader found.");
        mat = new Material(shader) { name = "Automatic bulb" };
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    static int MaterialScore(Material mat, string partName)
    {
        string name = mat.name.ToLowerInvariant();
        string part = partName.ToLowerInvariant();
        int score = 0;
        if (name.Contains("glass") || name.Contains("emiss") || name.Contains("glow")) score += 100;
        else if (name.Contains("bulb") || name.Contains("light") || name.Contains("lens")) score += 60;
        if (mat.IsKeywordEnabled("_EMISSION") || mat.IsKeywordEnabled("_EMISSIVE_COLOR_MAP")) score += 80;
        if (part.Contains("glass") || part.Contains("bulb") || part.Contains("lens")) score += 20;
        if (name.Contains("wire") || name.Contains("socket") || name.Contains("metal") || name.Contains("base") || name.Contains("cap")) score -= 100;
        return score;
    }

    Material FindBulbMaterial(List<ModelPart> parts)
    {
        Material best = null;
        int bestScore = int.MinValue;
        foreach (var part in parts)
        {
            for (int i = 0; i < part.materials.Length; i++)
            {
                var mat = part.materials[i];
                if (!mat) continue;
                if (mat == bulbMaterial) return mat;
                int score = MaterialScore(mat, part.name);
                if (score > bestScore) { best = mat; bestScore = score; }
            }
        }
        return best ? best : DefaultBulbMaterial();
    }

    Material Variant(Material source,int colorIndex,int phase)
    {
        EnsureFolder();
        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(source,out string guid,out long localId);
        string sourcePath=AssetDatabase.GetAssetPath(source);
        string dependency=string.IsNullOrEmpty(sourcePath)?source.name:AssetDatabase.GetAssetDependencyHash(sourcePath).ToString();
        Color color=Colors[colorIndex];
        string key=Hash128.Compute("V52:"+guid+":"+localId+":"+dependency+":"+color.ToString("F5")+":"+glow.ToString("R",System.Globalization.CultureInfo.InvariantCulture)).ToString();
        string name="MokraBulb_"+colorIndex+"_"+phase+"_"+key;
        string path=Folder+"/"+name+".mat";
        var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(mat)return mat;
        bool supported = (source.HasProperty("_BaseColor") || source.HasProperty("_Color")) && (source.HasProperty("_EmissionColor") || source.HasProperty("_EmissiveColor"));
        mat=new Material(supported ? source : DefaultBulbMaterial()){name=name};
        if(mat.HasProperty("_BaseColor"))mat.SetColor("_BaseColor",color);
        if(mat.HasProperty("_Color"))mat.SetColor("_Color",color);
        if(mat.HasProperty("_EmissionColor"))mat.SetColor("_EmissionColor",color*glow);
        if(mat.HasProperty("_EmissiveColor"))mat.SetColor("_EmissiveColor",color*glow);
        if(mat.HasProperty("_EmissiveColorLDR"))mat.SetColor("_EmissiveColorLDR",color);
        mat.EnableKeyword("_EMISSION");
        mat.globalIlluminationFlags=MaterialGlobalIlluminationFlags.None;
        AssetDatabase.CreateAsset(mat,path);return mat;
    }

    bool Build(Vector3[] path)
    {
        var positions=Bulbs(path,out bool limited);
        if(limited){ShowNotification(new GUIContent("Increase spacing: max 500 bulbs per segment."));return false;}
        var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if(!WinterMeshTools.ValidScene(scene)){ShowNotification(new GUIContent("Open a loaded map scene first."));return false;}
        if(collection && (collection.scene!=scene || !WinterMeshTools.Owns(collection,Folder))) collection=null;
        if(!collection&&!newCollection)collection=WinterMeshTools.Find(scene,Folder);
        Undo.IncrementCurrentGroup(); int group=Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Build Christmas Lights");
        bool created=!collection;
        if(created)
        {
            collection=new GameObject(string.IsNullOrWhiteSpace(strandName)?"Christmas Lights":strandName);
            collection.transform.position=path[0];
            collection.AddComponent<MeshFilter>();collection.AddComponent<MeshRenderer>();
            Undo.RegisterCreatedObjectUndo(collection,"Create light collection");
        }
        var root=collection;
        var filter=root.GetComponent<MeshFilter>();var renderer=root.GetComponent<MeshRenderer>();
        var manager=root.GetComponent<ChristmasLightManager>();
        var batches=new WinterMeshTools.Batches();
        if(filter.sharedMesh)batches.Add(filter.sharedMesh,renderer.sharedMaterials,Matrix4x4.identity);
        int baseIndex=manager?manager.bulbCount:0;
        if(!manager && filter.sharedMesh)
        {
            string[] oldName=filter.sharedMesh.name.Split('|');
            if(oldName.Length>1)int.TryParse(oldName[1],out baseIndex);
        }
        Mesh cable=null, result=null;
        var temporary=new List<Mesh>();
        try
        {
        var parts=ModelParts(temporary);
        if(parts.Count==0) throw new System.InvalidOperationException("The selected model has no usable mesh geometry.");
        var source=FindBulbMaterial(parts);
        Material wireMat=makeCable?WireMaterial():null;
        if(makeCable&&!wireMat)wireMat=DefaultBulbMaterial();
        if(makeCable)
        {
            cable=Tube(path);
            batches.Add(cable,new[]{wireMat},root.transform.worldToLocalMatrix*Matrix4x4.Translate(path[0]));
        }
        var variants=new Dictionary<int,Material>();
        int count=0;
        for(int i=continuing?1:0;i<positions.Count;i++)
        {
            int c=ColorIndex(i),phase=(baseIndex+count)%8,key=c*8+phase;
            if(!variants.TryGetValue(key,out var variant)){variant=Variant(source,c,phase);variants[key]=variant;}
            Quaternion rot=BulbRotation(positions,i);
            var size=bulb.transform.localScale*scale*(1+(Random01(i,3)*2-1)*scaleVariation);
            var matrix=root.transform.worldToLocalMatrix*Matrix4x4.TRS(positions[i]+rot*bulbOffset,rot,size);
            foreach(var part in parts)
            {
                var mats=new Material[part.mesh.subMeshCount];
                for(int j=0;j<mats.Length;j++)
                {
                    var original=part.materials.Length>0?part.materials[Mathf.Min(j,part.materials.Length-1)]:null;
                    mats[j]=!original||original==source?variant:original;
                }
                batches.Add(part.mesh,mats,matrix*part.transform);
            }
            count++;
        }
            result=batches.Build("Christmas Lights|"+(baseIndex+count),out var materials);
            if(result.vertexCount==0)throw new System.InvalidOperationException("The model has no triangle geometry.");
            bool animated=prepareAnimation;
            if(markStatic)WinterMeshTools.TryLightmapUV(result);
            WinterMeshTools.SaveMesh(result,Folder,"Lights");
            Undo.RecordObjects(new Object[]{filter,renderer,root},"Extend Christmas Lights");
            filter.sharedMesh=result;renderer.sharedMaterials=materials;
            if(prepareAnimation&&!manager)manager=Undo.AddComponent<ChristmasLightManager>(root);
            if(manager){Undo.RecordObject(manager,"Update light count");manager.bulbCount=baseIndex+count;manager.enabled=animated;EditorUtility.SetDirty(manager);}
            GameObjectUtility.SetStaticEditorFlags(root,markStatic?(animated?StaticEditorFlags.ContributeGI:StaticEditorFlags.BatchingStatic|StaticEditorFlags.ContributeGI):0);
            EditorSceneManager.MarkSceneDirty(root.scene);AssetDatabase.SaveAssets();newCollection=false;
            Undo.CollapseUndoOperations(group);return true;
        }
        catch(System.Exception ex)
        {
            if(result&&!AssetDatabase.Contains(result))DestroyImmediate(result);
            if(created){Undo.DestroyObjectImmediate(root);collection=null;}
            Debug.LogException(ex);ShowNotification(new GUIContent("Could not build: "+ex.Message));return false;
        }
        finally {if(cable)DestroyImmediate(cable);foreach(var m in temporary)if(m)DestroyImmediate(m);}
    }
}

internal static class WinterMeshTools
{
    internal static void StopOther(EditorWindow active)
    {
        foreach(var w in Resources.FindObjectsOfTypeAll<ChristmasLightBuilder>())if(w!=active)w.Stop();
        foreach(var w in Resources.FindObjectsOfTypeAll<SnowPainter>())if(w!=active)w.Stop();
    }
    internal static void TryLightmapUV(Mesh mesh)
    {
        try { if(mesh && mesh.vertexCount>0) Unwrapping.GenerateSecondaryUVSet(mesh); }
        catch(System.Exception ex) { Debug.LogWarning("Mokra: could not generate lightmap UVs. The mesh was still created. " + ex.Message); }
    }
    internal static void EnsureFolder(string path)
    {
        string[] p=path.Split('/');string parent=p[0];
        for(int i=1;i<p.Length;i++) {string next=parent+"/"+p[i];if(!AssetDatabase.IsValidFolder(next))AssetDatabase.CreateFolder(parent,p[i]);parent=next;}
    }
    internal static void SaveMesh(Mesh mesh,string folder,string name)
    {
        EnsureFolder(folder);AssetDatabase.CreateAsset(mesh,AssetDatabase.GenerateUniqueAssetPath(folder+"/"+name+".asset"));
    }
    internal static bool ValidScene(UnityEngine.SceneManagement.Scene scene)
    {
        return scene.IsValid() && scene.isLoaded && !EditorSceneManager.IsPreviewScene(scene);
    }
    internal static GameObject CreateSceneRoot(string name,UnityEngine.SceneManagement.Scene scene)
    {
        if(!ValidScene(scene))throw new System.InvalidOperationException("Open a loaded map scene first.");
        var root=new GameObject(name);
        try
        {
            if(root.scene!=scene)UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root,scene);
            return root;
        }
        catch { Object.DestroyImmediate(root);throw; }
    }
    internal static bool Owns(GameObject go,string folder)
    {
        if(!go||!ValidScene(go.scene)||!go.GetComponent<MeshRenderer>())return false;
        var f=go.GetComponent<MeshFilter>();return f&&f.sharedMesh&&AssetDatabase.GetAssetPath(f.sharedMesh).StartsWith(folder+"/",System.StringComparison.Ordinal);
    }
    internal static bool IsGenerated(GameObject go)=>Owns(go,"Assets/MokraGenerated/WinterV5/Lights")||Owns(go,"Assets/MokraGenerated/WinterV5/Snow");
    internal static GameObject Find(UnityEngine.SceneManagement.Scene scene,string folder)
    {
        if(!ValidScene(scene))return null;
        foreach(var root in scene.GetRootGameObjects())foreach(var f in root.GetComponentsInChildren<MeshFilter>(true))if(Owns(f.gameObject,folder))return f.gameObject;
        return null;
    }
    internal class Batches
    {
        class Part
        {
            public Mesh mesh;
            public int submesh;
            public Matrix4x4 matrix;
        }
        readonly Dictionary<Material,List<Part>> groups=new Dictionary<Material,List<Part>>();
        readonly List<Material> order=new List<Material>();
        internal void Add(Mesh mesh,Material[] materials,Matrix4x4 matrix)
        {
            if(!mesh||materials==null||materials.Length==0)return;
            for(int i=0;i<mesh.subMeshCount;i++)
            {
                if(mesh.GetTopology(i)!=MeshTopology.Triangles)continue;
                var mat=materials[Mathf.Min(i,materials.Length-1)];if(!mat)continue;
                if(!groups.TryGetValue(mat,out var list)){list=new List<Part>();groups.Add(mat,list);order.Add(mat);}
                list.Add(new Part{mesh=mesh,submesh=i,matrix=matrix});
            }
        }
        class Source
        {
            public Vector3[] vertices,normals;
            public Vector4[] tangents;
            public Vector2[] uv,uv2;
            public Color32[] colors;
            public Dictionary<int,int[]> indices=new Dictionary<int,int[]>();
            public Source(Mesh m)
            {
                try
                {
                    vertices=m.vertices;normals=m.normals;tangents=m.tangents;uv=m.uv;uv2=m.uv2;colors=m.colors32;
                    if(vertices.Length!=m.vertexCount)throw new System.InvalidOperationException("Mesh vertex data is unavailable.");
                }
                catch(System.Exception ex)
                {
                    throw new System.InvalidOperationException("Cannot read mesh '"+m.name+"' from '"+AssetDatabase.GetAssetPath(m)+"'. Check the source model import settings and build outside Play Mode.",ex);
                }
            }
        }
        internal Mesh Build(string name,out Material[] materials,bool deduplicate=false)
        {
            var vertices=new List<Vector3>();var normals=new List<Vector3>();var tangents=new List<Vector4>();
            var uv=new List<Vector2>();var uv2=new List<Vector2>();var colors=new List<Color32>();
            var indices=new List<List<int>>();var sources=new Dictionary<Mesh,Source>();
            bool recalcNormals=false;
            foreach(var mat in order)
            {
                var tris=new List<int>();indices.Add(tris);
                var faces=deduplicate?new HashSet<(Vector3Int,Vector3Int,Vector3Int)>():null;
                foreach(var p in groups[mat])
                {
                    if(!sources.TryGetValue(p.mesh,out var source)){source=new Source(p.mesh);sources.Add(p.mesh,source);}
                    if(!source.indices.TryGetValue(p.submesh,out var input)){input=p.mesh.GetIndices(p.submesh);source.indices.Add(p.submesh,input);}
                    var remap=new Dictionary<int,int>();
                    Matrix4x4 normalMatrix=p.matrix.inverse.transpose;
                    bool mirrored=p.matrix.determinant<0;
                    int Index(int old)
                    {
                        if(remap.TryGetValue(old,out int existing))return existing;
                        int index=vertices.Count;remap.Add(old,index);
                        vertices.Add(p.matrix.MultiplyPoint3x4(source.vertices[old]));
                        Vector3 n=Vector3.up;
                        if(source.normals.Length==source.vertices.Length)n=normalMatrix.MultiplyVector(source.normals[old]).normalized;
                        else recalcNormals=true;
                        normals.Add(n);
                        Vector4 t=source.tangents.Length==source.vertices.Length?source.tangents[old]:new Vector4(1,0,0,1);
                        var direction=Vector3.ProjectOnPlane(p.matrix.MultiplyVector(new Vector3(t.x,t.y,t.z)),n).normalized;
                        if(direction.sqrMagnitude<0.001f)direction=Vector3.Cross(n,Mathf.Abs(n.y)<0.95f?Vector3.up:Vector3.right).normalized;
                        tangents.Add(new Vector4(direction.x,direction.y,direction.z,mirrored?-t.w:t.w));
                        uv.Add(source.uv.Length==source.vertices.Length?source.uv[old]:Vector2.zero);
                        uv2.Add(source.uv2.Length==source.vertices.Length?source.uv2[old]:Vector2.zero);
                        colors.Add(source.colors.Length==source.vertices.Length?source.colors[old]:new Color32(255,255,255,255));
                        return index;
                    }
                    for(int i=0;i<input.Length;i+=3)
                    {
                        int a=input[i],b=input[i+(mirrored?2:1)],c=input[i+(mirrored?1:2)];
                        if(faces!=null)
                        {
                            Vector3Int Quant(int j)=>Vector3Int.RoundToInt(p.matrix.MultiplyPoint3x4(source.vertices[j])*10000f);
                            int Compare(Vector3Int first,Vector3Int second){int v=first.x.CompareTo(second.x);if(v!=0)return v;v=first.y.CompareTo(second.y);return v!=0?v:first.z.CompareTo(second.z);}
                            var x=Quant(a);var y=Quant(b);var z=Quant(c);
                            if(Compare(x,y)>0){var t=x;x=y;y=t;}
                            if(Compare(y,z)>0){var t=y;y=z;z=t;}
                            if(Compare(x,y)>0){var t=x;x=y;y=t;}
                            if(!faces.Add((x,y,z)))continue;
                        }
                        tris.Add(Index(a));tris.Add(Index(b));tris.Add(Index(c));
                    }
                }
            }
            var result=new Mesh{name=name,indexFormat=IndexFormat.UInt32};
            try
            {
                result.SetVertices(vertices);result.SetNormals(normals);result.SetTangents(tangents);result.SetUVs(0,uv);result.SetUVs(1,uv2);result.SetColors(colors);
                result.subMeshCount=indices.Count;
                for(int i=0;i<indices.Count;i++)result.SetTriangles(indices[i],i,false);
                if(recalcNormals)result.RecalculateNormals();
                result.RecalculateTangents();result.RecalculateBounds();materials=order.ToArray();return result;
            }
            catch{Object.DestroyImmediate(result);throw;}
        }
    }
}
