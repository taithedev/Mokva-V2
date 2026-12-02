using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace Mokra {
 [InitializeOnLoad] public static class MokraLeaderboardLiveChecks {
  static bool running,startedPlay,requested;static double deadline;static int completed;static string failure;
  static MokraLeaderboardLiveChecks(){EditorApplication.update+=Tick;}
  [MenuItem("Mokra/Computer/Check live leaderboard data")]
  public static void Run(){
   if(running)return;
   startedPlay=!EditorApplication.isPlaying;running=true;requested=false;completed=0;failure=null;deadline=EditorApplication.timeSinceStartup+100;
   if(startedPlay){UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();SessionState.SetBool("MokraLeaderboardLiveStart",true);EditorApplication.isPlaying=true;}
  }
  static void Tick(){
   if(SessionState.GetBool("MokraLeaderboardLiveStart",false)&&EditorApplication.isPlaying&&!running){SessionState.SetBool("MokraLeaderboardLiveStart",false);running=true;startedPlay=true;requested=false;completed=0;failure=null;deadline=EditorApplication.timeSinceStartup+80;}
   if(!running)return;
   if(EditorApplication.timeSinceStartup>deadline){Finish("Live check timed out waiting for account / server response.");return;}
   if(!EditorApplication.isPlaying||EditorApplication.isCompiling)return;
   var board=UnityEngine.Object.FindObjectOfType<MokraWallBoard>();
   if(!board||!board.account){Finish("Live board or account reference is missing.");return;}
   if(!board.account.IsReady){
    File.WriteAllText("Logs/LeaderboardAccountState.txt",board.account.State+" / "+board.account.Status+" / enabled="+board.account.isActiveAndEnabled);
    if(!board.account.isActiveAndEnabled||board.account.State==MokraPlayFab.AccountState.Failed||board.account.State==MokraPlayFab.AccountState.Banned)Finish("Live data unavailable: "+board.account.Status);
    return;
   }
   if(requested)return;requested=true;
   foreach(var page in new[]{"Lobby","Friends"}){
    string name=page;
    board.account.Cloud("GetMOSBoard",new JObject{["Page"]=name,["Offset"]=0,["Players"]=new JArray(board.account.PlayFabId)},(result,error)=>{
     if(!running)return;
     if(error!=null||result?["Players"] is not JArray rows||result["Total"]?.Type!=JTokenType.Integer)failure=name+": "+(error??"Invalid board response");
     else if(name=="Lobby"&&(rows.Count!=1||rows[0]["Level"]?.Type!=JTokenType.Integer))failure="Lobby response is missing the authenticated player's server level.";
     completed++;if(completed==2)Finish(failure??"PASS live GetMOSBoard Lobby and Friends responses; authenticated player level returned by the server. No player or account data was modified.");
    });
   }
  }
  static void Finish(string message){running=false;SessionState.SetBool("MokraLeaderboardLiveStart",false);Directory.CreateDirectory("Logs");File.WriteAllText("Logs/LeaderboardLiveChecks.txt",message);Debug.Log(message);if(startedPlay&&EditorApplication.isPlaying)EditorApplication.isPlaying=false;}
 }
}
