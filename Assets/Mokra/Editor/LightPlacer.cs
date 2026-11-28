using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Mokra {
    public class LightPlacer : EditorWindow {
        GameObject prefab, area;
        Transform parent;
        bool paint, align=true, snap=true, ceiling=true, randomYaw;
        float spacing=4, offset=.04f, step=.25f, height=2.7f, yaw;
        Vector3 rotation;
        readonly List<Vector3> positions=new List<Vector3>();
        readonly List<Vector3> normals=new List<Vector3>();
        Vector2 scroll;
        bool Valid => prefab && PrefabUtility.IsPartOfPrefabAsset(prefab) && prefab.GetComponentInChildren<Light>(true);
        [MenuItem("Mokra/Tools/Light Placer")]
        static void Open(){GetWindow<LightPlacer>("Light Placer");}
        void OnEnable(){SceneView.duringSceneGui+=SceneGUI;}
        void OnDisable(){SceneView.duringSceneGui-=SceneGUI;SceneView.RepaintAll();}
        void OnGUI(){
            scroll=EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField("MOKRA / LIGHT STUDIO",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Assign a prefab with a Light component. Paint fixtures in Scene view or generate an automatic layout.",MessageType.Info);
            EditorGUI.BeginChangeCheck();
            prefab=(GameObject)EditorGUILayout.ObjectField("Light prefab",prefab,typeof(GameObject),false);
            if(GUILayout.Button("Create default fixture prefab")){prefab=CreateFixture();positions.Clear();normals.Clear();}
            parent=(Transform)EditorGUILayout.ObjectField("Parent",parent,typeof(Transform),true);
            align=EditorGUILayout.Toggle("Align to surface",align);
            rotation=EditorGUILayout.Vector3Field("Rotation offset",rotation);
            offset=EditorGUILayout.FloatField("Surface offset",offset);
            yaw=EditorGUILayout.Slider("Yaw",yaw,-180,180);
            randomYaw=EditorGUILayout.Toggle("Random yaw",randomYaw);
            snap=EditorGUILayout.Toggle("Grid snap",snap);
            if(snap)step=Mathf.Max(.01f,EditorGUILayout.FloatField("Grid size",step));
            using(new EditorGUI.DisabledScope(!Valid || EditorApplication.isPlaying)){
                if(GUILayout.Button(paint?"Stop placing (Esc)":"Start placing",GUILayout.Height(32))){paint=!paint;SceneView.RepaintAll();}
            }
            if(paint)EditorGUILayout.HelpBox("Click a collider surface. Alt + mouse to orbit. Esc stops placement.",MessageType.None);
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Automatic placement",EditorStyles.boldLabel);
            area=(GameObject)EditorGUILayout.ObjectField("Room / floor",area,typeof(GameObject),true);
            if(GUILayout.Button("Use selected room")){area=Selection.activeGameObject;positions.Clear();normals.Clear();}
            spacing=Mathf.Max(.5f,EditorGUILayout.FloatField("Spacing",spacing));
            ceiling=EditorGUILayout.Toggle("Find ceilings",ceiling);
            if(!ceiling)height=EditorGUILayout.FloatField("Height above room base",height);
            if(EditorGUI.EndChangeCheck()){positions.Clear();normals.Clear();SceneView.RepaintAll();}
            using(new EditorGUI.DisabledScope(!Valid || !area || EditorApplication.isPlaying)){
                if(GUILayout.Button("Preview layout"))Preview();
                EditorGUILayout.LabelField("Fixture count",positions.Count.ToString());
                using(new EditorGUI.DisabledScope(positions.Count==0)){
                    if(GUILayout.Button("Place all preview lights",GUILayout.Height(30)))PlaceAll();
                }
            }
            if(GUILayout.Button("Clear preview")){positions.Clear();normals.Clear();SceneView.RepaintAll();}
            if(!Valid)EditorGUILayout.HelpBox("Select a prefab containing a Light.",MessageType.Warning);
            EditorGUILayout.EndScrollView();
        }
        void SceneGUI(SceneView view){
            if(EditorApplication.isPlaying)return;
            Event e=Event.current;
            Handles.color=new Color(.35f,.9f,1,.85f);
            for(int i=0;i<positions.Count;i++)Handles.DrawWireDisc(positions[i],normals[i],.25f);
            if(!paint || !Valid)return;
            if(e.type==EventType.KeyDown && e.keyCode==KeyCode.Escape){paint=false;e.Use();Repaint();return;}
            if(e.type==EventType.Layout&&!e.alt)HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));
            if(e.alt||e.button==1||e.button==2)return;
            if(Physics.Raycast(HandleUtility.GUIPointToWorldRay(e.mousePosition),out RaycastHit hit,1000,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)){
                Vector3 p=hit.point;
                if(snap){
                    Vector3 s=new Vector3(Mathf.Round(p.x/step)*step,Mathf.Round(p.y/step)*step,Mathf.Round(p.z/step)*step);
                    p=s-Vector3.Dot(s-p,hit.normal)*hit.normal;
                }
                p+=hit.normal*offset;
                Handles.DrawWireDisc(p,hit.normal,.25f);
                Handles.DrawLine(p,p+hit.normal*.4f);
                if(e.type==EventType.MouseDown&&e.button==0){Place(p,hit.normal);e.Use();}
            }
            if(e.type==EventType.MouseMove)view.Repaint();
        }
        void Preview(){
            positions.Clear();normals.Clear();
            Bounds b=new Bounds();bool found=false;
            foreach(var r in area.GetComponentsInChildren<Renderer>()){if(!found){b=r.bounds;found=true;}else b.Encapsulate(r.bounds);}
            foreach(var c in area.GetComponentsInChildren<Collider>()){if(!found){b=c.bounds;found=true;}else b.Encapsulate(c.bounds);}
            if(!found){ShowNotification(new GUIContent("Room needs a renderer or collider"));return;}
            int nx=Mathf.Clamp(Mathf.FloorToInt(b.size.x/spacing),1,30),nz=Mathf.Clamp(Mathf.FloorToInt(b.size.z/spacing),1,30);
            for(int x=0;x<nx;x++)for(int z=0;z<nz;z++){
                Vector3 p=new Vector3(Mathf.Lerp(b.min.x,b.max.x,(x+.5f)/nx),b.min.y+height,Mathf.Lerp(b.min.z,b.max.z,(z+.5f)/nz));
                Vector3 n=Vector3.down;
                if(ceiling){
                    Vector3 start=new Vector3(p.x,b.min.y+.12f,p.z);
                    var hits=Physics.RaycastAll(start,Vector3.up,Mathf.Max(5,b.size.y+1),Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                    System.Array.Sort(hits,(a,c)=>a.distance.CompareTo(c.distance));
                    bool ok=false;
                    foreach(var hit in hits)if(Vector3.Dot(hit.normal,Vector3.down)>.6f){p=hit.point;n=hit.normal;ok=true;break;}
                    if(!ok)continue;
                }
                positions.Add(p+n*offset);normals.Add(n);
            }
            if(positions.Count==0)ShowNotification(new GUIContent("No ceiling hits. Check colliders or use fixed height."));
            SceneView.RepaintAll();Repaint();
        }
        void Place(Vector3 p,Vector3 n){
            var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,EditorSceneManager.GetActiveScene());
            Undo.RegisterCreatedObjectUndo(go,"Place light");
            if(parent)Undo.SetTransformParent(go.transform,parent,"Parent light");
            Quaternion q=align?Quaternion.FromToRotation(Vector3.up,n):Quaternion.identity;
            go.transform.SetPositionAndRotation(p,q*Quaternion.Euler(rotation)*Quaternion.AngleAxis(yaw+(randomYaw?Random.Range(0f,360f):0),Vector3.up));
            PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
            EditorSceneManager.MarkSceneDirty(go.scene);
        }
        void PlaceAll(){
            Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Place automatic lights");
            for(int i=0;i<positions.Count;i++)Place(positions[i],normals[i]);
            Undo.CollapseUndoOperations(group);positions.Clear();normals.Clear();SceneView.RepaintAll();
        }
        static GameObject CreateFixture(){
            const string dir="Assets/Mokra/Generated";
            if(!AssetDatabase.IsValidFolder(dir))AssetDatabase.CreateFolder("Assets/Mokra","Generated");
            var root=new GameObject("Mokra Light");
            var mesh=GameObject.CreatePrimitive(PrimitiveType.Cylinder);mesh.name="Fixture";mesh.transform.SetParent(root.transform,false);mesh.transform.localPosition=new Vector3(0,.05f,0);mesh.transform.localScale=new Vector3(.24f,.05f,.24f);
            DestroyImmediate(mesh.GetComponent<Collider>());
            var bulb=new GameObject("Bulb");bulb.transform.SetParent(root.transform,false);bulb.transform.localPosition=new Vector3(0,.15f,0);
            var lamp=bulb.AddComponent<Light>();lamp.type=LightType.Point;lamp.range=7;lamp.intensity=1.6f;lamp.color=new Color(.78f,.88f,1);lamp.shadows=LightShadows.None;
            var asset=PrefabUtility.SaveAsPrefabAsset(root,AssetDatabase.GenerateUniqueAssetPath(dir+"/CeilingLight.prefab"));DestroyImmediate(root);AssetDatabase.SaveAssets();return asset;
        }
    }
}