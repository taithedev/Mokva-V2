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
   var flags=BindingFlags.Instance|BindingFlags.NonPublic;
   for(int page=1;page<=3;page++){
    typeof(MokraWallBoard).GetField("extraPage",flags).SetValue(board,page);
    typeof(MokraWallBoard).GetField("extraIndex",flags).SetValue(board,999);
    board.Refresh();
    int index=(int)typeof(MokraWallBoard).GetField("extraIndex",flags).GetValue(board),count=(int)typeof(MokraWallBoard).GetMethod("ExtraCount",flags).Invoke(board,null);
    if(index<0||index>=count)throw new Exception("Extra page bounds failed");report.AppendLine("PASS board section "+page+": renders offline and clamps page bounds");
   }
   var wardrobe=obj.AddComponent<MokraWardrobe>();if(wardrobe.OpenStaffTool("moderation")||wardrobe.OpenStaffTool("unknown"))throw new Exception("Unverified staff access accepted");
   report.AppendLine("PASS unverified/unknown staff shortcuts rejected");
   MokraLocomotionChecks.Verify();report.AppendLine("PASS existing locomotion configuration/physics checks");
   report.AppendLine("Compilation succeeded. Headset behavior, live news, staff permissions and network operations require device/service testing. No APK generated.");
  }catch(Exception e){report.AppendLine("FAIL "+e);Debug.LogException(e);}finally{if(obj)UnityEngine.Object.DestroyImmediate(obj);Directory.CreateDirectory("Logs");File.WriteAllText("Logs/MokraBoardUpgradeChecks.txt",report.ToString());}}
 }
}
