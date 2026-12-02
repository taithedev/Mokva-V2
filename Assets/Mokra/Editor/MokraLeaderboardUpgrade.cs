using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

namespace Mokra {
 public static class MokraLeaderboardUpgrade {
  const string Placement="Logs/LeaderboardBackup/Placement.json";
  const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
  [Serializable]class Layout{public Vector3 position,scale;public Quaternion rotation;}
  static object Call(object o,string method,params object[] args)=>o.GetType().GetMethod(method,Private).Invoke(o,args);
  static object Get(object o,string name)=>o.GetType().GetField(name,Private).GetValue(o);
  static void Set(object o,string name,object value)=>o.GetType().GetField(name,Private).SetValue(o,value);
  [MenuItem("Mokra/Computer/Set confirmed PlayFab title")]
  public static void SetTitle(){
   if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play Mode first.");
   var config=MokraData.Current;Undo.RecordObject(config,"Set confirmed PlayFab title");config.playFabTitleId="183FAE";EditorUtility.SetDirty(config);
   var shared=AssetDatabase.LoadAssetAtPath<PlayFabSharedSettings>("Assets/PlayFabSDK/Shared/Public/Resources/PlayFabSharedSettings.asset");
   if(shared){Undo.RecordObject(shared,"Set confirmed PlayFab title");shared.TitleId="183FAE";EditorUtility.SetDirty(shared);}
   AssetDatabase.SaveAssets();Debug.Log("Confirmed PlayFab Title ID 183FAE saved to MokraData and PlayFab SDK settings.");
  }
  [MenuItem("Mokra/Computer/Upgrade wall leaderboard")]
  public static void Upgrade(){
   if(EditorApplication.isPlaying||Lightmapping.isRunning)throw new InvalidOperationException("Wait for Play Mode or baking to finish.");
   var scene=SceneManager.GetActiveScene();var board=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<MokraWallBoard>(true)).Single();
   var screen=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<MokraWardrobe>(true)).First(s=>!s.portable);
   Directory.CreateDirectory("Logs/LeaderboardBackup");
   var before=File.Exists(Placement)?JsonUtility.FromJson<Layout>(File.ReadAllText(Placement)):new Layout{position=board.transform.position,scale=board.transform.localScale,rotation=board.transform.rotation};
   if(!File.Exists(Placement))File.WriteAllText(Placement,JsonUtility.ToJson(before,true));
   Undo.RecordObject(board.transform,"Enlarge and move leaderboard right");Undo.RecordObject(board,"Repair board references");
   var desired=before.position+(before.rotation*Vector3.right)*1.9f+Vector3.up*.22f;
   var forward=before.rotation*Vector3.forward;
   if(Physics.Raycast(desired-forward*.6f,forward,out var hit,2,1,QueryTriggerInteraction.Ignore))desired=hit.point+hit.normal*.035f;
   board.transform.SetPositionAndRotation(desired,before.rotation);board.transform.localScale=before.scale*2;
   board.services=screen.services;board.account=screen.Account;board.player=screen.player;board.view=screen.viewCamera;
   var canvas=board.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;canvas.worldCamera=screen.viewCamera;
   board.Refresh();EditorUtility.SetDirty(board);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
   Verify();Selection.activeGameObject=board.gameObject;
   if(SceneView.lastActiveSceneView){var rotation=Quaternion.LookRotation(board.transform.forward,Vector3.up);SceneView.lastActiveSceneView.LookAtDirect(board.transform.position,rotation,2.7f);}
   File.WriteAllText("Logs/LeaderboardPlacement.txt","Board doubled in width and height; moved 1.9m right.\nBefore: "+before.position+" / "+before.scale+"\nAfter: "+board.transform.position+" / "+board.transform.localScale+"\nExisting black/white M.O.S style, physical interaction, map lights and bake preserved.");
   Debug.Log("M.O.S leaderboard enlarged, moved right, saved and verified.");
  }
  [MenuItem("Mokra/Computer/Verify wall leaderboard")]
  public static void Verify(){
   int checks=0;void Require(bool value,string message){if(!value)throw new InvalidOperationException(message);checks++;}
   var board=SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<MokraWallBoard>(true)).Single();
   Require(board.services&&board.account&&board.player&&board.view,"Board references missing");
   var copy=UnityEngine.Object.Instantiate(board.gameObject);copy.name="Temporary leaderboard checks";copy.hideFlags=HideFlags.HideAndDontSave;copy.SetActive(false);
   var preview=EditorSceneManager.NewPreviewScene();SceneManager.MoveGameObjectToScene(copy,preview);
   try{
    var test=copy.GetComponent<MokraWallBoard>();Call(test,"Awake");test.Refresh();
    int elements=copy.GetComponentsInChildren<Transform>(true).Length;
    for(int i=0;i<10;i++)test.Refresh();
    Require(elements==copy.GetComponentsInChildren<Transform>(true).Length,"Refresh duplicates UI elements");
    Set(test,"ui",null);test.Refresh();Require(elements==copy.GetComponentsInChildren<Transform>(true).Length,"Domain reload duplicates UI elements");
    Call(test,"Tab",true);
    var rows=new JArray(Enumerable.Range(1,5).Select(i=>new JObject{["Id"]="ABC"+i,["Name"]=i==1?"Very long player name with extra text":i==2?"<b>Player</b>":"Player "+i,["Level"]=i*12,["RGB"]=0x593}));
    Call(test,"Accept",new JObject{["Success"]=true,["Total"]=12,["Players"]=rows},null);test.Refresh();
    Require(!(bool)Get(test,"busy")&&(int)Get(test,"total")==12,"Valid response not accepted");
    var labels=copy.GetComponentsInChildren<TextMeshProUGUI>(true);
    Require(labels.Any(t=>t.gameObject.activeSelf&&t.text=="60"),"Server level not displayed");
    Require(labels.Where(t=>t.gameObject.activeSelf).All(t=>!t.richText),"Player names must not enable rich text");
    foreach(var text in labels.Where(t=>t.gameObject.activeSelf)){text.ForceMeshUpdate(true);Require(text.rectTransform.rect.width>0&&text.rectTransform.rect.height>0,"Invalid text bounds");}
    Call(test,"ChangePage",1);Require((int)Get(test,"page")==1,"Next page failed");
    Call(test,"Accept",new JObject{["Success"]=true,["Total"]=1,["Players"]=new JArray()},null);Require((int)Get(test,"page")==0,"Shrinking friend list strands the page");
    Call(test,"Accept",null,"Network failure");Require(!(bool)Get(test,"busy")&&(int)Get(test,"failures")>0,"Network failure leaves loading stuck");
    int prior=(int)Get(test,"generation");test.RequestRefresh();Require((int)Get(test,"generation")>prior&&!(bool)Get(test,"busy"),"Refresh does not invalidate old requests");
    Call(test,"Accept",new JObject{["Success"]=true,["Total"]=10},null);Require((int)Get(test,"failures")>0,"Malformed server reply not rejected");
    Call(test,"Tab",false);test.Refresh();var panel=Get(test,"ui");
    var content=copy.transform.Find("Board content");
    var button=content.TransformPoint(new Vector3(880-600,450-154,0));
    int hit=(int)panel.GetType().GetMethod("Touch").Invoke(panel,new object[]{button});Require(hit>=0,"Physical touch misses Friends button");
    panel.GetType().GetMethod("Press").Invoke(panel,new object[]{hit});Require((bool)Get(test,"friends"),"Friends button does not switch tabs");
    test.Refresh();Capture(test,preview);
   }finally{UnityEngine.Object.DestroyImmediate(copy);EditorSceneManager.ClosePreviewScene(preview);}
   File.WriteAllText("Logs/LeaderboardChecks.txt",checks+" checks passed: response validation, server levels, paging, shrinking lists, refresh/retry, malformed data, literal player names, UI pooling, domain reload, physical touch and tabs.\nLive backend verification is separate.");
   Debug.Log("Leaderboard: "+checks+" checks passed.");
  }
  static void Capture(MokraWallBoard board,Scene preview){
   board.gameObject.SetActive(true);var canvas=board.GetComponent<Canvas>();canvas.enabled=true;
   var go=new GameObject("Leaderboard verification camera");SceneManager.MoveGameObjectToScene(go,preview);var camera=go.AddComponent<Camera>();camera.scene=preview;
   camera.transform.SetPositionAndRotation(board.transform.position-board.transform.forward*4,board.transform.rotation);camera.orthographic=true;camera.orthographicSize=.78f;
   camera.nearClipPlane=.01f;camera.farClipPlane=10;camera.cullingMask=1<<5;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.07f,.07f,.075f);
   var rt=new RenderTexture(1600,1200,24);rt.Create();var image=new Texture2D(1600,1200,TextureFormat.RGB24,false);var old=RenderTexture.active;
   try{camera.targetTexture=rt;Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,1600,1200),0,0);image.Apply();File.WriteAllBytes("Logs/LeaderboardPreview.png",image.EncodeToPNG());}
   finally{RenderTexture.active=old;camera.targetTexture=null;rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(image);UnityEngine.Object.DestroyImmediate(go);}
  }
 }
}
