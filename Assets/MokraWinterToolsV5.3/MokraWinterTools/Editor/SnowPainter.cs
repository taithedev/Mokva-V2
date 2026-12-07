using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;

public class SnowPainter : EditorWindow
{
    const string Folder = "Assets/MokraGenerated/WinterV5/Snow";
    const string SnowName = "Snow";
    const string LegacySnowName = "Snow Collection";
    const int MaxCells = 5000;
    const int MaxBrushRadiusInCells = 25;
    const int MaxPendingStamps = 64;
    const double PreviewInterval = 1.0 / 30.0;
    const double StampTimeBudget = 0.003;
    const double SaveDelay = 1.5;
    const float EraseDepth = 0.65f;
    [SerializeField] Material snowMaterial;
    [FormerlySerializedAs("collection")]
    [SerializeField] GameObject output;
    [SerializeField] bool advanced;
    [SerializeField] List<MonoScript> scripts = new List<MonoScript>();
    [SerializeField] GameObject componentTemplate;
    [SerializeField] bool addCollider, colliderTrigger;
    [SerializeField] int snowLayer;
    [SerializeField] string snowTag = "Untagged", objectName = SnowName;
    [SerializeField] Transform snowParent;
    [SerializeField] bool inheritSurfaceLayer;
    [SerializeField] Color tint = new Color(0.94f,0.97f,1f);
    [SerializeField] float radius = 0.65f, aspect = 1f, rotation, thickness = 0.075f, spacing = 0.23f;
    [SerializeField] float roughness = 0.17f, detail = 0.18f, falloff = 0.55f, maxSlope = 65f, smoothness = 0.15f;
    [SerializeField] float resolution = 0.055f, offset = 0.003f, textureScale = 1f;
    [SerializeField] bool erase, staticSnow = true, castShadows = true;
    [SerializeField] LayerMask layers = ~0;
    [SerializeField] int shape;
    bool painting, dragging, erasing, hasLast, previewDirty, releasePending;
    double nextPreview, nextSave;
    int control, undoGroup;
    Vector2 scroll, lastMouse;
    Vector3 lastPoint, lastQueuedPoint, origin, normal, right, forward;
    float cell, seed, sampleReach, slopeCosine;
    Collider surface;
    Scene paintScene;
    GameObject stroke;
    Mesh mesh;
    Material activeMaterial;
    readonly Dictionary<Vector2Int,float> field = new Dictionary<Vector2Int,float>();
    readonly Dictionary<Vector2Int,Sample> samples = new Dictionary<Vector2Int,Sample>();
    readonly HashSet<Vector2Int> cells = new HashSet<Vector2Int>();
    readonly Queue<Ray> pendingStamps = new Queue<Ray>(MaxPendingStamps + 16);
    readonly Dictionary<Collider, bool> strokeSurfaces = new Dictionary<Collider, bool>();
    RaycastHit[] raycastHits = new RaycastHit[16];
    Collider outlineCollider;
    Vector3 outlinePoint, outlineNormal;
    float outlineRadius, outlineAspect, outlineRotation;
    int outlineShape;

    readonly List<GameObject> previewParts = new List<GameObject>();
    readonly List<CombineInstance> combineParts = new List<CombineInstance>();
    readonly List<Vector3> vertices = new List<Vector3>();
    readonly List<Vector2> uv = new List<Vector2>();
    readonly List<Vector3> combinedNormals = new List<Vector3>();
    readonly List<Vector4> combinedTangents = new List<Vector4>();
    readonly List<Color32> combinedColors = new List<Color32>();
    readonly List<int> triangles = new List<int>();
    readonly Dictionary<Edge,int> vertexCache = new Dictionary<Edge,int>();
    readonly int[] polygon = new int[4];
    readonly Vector3[] brushOutline = new Vector3[33];
    readonly HashSet<Mesh> pendingAssets = new HashSet<Mesh>();
    readonly HashSet<GameObject> pendingColliders = new HashSet<GameObject>();
    readonly Dictionary<Mesh, GameObject> editedOutputs = new Dictionary<Mesh, GameObject>();
    readonly Dictionary<Vector3Int, List<EraseStamp>> eraseBuckets = new Dictionary<Vector3Int, List<EraseStamp>>();
    float eraseBucketSize;

    struct EraseStamp
    {
        public Vector3 point, normal, right, forward;
    }
    struct Sample { public Vector3 p,n; public bool valid; }
    struct Node { public Vector2Int key; public float value; public Sample sample; }
    struct Edge : System.IEquatable<Edge>
    {
        public Vector2Int a,b;
        public Edge(Vector2Int x,Vector2Int y) { bool order = x.x < y.x || (x.x == y.x && x.y <= y.y); a = order?x:y; b=order?y:x; }
        public bool Equals(Edge e) => a == e.a && b == e.b;
        public override bool Equals(object o) => o is Edge e && Equals(e);
        public override int GetHashCode() => unchecked(a.GetHashCode()*397 ^ b.GetHashCode());
    }

