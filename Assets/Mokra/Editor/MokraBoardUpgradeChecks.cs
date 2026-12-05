using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
namespace Mokra {
 [InitializeOnLoad]public static class MokraBoardUpgradeChecks {
  static MokraBoardUpgradeChecks(){EditorApplication.delayCall+=()=>{if(!File.Exists("Temp/MokraBoardUpgrade.request")||EditorApplication.isPlayingOrWillChangePlaymode)return;File.Delete("Temp/MokraBoardUpgrade.request");Run();};}
  static void Run(){var report=new System.Text.StringBuilder();GameObject obj=null;try{
   obj=new GameObject("Temporary board pages validation",typeof(RectTransform),typeof(Canvas));obj.SetActive(false);var board=obj.AddComponent<MokraWallBoard>();
   board.Refresh();
   var labels=obj.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true);
   foreach(string tab in new[]{"LOBBY","FRIENDS","PENDING"})
    if(!Array.Exists(labels,l=>l.gameObject.activeSelf&&l.text==tab))throw new Exception("Missing player board tab "+tab);
   foreach(string tab in new[]{"NEWS","VR HELP","STAFF"})
    if(Array.Exists(labels,l=>l.gameObject.activeSelf&&l.text==tab))throw new Exception("Unexpected player board tab "+tab);
   report.AppendLine("PASS player board is limited to Lobby, Friends and Pending");
   var wardrobe=obj.AddComponent<MokraWardrobe>();
   wardrobe.OpenScreen(MokraOS.Screen.Staff);
   if(!Equals(typeof(MokraWardrobe).GetField("screen",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(wardrobe),MokraOS.Screen.Rooms))
    throw new Exception("Unverified staff access accepted");
   report.AppendLine("PASS unverified/unknown staff shortcuts rejected");
   MokraLocomotionChecks.Verify();report.AppendLine("PASS existing locomotion configuration/physics checks");
   report.AppendLine("Compilation succeeded. Headset behavior, staff permissions and network operations require device/service testing. No APK generated.");
  }catch(Exception e){report.AppendLine("FAIL "+e);Debug.LogException(e);}finally{if(obj)UnityEngine.Object.DestroyImmediate(obj);Directory.CreateDirectory("Logs");File.WriteAllText("Logs/MokraBoardUpgradeChecks.txt",report.ToString());}}
 }
}
