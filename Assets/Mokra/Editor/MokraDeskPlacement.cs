using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor.SceneManagement;
using Newtonsoft.Json;

namespace Mokra {
    [InitializeOnLoad]
    public static class MokraDeskPlacement {
        static MokraDeskPlacement(){EditorApplication.delayCall+=Inspect;EditorApplication.update+=Poll;}
        static void Poll(){if(!File.Exists("Logs/MokraPlaceDesk.request")||EditorApplication.isCompiling||EditorApplication.isPlayingOrWillChangePlaymode)return;File.Delete("Logs/MokraPlaceDesk.request");try{Place();}catch(Exception e){File.WriteAllText("Logs/MokraDeskPlacement.error",e.ToString());}}
        [MenuItem("Mokra/Computer/Place on current desk")]
        public static void Place(){
            var scene=SceneManager.GetActiveScene();
            if(scene.path!="Assets/Mokra/Generated/Main.unity")throw new InvalidOperationException("Placement requires the currently selected Main map.");
            var desk=scene.GetRootGameObjects().Single(g=>g.name=="Cube (4)").GetComponent<Renderer>();
            var screen=scene.GetRootGameObjects().Single(g=>g.name=="Mokra Spawn Screen").GetComponent<MokraWardrobe>();
            var root=screen.transform.Find("Compact industrial computer");
            if(!desk||!screen||!root||!screen.canvas||!root.GetComponentInChildren<MokraTerminalKeyboard>(true))throw new InvalidOperationException("Desk or terminal bindings missing.");
            Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Place black computer on map desk");
            Undo.RecordObject(screen.transform,"Position computer");Undo.RecordObject(screen.gameObject,"Enable computer");Undo.RecordObject(root.gameObject,"Enable computer hardware");
            screen.gameObject.SetActive(true);root.gameObject.SetActive(true);
            screen.transform.SetPositionAndRotation(new Vector3(desk.bounds.center.x,desk.bounds.max.y+.20f,desk.bounds.center.z+.08f),Quaternion.identity);
            foreach(Transform child in root){
                if(child.name=="Desk"||child.name=="Steel support"||child.name=="Cable run"){
                    Undo.RecordObject(child.gameObject,"Hide built-in desk");child.gameObject.SetActive(false);
                }else if(child.name=="16.8 inch CRT"||child.name=="Mechanical keyboard"||child.name=="CRT base"||child.name=="Keyboard case"){
                    Undo.RecordObject(child.gameObject,"Enable computer part");child.gameObject.SetActive(true);
                }
            }
            Physics.SyncTransforms();Undo.CollapseUndoOperations(group);
            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject=screen.gameObject;
            Inspect();
            File.WriteAllText("Logs/MokraDeskPlacement.result","Placed in "+scene.path+" at "+screen.transform.position.ToString("F4")+"; tabletop "+desk.bounds.max.y+"; physical keys "+root.GetComponentInChildren<MokraTerminalKeyboard>(true).keys.Length+"; scene remains open with prior edits preserved.");
            SceneView.RepaintAll();
        }
        static string PathOf(Transform t)=>t.parent?PathOf(t.parent)+"/"+t.name:t.name;
        [MenuItem("Mokra/Computer/Inspect current desk")]
        public static void Inspect(){
            var scene=SceneManager.GetActiveScene();
            Directory.CreateDirectory("Logs");
            var renderers=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Renderer>(true));
            File.WriteAllText("Logs/MokraCurrentDesk.json",JsonConvert.SerializeObject(new {
                scene=scene.path,dirty=scene.isDirty,
                camera=SceneView.lastActiveSceneView?SceneView.lastActiveSceneView.camera.transform.position.ToString("F4"):"none",
                objects=renderers.Where(r=>r.name.IndexOf("desk",StringComparison.OrdinalIgnoreCase)>=0||r.name=="Cube (4)"||r.name=="Map").Select(r=>new{path=PathOf(r.transform),active=r.gameObject.activeInHierarchy,position=r.transform.position.ToString("F4"),rotation=r.transform.eulerAngles.ToString("F4"),center=r.bounds.center.ToString("F4"),size=r.bounds.size.ToString("F4")}),
                screens=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<MokraWardrobe>(true)).Select(s=>new{path=PathOf(s.transform),s.portable,position=s.transform.position.ToString("F4"),rotation=s.transform.eulerAngles.ToString("F4"),scale=s.transform.lossyScale.ToString("F4")})
            },Formatting.Indented,new JsonSerializerSettings{ReferenceLoopHandling=ReferenceLoopHandling.Ignore}));
        }
    }
}
