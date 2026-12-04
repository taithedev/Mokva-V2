using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
namespace Mokra {
 [InitializeOnLoad]public static class MokraComputerNavigationChecks {
  static MokraComputerNavigationChecks(){EditorApplication.delayCall+=()=>{if(!File.Exists("Temp/MokraComputerNavigation.request")||EditorApplication.isPlayingOrWillChangePlaymode)return;File.Delete("Temp/MokraComputerNavigation.request");Run();};}
  static void Run(){var report=new System.Text.StringBuilder();GameObject root=null;try{
   root=new GameObject("Temporary computer navigation check",typeof(RectTransform));root.SetActive(false);
   var type=typeof(MokraWallBoard).Assembly.GetType("Mokra.MokraPanel");var panel=Activator.CreateInstance(type,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,new object[]{(RectTransform)root.transform,false},null);
   int activated=0;var button=type.GetMethod("Button");
   button.Invoke(panel,new object[]{new Rect(0,0,100,60),"A",(Action)(()=>activated=1),false,true});
   button.Invoke(panel,new object[]{new Rect(120,0,100,60),"B",(Action)(()=>activated=2),false,true});
   button.Invoke(panel,new object[]{new Rect(120,90,100,60),"C",(Action)(()=>activated=3),false,true});
   button.Invoke(panel,new object[]{new Rect(110,0,5,60),"DISABLED",(Action)(()=>activated=99),false,false});
   var move=type.GetMethod("MoveDirectional");var enter=type.GetMethod("ActivateFocus");
   move.Invoke(panel,new object[]{Vector2.right});enter.Invoke(panel,null);if(activated!=1)throw new Exception("Initial focus failed");
   move.Invoke(panel,new object[]{Vector2.right});enter.Invoke(panel,null);if(activated!=2)throw new Exception("Right arrow / disabled button filtering failed");report.AppendLine("PASS right arrow selects adjacent enabled button");
   move.Invoke(panel,new object[]{Vector2.up});enter.Invoke(panel,null);if(activated!=3)throw new Exception("Downward layout navigation failed");
   move.Invoke(panel,new object[]{Vector2.down});enter.Invoke(panel,null);if(activated!=2)throw new Exception("Upward layout navigation failed");report.AppendLine("PASS vertical directional navigation");
   var os=root.AddComponent<MokraWardrobe>();var flags=BindingFlags.Instance|BindingFlags.NonPublic;
   typeof(MokraWardrobe).GetField("screen",flags).SetValue(os,MokraOS.Screen.Customization);
   for(int i=1;i<=3;i++){os.PhysicalCommand("OPTION"+i);if((int)typeof(MokraWardrobe).GetField("colorChannel",flags).GetValue(os)!=i-1)throw new Exception("Option RGB channel failed");}
   report.AppendLine("PASS Option 1 / 2 / 3 select Red / Green / Blue on color page");
   report.AppendLine("Compilation succeeded. Physical VR key contact and headset ergonomics require device testing. No APK or network action.");
  }catch(Exception e){report.AppendLine("FAIL "+e);Debug.LogException(e);}finally{if(root)UnityEngine.Object.DestroyImmediate(root);Directory.CreateDirectory("Logs");File.WriteAllText("Logs/MokraComputerNavigationChecks.txt",report.ToString());}}
 }
}
