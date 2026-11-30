using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine.Rendering;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
namespace Mokra {
    public static class MokraTerminalVerification {
        const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
        static void Set(object target,string field,object value)=>target.GetType().GetField(field,Flags).SetValue(target,value);
        static void Require(bool value,string message){if(!value)throw new InvalidOperationException(message);}
        #region Keyboard Interaction
        public static void CheckKeyboard(MokraWardrobe screen,List<string> checks){
            var keyboard=screen.GetComponentInChildren<MokraTerminalKeyboard>();
            var finger=UnityEngine.Object.FindObjectOfType<MokraTrackedAvatarBinding>().avatar.GetComponentsInChildren<Collider>(true).First(c=>c.CompareTag("FC"));
            int key=Array.FindIndex(keyboard.keys,k=>k.value=="A");
            string entered=null;
            typeof(MokraWardrobe).GetMethod("BeginEntry",Flags).Invoke(screen,new object[]{"Keyboard verification","",60,MokraOS.Screen.Home,(Action<string>)(v=>entered=v)});
            Func<string> draft=()=>(string)typeof(MokraWardrobe).GetField("draft",Flags).GetValue(screen);
            checks.Add("FC world bounds: "+finger.bounds+"; scale: "+finger.transform.lossyScale);Require(finger.bounds.extents.magnitude<.05f,"FC collider exceeds fingertip size");keyboard.Exit(finger);
            keyboard.Enter(key,keyboard.keys[key].collider);Require(draft()=="","Non-FC collider typed into terminal");
            Require(key>=0,"A key is missing");Require(keyboard.screen==screen,"Keyboard is linked to a different screen");
            keyboard.Enter(key,finger);Require(draft()=="A","FC key contact did not type; draft="+draft()+"; held="+typeof(MokraTerminalKeyboard).GetField("held",Flags).GetValue(keyboard)+"; key="+key+"; value="+keyboard.keys[key].value+"; finger="+finger.name+"; enabled="+keyboard.enabled+"; clock="+Time.unscaledTime+"; next="+((float[])typeof(MokraTerminalKeyboard).GetField("next",Flags).GetValue(keyboard))[key]);
            keyboard.Enter(key,finger);Require(draft()=="A","Held finger produced duplicate input");
            keyboard.Exit(finger);keyboard.Enter(key,finger);Require(draft()=="A","Keyboard cooldown allowed duplicate input");keyboard.Exit(finger);
            screen.PhysicalBackspace();Require(draft()=="","Physical backspace failed");
            screen.SendMessage("Update");InputSystem.QueueTextEvent(Keyboard.current,'z');InputSystem.Update();Require(draft()=="z","PC text input was not received");
            screen.PhysicalEnter();Require(entered=="z","Physical Enter failed to submit local text entry");
            checks.Add("FC-only key contact, held-input suppression, cooldown, backspace, Enter and PC text event passed without account writes");
        }
        #endregion
        #region Isolated UI Rendering
        public static void CaptureControl(MokraWardrobe screen,Camera camera,RenderTexture texture,List<string> checks){
            var services=screen.services;bool enabled=services.enabled;
            var permissions=typeof(MokraServices).GetField("permissions",Flags);var previous=permissions.GetValue(services);
            var version=typeof(MokraServices).GetField("<ControlVersion>k__BackingField",Flags);object oldVersion=version.GetValue(services);
            try{
                services.enabled=false;
                permissions.SetValue(services,new JObject{["OwnerMenu"]=true,["ModeratorMenu"]=true,["BanPlayers"]=true,["UnbanPlayers"]=true,["GrantCredits"]=true,["PermanentBans"]=true,["GrantCosmetics"]=true,["ViewReports"]=true,["ViewHistory"]=true,["Announcements"]=true,["SpawnObjects"]=true,["PolicyManagement"]=true,["DeveloperMenu"]=true});
                version.SetValue(services,6);screen.OpenScreen(MokraOS.Screen.Staff);
                Set(screen,"spawnSelected",services.registry.entries[0]);
                foreach(string tab in new[]{"players","staff","moderation","reports","history","announcements","objects","policies","testing"}){
                    Set(screen,"controlTab",tab);screen.SendMessage("Invalidate");screen.SendMessage("Update");
                    var portrait=typeof(MokraWardrobe).GetField("portrait",Flags).GetValue(screen);if(portrait!=null)((Camera)portrait.GetType().GetField("camera",Flags).GetValue(portrait)).Render();
                    var prop=typeof(MokraWardrobe).GetField("propPreview",Flags).GetValue(screen);if(prop!=null)((Camera)prop.GetType().GetField("camera",Flags).GetValue(prop)).Render();
                    Canvas.ForceUpdateCanvases();camera.Render();Save(texture,"Logs/MokraOS-Control-"+tab+".png");
                }
                checks.Add("Nine revision-6 staff layouts rendered in an isolated UI test; no control handler or moderation request executed");
            }finally{permissions.SetValue(services,previous);version.SetValue(services,oldVersion);services.enabled=enabled;screen.OpenScreen(MokraOS.Screen.Home);}
        }
        public static void CaptureTerminal(MokraWardrobe screen){
            var camera=new GameObject("Terminal visual verification").AddComponent<Camera>();camera.enabled=false;camera.stereoTargetEye=StereoTargetEyeMask.None;camera.fieldOfView=53;camera.nearClipPlane=.01f;camera.farClipPlane=30;camera.cullingMask&=~(1<<30);
            var root=screen.transform;camera.transform.position=root.position-root.forward*3.9f+root.right*1.65f+Vector3.up*.2f;camera.transform.LookAt(root.position-Vector3.up*.53f);
            var target=new RenderTexture(1280,960,24);target.Create();camera.targetTexture=target;
            var models=UnityEngine.Object.FindObjectsOfType<MokraAvatar>().SelectMany(a=>a.GetComponentsInChildren<Renderer>(true)).Distinct().ToArray();var hidden=models.Select(r=>r.forceRenderingOff).ToArray();
            try{foreach(var model in models)model.forceRenderingOff=true;screen.OpenScreen(MokraOS.Screen.Home);screen.SendMessage("Update");Canvas.ForceUpdateCanvases();camera.Render();Save(target,"Logs/MokraDesktopTerminal.png");}finally{for(int i=0;i<models.Length;i++)models[i].forceRenderingOff=hidden[i];camera.targetTexture=null;target.Release();UnityEngine.Object.Destroy(target);UnityEngine.Object.Destroy(camera.gameObject);}
        }
        static void Save(RenderTexture target,string path){var previous=RenderTexture.active;RenderTexture.active=target;var image=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);try{image.ReadPixels(new Rect(0,0,target.width,target.height),0,0);image.Apply();File.WriteAllBytes(path,image.EncodeToPNG());}finally{RenderTexture.active=previous;UnityEngine.Object.Destroy(image);}}
        #endregion
    }
}
