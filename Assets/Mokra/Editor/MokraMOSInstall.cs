using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
namespace Mokra {
    [InitializeOnLoad]public static class MokraMOSInstall {
        static MokraMOSInstall(){EditorApplication.update+=Poll;}
        static void Poll(){if(EditorApplication.isCompiling||EditorApplication.isPlayingOrWillChangePlaymode||!File.Exists("Logs/MokraMOS.request"))return;File.Delete("Logs/MokraMOS.request");try{Install();MokraComputerChecks.Run();File.WriteAllText("Logs/MokraMOS.result","M.O.S installed and verified");}catch(Exception e){File.WriteAllText("Logs/MokraMOS.error",e.ToString());Debug.LogException(e);}}
        [MenuItem("Mokra/Computer/Install M.O.S and wall board")]
        public static void Install(){
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();if(scene.path!="Assets/Mokra/Generated/Main.unity")throw new InvalidOperationException("Open the Main map first.");
            var screen=scene.GetRootGameObjects().Single(g=>g.name=="Mokra Spawn Screen").GetComponent<MokraWardrobe>();Undo.RecordObject(screen,"Set M.O.S room start");screen.startScreen=MokraOS.Screen.Rooms;
            var desk=scene.GetRootGameObjects().Single(g=>g.name=="Cube (4)").GetComponent<Renderer>();
            var old=scene.GetRootGameObjects().FirstOrDefault(g=>g.name=="M.O.S wall player board");if(old)Undo.DestroyObjectImmediate(old);
            var go=new GameObject("M.O.S wall player board",typeof(RectTransform),typeof(Canvas));Undo.RegisterCreatedObjectUndo(go,"Add wall board");
            var rect=(RectTransform)go.transform;rect.sizeDelta=new Vector2(1200,900);rect.localScale=Vector3.one*.00075f;
            var origin=new Vector3(desk.bounds.center.x+.90f,desk.bounds.max.y+.65f,desk.bounds.center.z-.3f);
            if(Physics.Raycast(origin,Vector3.forward,out var hit,3,1,QueryTriggerInteraction.Ignore))rect.SetPositionAndRotation(hit.point+hit.normal*.025f,Quaternion.LookRotation(-hit.normal));else rect.SetPositionAndRotation(new Vector3(origin.x,origin.y,desk.bounds.center.z+.57f),Quaternion.identity);
            go.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;
            var board=go.AddComponent<MokraWallBoard>();board.services=screen.services;board.account=screen.Account;board.player=screen.player;board.view=screen.viewCamera;
            board.Refresh();go.layer=5;EditorSceneManager.MarkSceneDirty(scene);AssetDatabase.SaveAssets();Selection.activeGameObject=go;if(SceneView.lastActiveSceneView)SceneView.lastActiveSceneView.LookAtDirect(screen.transform.position+new Vector3(.40f,.55f,0),Quaternion.Euler(8,0,0),1.05f);
        }
    }
}