    [MenuItem("Tools/Mokra/SnowPainter")]
    static void Open() => GetWindow<SnowPainter>("SnowPainter");
    void OnEnable()
    {
        minSize = new Vector2(330,460);
        if (objectName == LegacySnowName) objectName = SnowName;
        painting = false;
        if (!output) output = WinterMeshTools.Find(SceneManager.GetActiveScene(), Folder);
        EditorApplication.update += UpdateEditor;
        SceneView.duringSceneGui += SceneGUI;
        Undo.undoRedoPerformed += OnUndoRedo;
        EditorSceneManager.sceneSaving += OnSceneSaving;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    void OnDisable()
    {
        Stop();
        EditorApplication.update -= UpdateEditor;
        SceneView.duringSceneGui -= SceneGUI;
        Undo.undoRedoPerformed -= OnUndoRedo;
        EditorSceneManager.sceneSaving -= OnSceneSaving;
        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
    }

    void OnUndoRedo()
    {
        foreach (var pair in editedOutputs)
        {
            var saved = pair.Key;
            if (!saved) continue;
            bool changed = EditorUtility.IsDirty(saved);
            if (changed)
            {
                saved.UploadMeshData(false);
                if (pair.Value)
                    RefreshRenderer(pair.Value.GetComponent<MeshFilter>(), pair.Value.GetComponent<MeshRenderer>());
                QueueSave(saved);
            }
            if (!pair.Value) continue;
            var collider = pair.Value.GetComponent<MeshCollider>();
            var expected = saved.vertexCount > 0 ? saved : null;
            if (collider && (changed || collider.sharedMesh != expected)) pendingColliders.Add(pair.Value);
        }
        if (!painting) Flush();
        Refresh();
    }

    void OnSceneSaving(Scene scene, string path)
    {
        if (dragging && paintScene == scene) Finish();
        Flush();
    }

    void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingEditMode) Stop();
    }
    void Refresh() { Repaint(); SceneView.RepaintAll(); }
    void Preset(int i)
    {
        radius = i == 0 ? 0.8f : i == 1 ? 0.48f : 1.2f;
        thickness = i == 0 ? 0.035f : i == 1 ? 0.16f : 0.23f;
        falloff = i == 0 ? 0.38f : 0.7f; roughness = i == 2 ? 0.3f : 0.14f;
        detail = i == 0 ? 0.1f : 0.24f; aspect = i == 2 ? 1.6f : 1f; shape = 0;
    }
    void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        GUILayout.Label("MOKRA / WINTER TOOLS V5.3", EditorStyles.miniBoldLabel);
        GUILayout.Label("SnowPainter",EditorStyles.largeLabel);
        EditorGUILayout.HelpBox("Paint onto colliders. Q/E rotate, [ / ] resize, Shift erases, Alt orbits, Esc stops.",MessageType.None);
        EditorGUILayout.LabelField("Output",output ? output.name : "One Snow mesh per scene");
        using (new EditorGUI.DisabledScope(dragging))
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Dusting")) Preset(0);
                if (GUILayout.Button("Soft piles")) Preset(1);
                if (GUILayout.Button("Drifts")) Preset(2);
            }
            GUILayout.Label("01 / Brush",EditorStyles.boldLabel);
            erase = GUILayout.Toolbar(erase?1:0,new[]{"PAINT","ERASE"}) == 1;
            shape = EditorGUILayout.Popup("Brush shape",shape,new[]{"Round / ellipse","Rounded square"});
            radius = EditorGUILayout.Slider("Radius (m)",radius,0.05f,5f);
            aspect = EditorGUILayout.Slider("Length ratio",aspect,0.25f,3f);
            rotation = EditorGUILayout.Slider("Rotation",rotation,-180f,180f);
            thickness = EditorGUILayout.Slider("Thickness",thickness,0.005f,0.6f);
            snowMaterial = (Material)EditorGUILayout.ObjectField("Snow material",snowMaterial,typeof(Material),false);
            addCollider = EditorGUILayout.Toggle("Mesh collider",addCollider);
            advanced=EditorGUILayout.Foldout(advanced,"Advanced / scripts",true);
            if(advanced)
            {
            using (new EditorGUI.DisabledScope(painting || !output))
            {
                if (GUILayout.Button("Select snow object")) Selection.activeGameObject = output;
                if (GUILayout.Button("Generate lightmap UVs")) GenerateLightmapUVs();
            }
            spacing = EditorGUILayout.Slider("Stroke spacing",spacing,0.1f,0.7f);
            GUILayout.Space(8);
            GUILayout.Label("02 / Snow geometry",EditorStyles.boldLabel);
            falloff = EditorGUILayout.Slider("Soft edges",falloff,0.1f,1f);
            roughness = EditorGUILayout.Slider("Edge irregularity",roughness,0f,0.45f);
            detail = EditorGUILayout.Slider("Surface detail",detail,0f,0.65f);
            resolution = EditorGUILayout.Slider("Mesh grid size",resolution,0.02f,0.25f);
            offset = EditorGUILayout.Slider("Surface lift",offset,0.001f,0.03f);
            GUILayout.Space(8);
            GUILayout.Label("03 / Surfaces and materials",EditorStyles.boldLabel);
            int mask = EditorGUILayout.MaskField("Paint layers",LayerMaskToMask(layers),UnityEditorInternal.InternalEditorUtility.layers);
            layers = MaskToLayerMask(mask);
            maxSlope = EditorGUILayout.Slider("Maximum slope",maxSlope,0f,180f);
            if (!snowMaterial) { tint = EditorGUILayout.ColorField("Snow tint",tint); smoothness = EditorGUILayout.Slider("Smoothness",smoothness,0f,1f); }
            textureScale = EditorGUILayout.Slider("UV tiling",textureScale,0.1f,10f);
            staticSnow = EditorGUILayout.Toggle("Mark batching static",staticSnow);
            castShadows = EditorGUILayout.Toggle("Cast shadows",castShadows);
            GUILayout.Space(8);
            GUILayout.Label("04 / Generated objects",EditorStyles.boldLabel);
            objectName = EditorGUILayout.TextField("Object name",objectName);
            snowParent = (Transform)EditorGUILayout.ObjectField("Parent (optional)",snowParent,typeof(Transform),true);
            snowTag = EditorGUILayout.TagField("Tag",snowTag);
            inheritSurfaceLayer = EditorGUILayout.Toggle("Use surface layer",inheritSurfaceLayer);
            if (!inheritSurfaceLayer) snowLayer = EditorGUILayout.LayerField("Snow layer",snowLayer);
            if (addCollider)
            {
                colliderTrigger = EditorGUILayout.Toggle("Trigger (convex)",colliderTrigger);
                if (colliderTrigger) EditorGUILayout.HelpBox("Trigger uses a convex hull and may simplify large patches. For precise solid snow leave Trigger off.",MessageType.Info);
            }
            GUILayout.Space(8);
            GUILayout.Label("05 / Scripts and components",EditorStyles.boldLabel);
            componentTemplate = (GameObject)EditorGUILayout.ObjectField("Script settings template",componentTemplate,typeof(GameObject),true);
            EditorGUILayout.HelpBox("Copies MonoBehaviours from the template root, including Inspector settings. Add extra scripts below. Components are attached once to a new snow object. For existing objects, add or edit scripts directly in the Inspector.",MessageType.None);
            for(int i=0;i<scripts.Count;i++)
            {
                using(new EditorGUILayout.HorizontalScope())
                {
                    scripts[i]=(MonoScript)EditorGUILayout.ObjectField("Script "+(i+1),scripts[i],typeof(MonoScript),false);
                    if(GUILayout.Button("Remove",GUILayout.Width(65))){scripts.RemoveAt(i);i--;}
                }
            }
            if(GUILayout.Button("+ Add script"))scripts.Add(null);
            }
        }
        GUILayout.Space(10);
        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
        {
            if (GUILayout.Button(painting?"STOP PAINTING":"START PAINTING",GUILayout.Height(40)))
            {
                if (painting) Stop();
                else StartPainting();
            }
        }
        EditorGUILayout.LabelField("Strokes save to one mesh after a brief pause. Save the scene to keep a new Snow object.",EditorStyles.wordWrappedMiniLabel);
        EditorGUILayout.EndScrollView();
        if (GUI.changed) SceneView.RepaintAll();
    }
    static int LayerMaskToMask(LayerMask value)
    {
        int mask=0; var names=UnityEditorInternal.InternalEditorUtility.layers;
        for (int i=0;i<names.Length;i++) if ((value.value & (1<<LayerMask.NameToLayer(names[i]))) != 0) mask |= 1<<i;
        return mask;
    }
    static LayerMask MaskToLayerMask(int mask)
    {
        int value=0; var names=UnityEditorInternal.InternalEditorUtility.layers;
        for (int i=0;i<names.Length;i++) if ((mask & (1<<i)) != 0) value |= 1<<LayerMask.NameToLayer(names[i]);
        return value;
    }
    void StartPainting()
    {
        WinterMeshTools.StopOther(this);
        if (!output) output = WinterMeshTools.Find(SceneManager.GetActiveScene(), Folder);
        if (WinterMeshTools.Owns(output, Folder))
        {
            var filter = output.GetComponent<MeshFilter>();
            var saved = filter.sharedMesh;
            if (saved.vertexCount > 0 && !saved.HasVertexAttribute(VertexAttribute.TexCoord1))
            {
                var renderer = output.GetComponent<MeshRenderer>();
                RefreshRenderer(filter, renderer);
                if (renderer.receiveGI != ReceiveGI.LightProbes || renderer.lightmapIndex >= 0
                    || renderer.realtimeLightmapIndex >= 0 || !renderer.probeAnchor)
                {
                    Undo.RecordObject(renderer, "Refresh Snow Lighting");
                    UseProbeLighting(renderer);
                    EditorSceneManager.MarkSceneDirty(output.scene);
                }
            }
        }
        painting = true;
        SceneView.lastActiveSceneView?.Focus();
        Refresh();
    }

    internal void Stop()
    {
        Finish();
        painting = false;
        Flush();
        Refresh();
    }
    static void EnsureFolder() => WinterMeshTools.EnsureFolder(Folder);
    Material GetMaterial()
    {
        if (snowMaterial) return snowMaterial;
        EnsureFolder();
        var rp=GraphicsSettings.currentRenderPipeline; string name=rp?rp.GetType().Name:"BuiltIn";
        string path=Folder+"/Snow_"+Hash128.Compute(name+tint.ToString("F5")+smoothness.ToString("R"))+".mat";
        var mat=AssetDatabase.LoadAssetAtPath<Material>(path); if (mat) return mat;
        Shader shader=Shader.Find(name.Contains("Universal")?"Universal Render Pipeline/Lit":name.Contains("HDRender")?"HDRP/Lit":"Standard");
        if (!shader) return null;
        mat=new Material(shader){name="Mokra Snow"};
        if(mat.HasProperty("_BaseColor"))mat.SetColor("_BaseColor",tint);
        if(mat.HasProperty("_Color"))mat.SetColor("_Color",tint);
        if(mat.HasProperty("_Metallic"))mat.SetFloat("_Metallic",0);
        if(mat.HasProperty("_Smoothness"))mat.SetFloat("_Smoothness",smoothness);
        if(mat.HasProperty("_Glossiness"))mat.SetFloat("_Glossiness",smoothness);
        AssetDatabase.CreateAsset(mat,path); return mat;
    }
    bool IsPaintSurface(Collider collider)
    {
        if (!collider) return false;
        if (dragging && strokeSurfaces.TryGetValue(collider, out bool cached)) return cached;
        var obj = collider.gameObject;
        bool allowed = WinterMeshTools.ValidScene(obj.scene) && !WinterMeshTools.IsGenerated(obj);
        if (dragging) strokeSurfaces[collider] = allowed;
        return allowed;
    }

    bool Hit(Ray ray, out RaycastHit hit)
    {
        if (!Physics.Raycast(ray, out hit, 10000f, layers, QueryTriggerInteraction.Ignore)) return false;
        if (IsPaintSurface(hit.collider)) return true;

        int count = Physics.RaycastNonAlloc(ray, raycastHits, 10000f, layers, QueryTriggerInteraction.Ignore);
        while (count == raycastHits.Length)
        {
            raycastHits = new RaycastHit[raycastHits.Length * 2];
            count = Physics.RaycastNonAlloc(ray, raycastHits, 10000f, layers, QueryTriggerInteraction.Ignore);
        }
        float nearest = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            var candidate = raycastHits[i];
            if (candidate.distance >= nearest || !IsPaintSurface(candidate.collider)) continue;
            nearest = candidate.distance;
            hit = candidate;
        }
        return !float.IsPositiveInfinity(nearest);
    }

    bool Valid(RaycastHit hit) => hit.collider && Vector3.Angle(hit.normal,Vector3.up)<=maxSlope+0.01f;
    void Basis(Vector3 n,out Vector3 x,out Vector3 y)
    {
        x=Vector3.ProjectOnPlane(Vector3.right,n).normalized;
        if(x.sqrMagnitude<0.001f)x=Vector3.ProjectOnPlane(Vector3.forward,n).normalized;
        y=Vector3.Cross(n,x).normalized;
    }
    Vector2 Rotated(Vector2 p,float degrees)
    {
        float a=degrees*Mathf.Deg2Rad,c=Mathf.Cos(a),s=Mathf.Sin(a);
        return new Vector2(p.x*c-p.y*s,p.x*s+p.y*c);
    }
    float BrushDistance(Vector2 p)
    {
        p=Rotated(p,-rotation); p.x/=radius*aspect; p.y/=radius;
        if(shape==0)return p.magnitude;
        return Mathf.Pow(Mathf.Pow(Mathf.Abs(p.x),4)+Mathf.Pow(Mathf.Abs(p.y),4),0.25f);
    }
    void Preview(RaycastHit hit,bool remove)
    {
        Basis(hit.normal,out var x,out var y);
        Color c=remove?new Color(1f,0.35f,0.3f):Valid(hit)?new Color(0.55f,0.86f,1f):Color.gray;
        if (outlineCollider != hit.collider || outlinePoint != hit.point || outlineNormal != hit.normal
            || outlineRadius != radius || outlineAspect != aspect || outlineRotation != rotation || outlineShape != shape)
        {
            outlineCollider = hit.collider;
            outlinePoint = hit.point;
            outlineNormal = hit.normal;
            outlineRadius = radius;
            outlineAspect = aspect;
            outlineRotation = rotation;
            outlineShape = shape;
            float reach = Mathf.Max(radius * aspect, radius) * 1.5f + 0.1f;
            for (int i = 0; i < brushOutline.Length; i++)
            {
                float angle = i * Mathf.PI * 2 / (brushOutline.Length - 1);
                float px = Mathf.Cos(angle), py = Mathf.Sin(angle);
                if (shape == 1)
                {
                    px = Mathf.Sign(px) * Mathf.Sqrt(Mathf.Abs(px));
                    py = Mathf.Sign(py) * Mathf.Sqrt(Mathf.Abs(py));
                }
                var p = Rotated(new Vector2(px * radius * aspect, py * radius), rotation);
                Vector3 flat = hit.point + x * p.x + y * p.y;
                brushOutline[i] = hit.collider.Raycast(new Ray(flat + hit.normal * reach, -hit.normal), out var sample, reach * 2)
                    ? sample.point + sample.normal * 0.012f : flat + hit.normal * 0.012f;
            }
        }
        var depthTest = Handles.zTest;
        Handles.zTest = CompareFunction.LessEqual;
        using (new Handles.DrawingScope(new Color(c.r, c.g, c.b, .13f)))
            Handles.DrawAAConvexPolygon(brushOutline);
        Handles.zTest = depthTest;
        Handles.color = c;
        Handles.DrawAAPolyLine(3, brushOutline);
        var dir=Rotated(new Vector2(radius*aspect,0),rotation);
        Handles.DrawLine(hit.point+hit.normal*0.025f,hit.point+x*dir.x+y*dir.y+hit.normal*0.025f);
        Handles.Label(hit.point+hit.normal*0.08f,(remove?"Erase":Valid(hit)?"Snow":"Slope blocked")+"  "+radius.ToString("0.00")+"m / "+rotation.ToString("0")+"\u00b0");
    }
    void SceneGUI(SceneView view)
    {
        if(!painting)return;
        if(EditorApplication.isPlayingOrWillChangePlaymode){Stop();return;}
        var e=Event.current; int id=GUIUtility.GetControlID("MokraSnowStudio".GetHashCode(),FocusType.Passive);
        if(e.type==EventType.KeyDown&&e.keyCode==KeyCode.Escape){Stop();e.Use();return;}
        if (dragging && ((e.rawType == EventType.MouseUp && e.button == 0) || e.type == EventType.Ignore))
        {
            if (GUIUtility.hotControl == control) GUIUtility.hotControl = 0;
            releasePending = true;
            if (pendingStamps.Count == 0) Finish();
            if (e.type != EventType.Ignore) e.Use();
            return;
        }
        if(e.alt)return;
        if(!dragging&&e.type==EventType.KeyDown)
        {
            bool used=true;
            switch(e.keyCode){case KeyCode.Q:rotation-=15;break;case KeyCode.E:rotation+=15;break;case KeyCode.LeftBracket:radius/=1.15f;break;case KeyCode.RightBracket:radius*=1.15f;break;default:used=false;break;}
            if(used){rotation=Mathf.Repeat(rotation+180,360)-180;radius=Mathf.Clamp(radius,0.05f,5);e.Use();Refresh();return;}
        }
        if(e.type==EventType.Layout)HandleUtility.AddDefaultControl(id);
        if(e.type==EventType.MouseMove||e.type==EventType.KeyDown||e.type==EventType.KeyUp)view.Repaint();
        if(e.type!=EventType.Repaint&&e.type!=EventType.MouseDown&&e.type!=EventType.MouseDrag)return;
        if (releasePending && e.type == EventType.MouseDown && e.button == 0) Finish();
        if (!Hit(HandleUtility.GUIPointToWorldRay(e.mousePosition), out var hit)) return;
        bool remove = dragging ? erasing : erase || e.shift;
        if(e.type==EventType.Repaint)
        {
            Preview(hit,remove);
            return;
        }
        if(e.type==EventType.MouseDown&&e.button==0&&(remove||Valid(hit)))
        {
            var scene=hit.collider.gameObject.scene;
            if(!WinterMeshTools.ValidScene(scene)){ShowNotification(new GUIContent("Open a loaded map scene first."));return;}
            paintScene=scene;
            if (output && (!WinterMeshTools.Owns(output, Folder) || output.scene != scene)) output = null;
            if (!output) output = WinterMeshTools.Find(scene, Folder);
            if (remove && !output) return;
            if(!remove)
            {
                activeMaterial=snowMaterial?snowMaterial:output?output.GetComponent<MeshRenderer>().sharedMaterial:null;
                if(!activeMaterial)activeMaterial=GetMaterial();
                if(!activeMaterial){ShowNotification(new GUIContent("Assign a compatible snow material."));return;}
            }
            Undo.IncrementCurrentGroup();undoGroup=Undo.GetCurrentGroup();Undo.SetCurrentGroupName(remove?"Erase Snow":"Paint Snow");
            dragging=true;erasing=remove;hasLast=false;control=id;GUIUtility.hotControl=id;
            eraseBucketSize = Mathf.Max(radius * Mathf.Max(1, aspect), EraseDepth);
            Stamp(hit);
            lastMouse = e.mousePosition;
            lastQueuedPoint = hit.point;
            UpdatePreview();
            e.Use();
            view.Repaint();
        }
        else if (e.type == EventType.MouseDrag && dragging && !releasePending && e.button == 0)
        {
            float distance = Vector3.Distance(lastQueuedPoint, hit.point);
            if (distance >= StampSpacing)
            {
                if (pendingStamps.Count >= MaxPendingStamps) ThinPendingStamps();
                int count = Mathf.Clamp(Mathf.CeilToInt(distance / StampSpacing), 1, 16);
                for (int i = 1; i <= count; i++)
                    pendingStamps.Enqueue(HandleUtility.GUIPointToWorldRay(Vector2.Lerp(lastMouse, e.mousePosition, (float)i / count)));
                lastMouse = e.mousePosition;
                lastQueuedPoint = hit.point;
            }
            e.Use();
            view.Repaint();
        }
    }

    float StampSpacing => Mathf.Max(0.01f, radius * Mathf.Min(1, aspect) * spacing);

    void ThinPendingStamps()
    {
        int count = pendingStamps.Count;
        for (int i = 0; i < count; i++)
        {
            var ray = pendingStamps.Dequeue();
            if ((i % 2) == 0 || i == count - 1) pendingStamps.Enqueue(ray);
        }
    }

    void ProcessPendingStamps(double deadline)
    {
        float minDistance = StampSpacing * .75f;
        float minDistanceSquared = minDistance * minDistance;
        while (pendingStamps.Count > 0 && EditorApplication.timeSinceStartup < deadline)
        {
            if (Hit(pendingStamps.Dequeue(), out var hit)
                && (!hasLast || (lastPoint - hit.point).sqrMagnitude >= minDistanceSquared))
                Stamp(hit);
        }
    }

    void Stamp(RaycastHit hit)
    {
        if(!hit.collider||hit.collider.gameObject.scene!=paintScene||!WinterMeshTools.ValidScene(paintScene))return;
        if(erasing)QueueErase(hit);
        else if(Valid(hit))PaintAt(hit);
        else return;
        lastPoint=hit.point;hasLast=true;
    }
    void NewStroke(RaycastHit hit)
    {
        var strokeScene=hit.collider.gameObject.scene;
        if(!WinterMeshTools.ValidScene(strokeScene))return;
        surface=hit.collider;origin=hit.point;normal=hit.normal.normalized;Basis(normal,out right,out forward);
        cell=Mathf.Max(0.003f,Mathf.Min(resolution,radius*Mathf.Min(1,aspect)/5f));
        cell=Mathf.Max(cell,Mathf.Max(radius*aspect,radius)/MaxBrushRadiusInCells);
        float xCoord=Vector3.Dot(origin,right),yCoord=Vector3.Dot(origin,forward);
        origin+=right*(Mathf.Round(xCoord/cell)*cell-xCoord)+forward*(Mathf.Round(yCoord/cell)*cell-yCoord);
        seed=0.314f;
        sampleReach = Mathf.Max(0.5f, Mathf.Max(radius, radius * aspect) * 2f);
        slopeCosine = Mathf.Cos(Mathf.Min(180f, maxSlope + 0.01f) * Mathf.Deg2Rad);
        stroke=WinterMeshTools.CreateSceneRoot("Snow preview",strokeScene);
        stroke.hideFlags=HideFlags.HideAndDontSave;
        stroke.layer=inheritSurfaceLayer?hit.collider.gameObject.layer:snowLayer;
        stroke.transform.position=origin;
        mesh=new Mesh{name="Snow Preview",indexFormat=IndexFormat.UInt32,hideFlags=HideFlags.HideAndDontSave};
        mesh.MarkDynamic();
        stroke.AddComponent<MeshFilter>().sharedMesh=mesh;
        var renderer=stroke.AddComponent<MeshRenderer>();renderer.sharedMaterial=activeMaterial;renderer.receiveShadows=true;renderer.shadowCastingMode=castShadows?ShadowCastingMode.On:ShadowCastingMode.Off;
        field.Clear();samples.Clear();cells.Clear();
    }
    void PaintAt(RaycastHit hit)
    {
        if (stroke && (surface!=hit.collider || Vector3.Dot(normal,hit.normal)<0.65f || cells.Count>=MaxCells))
            StorePreviewPart();
        if(!stroke)NewStroke(hit);
        if(!stroke)return;
        Vector3 delta=hit.point-origin;var center=new Vector2(Vector3.Dot(delta,right),Vector3.Dot(delta,forward));
        float angle = rotation * Mathf.Deg2Rad;
        float cosine = Mathf.Cos(angle), sine = Mathf.Sin(angle);
        float width = radius * aspect;
        float extentX = (Mathf.Abs(cosine) * width + Mathf.Abs(sine) * radius) * (1 + roughness);
        float extentY = (Mathf.Abs(sine) * width + Mathf.Abs(cosine) * radius) * (1 + roughness);
        int x0=Mathf.FloorToInt((center.x-extentX)/cell),x1=Mathf.CeilToInt((center.x+extentX)/cell);
        int y0=Mathf.FloorToInt((center.y-extentY)/cell),y1=Mathf.CeilToInt((center.y+extentY)/cell);
        float inverseWidth = 1f / width;
        float inverseRadius = 1f / radius;
        float edge = 1 + roughness;
        float inverseSoftEdge = 1f / Mathf.Max(0.1f, falloff);
        for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++)
        {
            var key = new Vector2Int(x,y);
            var p = new Vector2(x*cell,y*cell);
            var deltaFromCenter = p - center;
            float bx = (deltaFromCenter.x * cosine + deltaFromCenter.y * sine) * inverseWidth;
            float by = (-deltaFromCenter.x * sine + deltaFromCenter.y * cosine) * inverseRadius;
            if (Mathf.Abs(bx) >= edge || Mathf.Abs(by) >= edge) continue;
            float d = shape == 0 ? Mathf.Sqrt(bx*bx + by*by) : Mathf.Sqrt(Mathf.Sqrt(bx*bx*bx*bx + by*by*by*by));
            if (d >= edge) continue;
            bool exists = field.TryGetValue(key, out float old);
            if (old >= 1f) continue;
            float wobble=(Mathf.PerlinNoise(p.x*2.8f+seed,p.y*2.8f+seed)*2-1)*roughness;
            float influence=Mathf.Clamp01((1+wobble-d)*inverseSoftEdge);
            if (influence <= old) continue;
            field[key] = influence;
            previewDirty = true;
            if (!exists)
            {
                cells.Add(key);
                cells.Add(key + Vector2Int.left);
                cells.Add(key + Vector2Int.down);
                cells.Add(key + Vector2Int.left + Vector2Int.down);
            }
        }
    }
    Sample SurfaceSample(Vector2Int key)
    {
        if(samples.TryGetValue(key,out var result))return result;
        Vector3 flat=origin+right*(key.x*cell)+forward*(key.y*cell);
        if(surface&&surface.Raycast(new Ray(flat+normal*sampleReach,-normal),out var h,sampleReach*2)
            &&Vector3.Dot(h.normal,Vector3.up)>=slopeCosine&&Vector3.Dot(h.normal,normal)>0.25f)
            result=new Sample{p=h.point,n=h.normal,valid=true};
        samples[key]=result;return result;
    }
    Node GetNode(Vector2Int key)
    {
        field.TryGetValue(key,out float value);
        return new Node{key=key,value=value,sample=SurfaceSample(key)};
    }
    void UpdateEditor()
    {
        if (dragging)
        {
            ProcessPendingStamps(EditorApplication.timeSinceStartup + StampTimeBudget);
            if (releasePending && pendingStamps.Count == 0)
            {
                Finish();
            }
            else if (previewDirty && EditorApplication.timeSinceStartup >= nextPreview)
            {
                UpdatePreview();
                SceneView.lastActiveSceneView?.Repaint();
            }
        }
        else if (pendingAssets.Count > 0 && EditorApplication.timeSinceStartup >= nextSave)
        {
            SavePendingMeshes();
        }
    }

    void UpdatePreview()
    {
        if (!previewDirty || EditorApplication.timeSinceStartup < nextPreview) return;
        Rebuild();
        nextPreview = EditorApplication.timeSinceStartup + PreviewInterval;
    }

    void Rebuild()
    {
        if (!stroke || !mesh || !previewDirty) return;
        previewDirty = false;
        vertices.Clear();
        uv.Clear();
        triangles.Clear();
        vertexCache.Clear();
        const float iso=0.015f;
        int Vertex(Node a,Node b)
        {
            var edge=new Edge(a.key,b.key);if(vertexCache.TryGetValue(edge,out int idx))return idx;
            Vector3 point = a.sample.p;
            Vector3 up = a.sample.n;
            float influence = a.value;
            if (a.key != b.key)
            {
                float t = Mathf.InverseLerp(a.value, b.value, iso);
                point = Vector3.Lerp(point, b.sample.p, t);
                up = Vector3.Lerp(up, b.sample.n, t).normalized;
                influence = iso;
            }
            var projected = new Vector2(Vector3.Dot(point, right), Vector3.Dot(point, forward));
            float noise = (Mathf.PerlinNoise(projected.x * 9 + seed, projected.y * 9 + seed) * 2 - 1) * detail;
            float height = thickness * Mathf.SmoothStep(0, 1, influence) * (1 + noise);
            idx = vertices.Count;
            vertexCache[edge] = idx;
            vertices.Add(point + up * (offset + height) - origin);
            uv.Add(projected * textureScale);
            return idx;
        }
        void Triangle(Node a,Node b,Node c)
        {
            if(!a.sample.valid||!b.sample.valid||!c.sample.valid)return;
            float maxEdgeSquared = cell * cell * 16f;
            if ((a.sample.p-b.sample.p).sqrMagnitude > maxEdgeSquared
                || (b.sample.p-c.sample.p).sqrMagnitude > maxEdgeSquared
                || (c.sample.p-a.sample.p).sqrMagnitude > maxEdgeSquared) return;
            int count=0;
            if (a.value >= iso && b.value >= iso && c.value >= iso)
            {
                triangles.Add(Vertex(a,a));
                triangles.Add(Vertex(b,b));
                triangles.Add(Vertex(c,c));
                return;
            }
            for(int i=0;i<3;i++)
            {
                Node n=i==0?a:i==1?b:c,next=i==0?b:i==1?c:a;bool inside=n.value>=iso,other=next.value>=iso;
                if(inside)polygon[count++]=Vertex(n,n);
                if(inside!=other)polygon[count++]=Vertex(n,next);
            }
            for(int i=1;i<count-1;i++){triangles.Add(polygon[0]);triangles.Add(polygon[i]);triangles.Add(polygon[i+1]);}
        }
        foreach (var key in cells)
        {
            var a = GetNode(key);
            var d = GetNode(key + Vector2Int.one);
            if (!a.sample.valid || !d.sample.valid) continue;
            Triangle(a, GetNode(key + Vector2Int.right), d);
            Triangle(a, d, GetNode(key + Vector2Int.up));
        }
        mesh.Clear();mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();
    }
    void SetupComponents(GameObject obj)
    {
        if(snowParent && snowParent.gameObject.scene==obj.scene && snowParent!=obj.transform)Undo.SetTransformParent(obj.transform,snowParent,"Parent snow");
        if(addCollider)
        {
            var collider=Undo.AddComponent<MeshCollider>(obj);
            collider.convex=colliderTrigger;
            collider.isTrigger=colliderTrigger;
        }
        if(componentTemplate)
        {
            var copies=new Dictionary<MonoBehaviour,MonoBehaviour>();
            var used=new HashSet<Component>();
            foreach(var source in componentTemplate.GetComponents<MonoBehaviour>())
            {
                if(!source)continue;
                try
                {
                    MonoBehaviour target=null;
                    foreach(var candidate in obj.GetComponents(source.GetType()))
                        if(candidate.GetType()==source.GetType()&&!used.Contains(candidate)){target=candidate as MonoBehaviour;break;}
                    if(!target)target=Undo.AddComponent(obj,source.GetType()) as MonoBehaviour;
                    if(!target){Debug.LogWarning("SnowPainter could not add "+source.GetType().Name,obj);continue;}
                    used.Add(target);copies.Add(source,target);
                }
                catch(System.Exception e){Debug.LogWarning("SnowPainter: "+e.Message,obj);}
            }
            foreach(var pair in copies)
            {
                try
                {
                    EditorUtility.CopySerialized(pair.Key,pair.Value);
                    var serialized=new SerializedObject(pair.Value);
                    var prop=serialized.GetIterator();
                    while(prop.Next(true))
                    {
                        if(prop.propertyType!=SerializedPropertyType.ObjectReference||prop.propertyPath=="m_Script")continue;
                        var value=prop.objectReferenceValue;
                        if(value==componentTemplate)prop.objectReferenceValue=obj;
                        else if(value==componentTemplate.transform)prop.objectReferenceValue=obj.transform;
                        else if(value is MonoBehaviour behaviour && copies.TryGetValue(behaviour,out var copy))prop.objectReferenceValue=copy;
                        else if(value is Component c && c.gameObject==componentTemplate)
                        {
                            var replacement=obj.GetComponent(c.GetType());
                            if(replacement)prop.objectReferenceValue=replacement;
                        }
                    }
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }
                catch(System.Exception e){Debug.LogWarning("SnowPainter: "+e.Message,obj);}
            }
        }
        foreach(var script in scripts)
        {
            if(!script)continue;
            var type=script.GetClass();
            if(type==null||type.IsAbstract||type.ContainsGenericParameters||!typeof(MonoBehaviour).IsAssignableFrom(type))
            {Debug.LogWarning("SnowPainter: "+script.name+" is not an attachable MonoBehaviour.",obj);continue;}
            if(obj.GetComponent(type))continue;
            try{Undo.AddComponent(obj,type);}catch(System.Exception e){Debug.LogWarning("SnowPainter: "+e.Message,obj);}
        }
    }
    void StorePreviewPart()
    {
        if (!stroke) return;
        Rebuild();
        if (mesh && mesh.vertexCount > 0)
        {
            mesh.RecalculateTangents();
            previewParts.Add(stroke);
        }
        else
        {
            DestroyImmediate(stroke);
            if (mesh) DestroyImmediate(mesh);
        }
        stroke = null;
        mesh = null;
        surface = null;
        previewDirty = false;
        field.Clear();
        samples.Clear();
        cells.Clear();
    }

    void CommitPaint()
    {
        StorePreviewPart();
        if (previewParts.Count == 0 || !WinterMeshTools.ValidScene(paintScene)) return;
        bool created = !output;
        Mesh combined = null;
        try
        {
            if (created)
            {
                output = WinterMeshTools.CreateSceneRoot(string.IsNullOrWhiteSpace(objectName) ? SnowName : objectName, paintScene);
                output.transform.position = previewParts[0].transform.position;
                output.layer = previewParts[0].layer;
                output.tag = snowTag;
                output.AddComponent<MeshFilter>();
                output.AddComponent<MeshRenderer>();
                Undo.RegisterCreatedObjectUndo(output, "Create snow");
                SetupComponents(output);
            }

            var filter = output.GetComponent<MeshFilter>();
            var renderer = output.GetComponent<MeshRenderer>();
            var worldToLocal = output.transform.worldToLocalMatrix;
            if (filter.sharedMesh) AddMeshParts(filter.sharedMesh, Matrix4x4.identity);
            foreach (var part in previewParts)
                AddMeshParts(part.GetComponent<MeshFilter>().sharedMesh, worldToLocal * part.transform.localToWorldMatrix);

            if (worldToLocal.determinant < 0)
            {
                // Preserve triangle winding and tangent handedness under mirrored parents.
                var batches = new WinterMeshTools.Batches();
                var materials = new[] { activeMaterial };
                if (filter.sharedMesh) batches.Add(filter.sharedMesh, materials, Matrix4x4.identity);
                foreach (var part in previewParts)
                    batches.Add(part.GetComponent<MeshFilter>().sharedMesh, materials, worldToLocal * part.transform.localToWorldMatrix);
                combined = batches.Build(SnowName, out _);
            }
            else
            {
                combined = new Mesh { name = SnowName, indexFormat = IndexFormat.UInt32 };
                combined.CombineMeshes(combineParts.ToArray(), true, true);
            }
            combined.uv2 = System.Array.Empty<Vector2>();

            Undo.RecordObjects(new Object[] { output, filter, renderer }, "Paint Snow");
            if (output.name == LegacySnowName) output.name = string.IsNullOrWhiteSpace(objectName) ? SnowName : objectName;
            if (!filter.sharedMesh)
            {
                WinterMeshTools.SaveMesh(combined, Folder, SnowName);
                filter.sharedMesh = combined;
            }
            else
            {
                var saved = filter.sharedMesh;
                Undo.RegisterCompleteObjectUndo(saved, "Paint Snow");
                DeferCollider(output);
                ApplyMeshGeometry(combined, saved);
                RefreshRenderer(filter, renderer);
            }

            renderer.sharedMaterial = activeMaterial;
            renderer.receiveShadows = true;
            renderer.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            var flags = GameObjectUtility.GetStaticEditorFlags(output) & ~StaticEditorFlags.ContributeGI;
            flags = staticSnow ? flags | StaticEditorFlags.BatchingStatic : flags & ~StaticEditorFlags.BatchingStatic;
            GameObjectUtility.SetStaticEditorFlags(output, flags);
            UseProbeLighting(renderer);

            if (addCollider && !output.GetComponent<MeshCollider>())
            {
                var collider = Undo.AddComponent<MeshCollider>(output);
                collider.convex = colliderTrigger;
                collider.isTrigger = colliderTrigger;
            }
            var meshCollider = output.GetComponent<MeshCollider>();
            var body = output.GetComponent<Rigidbody>();
            if (meshCollider && !meshCollider.convex && body && !body.isKinematic)
            {
                Undo.RecordObject(body, "Configure Snow Collider");
                body.isKinematic = true;
            }
            MarkChanged(output, filter.sharedMesh);
        }
        catch
        {
            if (created && output && !output.GetComponent<MeshFilter>().sharedMesh)
            {
                Undo.DestroyObjectImmediate(output);
                output = null;
            }
            throw;
        }
        finally
        {
            combineParts.Clear();
            if (combined && !AssetDatabase.Contains(combined)) DestroyImmediate(combined);
        }
    }

    static void UseProbeLighting(MeshRenderer renderer)
    {
        // A freshly painted mesh has no valid baked lightmap coordinates.
        renderer.receiveGI = ReceiveGI.LightProbes;
        renderer.lightmapIndex = -1;
        renderer.realtimeLightmapIndex = -1;
        if (!renderer.probeAnchor) renderer.probeAnchor = renderer.transform;
    }

    static void RefreshRenderer(MeshFilter filter, MeshRenderer renderer)
    {
        if (!filter || !renderer) return;
        var saved = filter.sharedMesh;
        filter.sharedMesh = null;
        filter.sharedMesh = saved;
        renderer.ResetBounds();
    }

    void ApplyMeshGeometry(Mesh source, Mesh destination)
    {
        // Submit geometry through the mesh API so Unity invalidates the renderer's vertex and index buffers.
        source.GetVertices(vertices);
        source.GetNormals(combinedNormals);
        source.GetTangents(combinedTangents);
        source.GetColors(combinedColors);
        source.GetUVs(0, uv);
        source.GetTriangles(triangles, 0);

        destination.Clear(false);
        destination.indexFormat = source.indexFormat;
        destination.SetVertices(vertices);
        destination.SetNormals(combinedNormals);
        destination.SetTangents(combinedTangents);
        destination.SetColors(combinedColors);
        destination.SetUVs(0, uv);
        destination.SetTriangles(triangles, 0, false);
        destination.bounds = source.bounds;
        destination.UploadMeshData(false);
    }

    void AddMeshParts(Mesh source, Matrix4x4 transform)
    {
        for (int submesh = 0; submesh < source.subMeshCount; submesh++)
        {
            if (source.GetIndexCount(submesh) == 0) continue;
            combineParts.Add(new CombineInstance { mesh = source, subMeshIndex = submesh, transform = transform });
        }
    }

    void QueueErase(RaycastHit hit)
    {
        Basis(hit.normal, out var x, out var y);
        var stamp = new EraseStamp { point = hit.point, normal = hit.normal, right = x, forward = y };
        float reach = Mathf.Max(radius, radius * aspect);
        var extent = Vector3.one * (reach * (shape == 0 ? 1f : 1.2f) + EraseDepth);
        var min = EraseBucket(hit.point - extent);
        var max = EraseBucket(hit.point + extent);
        for (int z = min.z; z <= max.z; z++)
        for (int yIndex = min.y; yIndex <= max.y; yIndex++)
        for (int xIndex = min.x; xIndex <= max.x; xIndex++)
        {
            var key = new Vector3Int(xIndex, yIndex, z);
            if (!eraseBuckets.TryGetValue(key, out var stamps))
                eraseBuckets.Add(key, stamps = new List<EraseStamp>());
            stamps.Add(stamp);
        }
    }

    Vector3Int EraseBucket(Vector3 point) => Vector3Int.FloorToInt(point / eraseBucketSize);

    bool InEraseStroke(Vector3 point)
    {
        if (!eraseBuckets.TryGetValue(EraseBucket(point), out var stamps)) return false;
        foreach (var stamp in stamps)
        {
            Vector3 delta = point - stamp.point;
            if (Mathf.Abs(Vector3.Dot(delta, stamp.normal)) < EraseDepth
                && BrushDistance(new Vector2(Vector3.Dot(delta, stamp.right), Vector3.Dot(delta, stamp.forward))) <= 1)
                return true;
        }
        return false;
    }

    void CommitErase()
    {
        if (!output || output.scene != paintScene || eraseBuckets.Count == 0) return;
        var saved = output.GetComponent<MeshFilter>().sharedMesh;
        if (!saved || saved.vertexCount == 0) return;
        var positions = saved.vertices;
        var indices = saved.triangles;
        var kept = new List<int>(indices.Length);
        var localToWorld = output.transform.localToWorldMatrix;
        for (int i = 0; i < indices.Length; i += 3)
        {
            Vector3 center = (positions[indices[i]] + positions[indices[i+1]] + positions[indices[i+2]]) / 3f;
            if (InEraseStroke(localToWorld.MultiplyPoint3x4(center))) continue;
            kept.Add(indices[i]); kept.Add(indices[i+1]); kept.Add(indices[i+2]);
        }
        if (kept.Count == indices.Length) return;

        var remap = new int[positions.Length];
        for (int i = 0; i < remap.Length; i++) remap[i] = -1;
        var used = new List<int>();
        for (int i = 0; i < kept.Count; i++)
        {
            int old = kept[i];
            if (remap[old] < 0)
            {
                remap[old] = used.Count;
                used.Add(old);
            }
            kept[i] = remap[old];
        }
        var keptVertices = Compact(positions, used);
        var keptNormals = Compact(saved.normals, used);
        var keptTangents = Compact(saved.tangents, used);
        var keptUV = Compact(saved.uv, used);
        var keptLightmapUV = Compact(saved.uv2, used);
        var keptColors = Compact(saved.colors32, used);
        Undo.RegisterCompleteObjectUndo(saved, "Erase Snow");
        DeferCollider(output);
        saved.Clear();
        saved.vertices = keptVertices;
        saved.normals = keptNormals;
        saved.tangents = keptTangents;
        saved.uv = keptUV;
        saved.uv2 = keptLightmapUV;
        saved.colors32 = keptColors;
        saved.SetTriangles(kept, 0);
        MarkChanged(output, saved);
    }

    static T[] Compact<T>(T[] source, List<int> used)
    {
        if (source.Length == 0) return source;
        var result = new T[used.Count];
        for (int i = 0; i < used.Count; i++) result[i] = source[used[i]];
        return result;
    }

    void DeferCollider(GameObject root)
    {
        var collider = root.GetComponent<MeshCollider>();
        if (!collider) return;
        // A collider linked to a changing mesh can be recooked by Unity.
        pendingColliders.Add(root);
        if (collider.sharedMesh) collider.sharedMesh = null;
    }

    void MarkChanged(GameObject root, Mesh saved)
    {
        EditorUtility.SetDirty(saved);
        QueueSave(saved);
        editedOutputs[saved] = root;
        if (root.GetComponent<MeshCollider>()) pendingColliders.Add(root);
        EditorSceneManager.MarkSceneDirty(root.scene);
    }

    void Flush()
    {
        foreach (var root in pendingColliders)
        {
            if (!root) continue;
            var collider = root.GetComponent<MeshCollider>();
            if (!collider) continue;
            var saved = root.GetComponent<MeshFilter>().sharedMesh;
            collider.sharedMesh = null;
            if (saved && saved.vertexCount > 0) collider.sharedMesh = saved;
            EditorUtility.SetDirty(collider);
        }
        pendingColliders.Clear();
        SavePendingMeshes();
    }

    void QueueSave(Mesh saved)
    {
        pendingAssets.Add(saved);
        nextSave = EditorApplication.timeSinceStartup + SaveDelay;
    }

    void SavePendingMeshes()
    {
        foreach (var saved in pendingAssets)
        {
            if (!saved) continue;
            string path = AssetDatabase.GetAssetPath(saved);
            if (string.IsNullOrEmpty(path)) continue;
            string assetName = System.IO.Path.GetFileNameWithoutExtension(path);
            if (saved.name != assetName)
            {
                saved.name = assetName;
                EditorUtility.SetDirty(saved);
            }
            AssetDatabase.SaveAssetIfDirty(saved);
        }
        pendingAssets.Clear();
    }

    void GenerateLightmapUVs()
    {
        if (!output) return;
        var saved = output.GetComponent<MeshFilter>().sharedMesh;
        if (!saved || saved.vertexCount == 0) return;
        Undo.RegisterCompleteObjectUndo(saved, "Generate Snow Lightmap UVs");
        WinterMeshTools.TryLightmapUV(saved);
        if (saved.uv2.Length == saved.vertexCount)
        {
            var renderer = output.GetComponent<MeshRenderer>();
            Undo.RecordObjects(new Object[] { output, renderer }, "Enable Snow Lightmapping");
            GameObjectUtility.SetStaticEditorFlags(output, GameObjectUtility.GetStaticEditorFlags(output) | StaticEditorFlags.ContributeGI);
            renderer.receiveGI = ReceiveGI.Lightmaps;
        }
        MarkChanged(output, saved);
        Flush();
    }

    void Finish()
    {
        if (!dragging) return;
        try
        {
            ProcessPendingStamps(double.PositiveInfinity);
            if (erasing) CommitErase();
            else CommitPaint();
        }
        catch (System.Exception ex)
        {
            Debug.LogException(ex);
            ShowNotification(new GUIContent("Snow edit failed. See Console."));
        }
        finally
        {
            if (stroke) previewParts.Add(stroke);
            foreach (var part in previewParts)
            {
                if (!part) continue;
                var previewMesh = part.GetComponent<MeshFilter>().sharedMesh;
                DestroyImmediate(part);
                if (previewMesh) DestroyImmediate(previewMesh);
            }
            previewParts.Clear();
            pendingStamps.Clear();
            strokeSurfaces.Clear();
            eraseBuckets.Clear();
            field.Clear();
            samples.Clear();
            cells.Clear();
            stroke = null;
            mesh = null;
            surface = null;
            previewDirty = false;
            nextPreview = 0;
            if (GUIUtility.hotControl == control) GUIUtility.hotControl = 0;
            dragging = false;
            releasePending = false;
            hasLast = false;
            paintScene = default;
            Undo.CollapseUndoOperations(undoGroup);
            Refresh();
        }
    }
}
