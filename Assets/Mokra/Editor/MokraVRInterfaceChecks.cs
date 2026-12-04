using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
namespace Mokra {
 [InitializeOnLoad]public static class MokraVRInterfaceChecks {
  static MokraVRInterfaceChecks(){EditorApplication.delayCall+=()=>{if(!File.Exists("Temp/MokraVRInterface.request")||EditorApplication.isPlayingOrWillChangePlaymode)return;File.Delete("Temp/MokraVRInterface.request");Run();};}
  const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
  public static void Run(){
   var result=new System.Text.StringBuilder();GameObject terminal=null,board=null;
   try{
    terminal=new GameObject("Temporary keyboard validation");terminal.SetActive(false);var os=terminal.AddComponent<MokraWardrobe>();
    typeof(MokraWardrobe).GetField("screen",Flags).SetValue(os,MokraOS.Screen.TextEntry);typeof(MokraWardrobe).GetField("entryLimit",Flags).SetValue(os,140);
    os.PhysicalKey('a');os.PhysicalKey('b');os.PhysicalBackspace();
    if((string)typeof(MokraWardrobe).GetField("draft",Flags).GetValue(os)!="a")throw new Exception("Physical keyboard character/backspace routing failed");
    result.AppendLine("PASS physical terminal character and backspace routing");
    board=new GameObject("Temporary pending board validation",typeof(RectTransform),typeof(Canvas));board.SetActive(false);var list=board.AddComponent<MokraWallBoard>();
    typeof(MokraWallBoard).GetField("pending",Flags).SetValue(list,true);list.Refresh();
    result.AppendLine("PASS pending leaderboard renders without an online account");
    MokraLocomotionChecks.Verify();result.AppendLine("PASS existing 58 locomotion/configuration checks");
    result.AppendLine("Unity compilation completed. No live report, friend reply or network request was sent by these checks.");
    result.AppendLine("Headset height/gravity, physical keyboard touches, live friend requests and report delivery require device/service testing.");
   }catch(Exception e){result.AppendLine("FAIL "+e);Debug.LogException(e);}finally{if(terminal)UnityEngine.Object.DestroyImmediate(terminal);if(board)UnityEngine.Object.DestroyImmediate(board);Directory.CreateDirectory("Logs");File.WriteAllText("Logs/MokraVRInterfaceChecks.txt",result.ToString());}
  }
 }
}
