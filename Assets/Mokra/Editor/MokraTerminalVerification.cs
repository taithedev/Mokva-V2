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
            // Desktop fixture simulates local tracking only within this test.
            var proxy=finger.GetComponent<MokraLocalFinger>().owner.proxy;
            bool wasExternal=proxy.externalTracking;
            var tracking=typeof(MokraPlayer).GetField("trackedInternally",Flags);bool wasTracked=(bool)tracking.GetValue(proxy);
            proxy.externalTracking=false;tracking.SetValue(proxy,true);
            try{
            int key=Array.FindIndex(keyboard.keys,k=>k.value=="A");
            string entered=null;
            typeof(MokraWardrobe).GetMethod("BeginEntry",Flags).Invoke(screen,new object[]{"Keyboard verification","",60,MokraOS.Screen.Home,(Action<string>)(v=>entered=v)});
            Func<string> draft=()=>(string)typeof(MokraWardrobe).GetField("draft",Flags).GetValue(screen);
            checks.Add("FC world bounds: "+finger.bounds+"; scale: "+finger.transform.lossyScale);Require(finger.bounds.extents.magnitude<.05f,"FC collider exceeds fingertip size");keyboard.Exit(finger);
            keyboard.Enter(key,keyboard.keys[key].collider);Require(draft()=="","Non-FC collider typed into terminal");
            Require(key>=0,"A key is missing");Require(keyboard.screen==screen,"Keyboard is linked to a different screen");
            keyboard.Enter(key,finger);Require(draft()=="a","FC key contact did not type; draft="+draft()+"; held="+typeof(MokraTerminalKeyboard).GetField("held",Flags).GetValue(keyboard)+"; key="+key+"; value="+keyboard.keys[key].value+"; finger="+finger.name+"; enabled="+keyboard.enabled+"; clock="+Time.unscaledTime+"; next="+((float[])typeof(MokraTerminalKeyboard).GetField("next",Flags).GetValue(keyboard))[key]);
            keyboard.Enter(key,finger);Require(draft()=="a","Held finger produced duplicate input");
            keyboard.Exit(finger);keyboard.Enter(key,finger);Require(draft()=="a","Keyboard cooldown allowed duplicate input");keyboard.Exit(finger);
            screen.PhysicalBackspace();Require(draft()=="","Physical backspace failed");
            int caps=Array.FindIndex(keyboard.keys,k=>k.value=="CAPS"),shift=Array.FindIndex(keyboard.keys,k=>k.value=="SHIFT");
            Require(caps>=0&&shift>=0&&keyboard.keys.Any(k=>k.value=="TAB")&&keyboard.keys.Any(k=>k.value=="ESC"),"All mechanical keyboard modifiers are installed");
            keyboard.Press(caps);Array.Clear((float[])typeof(MokraTerminalKeyboard).GetField("next",Flags).GetValue(keyboard),0,keyboard.keys.Length);keyboard.Press(key);Require(draft()=="A","Caps Lock failed");screen.PhysicalBackspace();keyboard.Press(caps);keyboard.Press(shift);Array.Clear((float[])typeof(MokraTerminalKeyboard).GetField("next",Flags).GetValue(keyboard),0,keyboard.keys.Length);keyboard.Press(key);Require(draft()=="A","Shift failed");screen.PhysicalBackspace();
            checks.Add("Caps Lock and Shift modify physical letter input correctly");
            tracking.SetValue(proxy,false); // Return to desktop input for the PC text-event check.
            screen.SendMessage("Update");InputSystem.QueueTextEvent(Keyboard.current,'z');InputSystem.Update();Require(draft()=="z","PC text input was not received");
            screen.PhysicalEnter();Require(entered=="z","Physical Enter failed to submit local text entry");
            checks.Add("FC-only key contact, held-input suppression, cooldown, backspace, Enter and PC text event passed without account writes");
            }finally{proxy.externalTracking=wasExternal;tracking.SetValue(proxy,wasTracked);}
        }
        #endregion
        #region Isolated UI Rendering
        public static void CaptureControl(MokraWardrobe screen,Camera camera,RenderTexture texture,List<string> checks){
            var services=screen.services;bool enabled=services.enabled;
            var permissions=typeof(MokraServices).GetField("permissions",Flags);var previous=permissions.GetValue(services);
            var version=typeof(MokraServices).GetField("<ControlVersion>k__BackingField",Flags);object oldVersion=version.GetValue(services);
            var stateField=typeof(MokraServices).GetField("<ControlState>k__BackingField",Flags);var oldState=stateField.GetValue(services);
            var panelField=typeof(MokraServices).GetField("<ControlPanel>k__BackingField",Flags);var oldPanel=panelField.GetValue(services);
            try{
                services.enabled=false;
                permissions.SetValue(services,new JObject{["OwnerMenu"]=true,["AdminMenu"]=true,["ModeratorMenu"]=true,["BanPlayers"]=true,["UnbanPlayers"]=true,["GrantCredits"]=true,["PermanentBans"]=true,["GrantCosmetics"]=true,["ViewReports"]=true,["ViewHistory"]=true,["Announcements"]=true,["SpawnObjects"]=true,["PolicyManagement"]=true,["DeveloperMenu"]=true,["TestingMenu"]=true,["TestCosmetics"]=true,["TestingPowers"]=true,["AdvancedConfiguration"]=true,["GlobalAnnouncements"]=true,["WarnPlayers"]=true,["RevokeCredits"]=true,["ReviewReports"]=true,["Spectate"]=true});
                version.SetValue(services,7);stateField.SetValue(services,new JObject{["prefabs"]=new JArray(services.registry.entries.Select(e=>e.id)),["social"]=new JObject{["party"]=null,["invites"]=new JArray()}});screen.OpenScreen(MokraOS.Screen.Staff);
                Set(screen,"spawnSelected",services.registry.entries[0]);
                foreach(string tab in new[]{"players","staff","moderation","reports","history","announcements","objects","policies","powers","testing","development"}){
                    Set(screen,"staffCategory",tab=="development"?"Beta Tester":tab=="players"||tab=="reports"?"Moderation":tab=="powers"||tab=="announcements"?"Administration":tab=="objects"||tab=="testing"?"Development":"Owner");Set(screen,"controlTab",tab);screen.SendMessage("Invalidate");screen.SendMessage("Update");
                    var portrait=typeof(MokraWardrobe).GetField("portrait",Flags).GetValue(screen);if(portrait!=null)((Camera)portrait.GetType().GetField("camera",Flags).GetValue(portrait)).Render();
                    var prop=typeof(MokraWardrobe).GetField("propPreview",Flags).GetValue(screen);if(prop!=null)((Camera)prop.GetType().GetField("camera",Flags).GetValue(prop)).Render();
                    RenderStable(screen,camera);Save(texture,"Logs/MokraOS-Control-"+tab+".png");
                }
                screen.OpenScreen(MokraOS.Screen.Party);screen.SendMessage("Update");RenderStable(screen,camera);Save(texture,"Logs/MokraOS-Party-Layout.png");
                typeof(MokraWardrobe).GetMethod("AskConfirmation",Flags).Invoke(screen,new object[]{"ISOLATED CONFIRMATION TEST",(Action)(()=>{})});screen.SendMessage("Update");RenderStable(screen,camera);Save(texture,"Logs/MokraOS-Confirmation.png");Set(screen,"confirmation",null);
                checks.Add("Revision-7 staff categories, Party and confirmation layouts rendered in isolation; no privileged live request executed");
            }finally{permissions.SetValue(services,previous);version.SetValue(services,oldVersion);stateField.SetValue(services,oldState);panelField.SetValue(services,oldPanel);services.enabled=enabled;screen.OpenScreen(MokraOS.Screen.Home);}
        }
        public static void CaptureTerminal(MokraWardrobe screen){
            var camera=new GameObject("Terminal visual verification").AddComponent<Camera>();camera.enabled=false;camera.stereoTargetEye=StereoTargetEyeMask.None;camera.fieldOfView=53;camera.nearClipPlane=.01f;camera.farClipPlane=30;camera.cullingMask&=~(1<<30);
            camera.useOcclusionCulling=false;var root=screen.transform;camera.transform.position=root.position-root.forward*1.8f+root.right*.65f+Vector3.up*.15f;camera.transform.LookAt(root.position-Vector3.up*.53f);
            var originalCamera=screen.viewCamera;screen.viewCamera=camera;var target=new RenderTexture(1280,960,24);target.Create();camera.targetTexture=target;
            var models=UnityEngine.Object.FindObjectsOfType<MokraAvatar>().SelectMany(a=>a.GetComponentsInChildren<Renderer>(true)).Distinct().ToArray();var hidden=models.Select(r=>r.forceRenderingOff).ToArray();
            File.WriteAllText("Logs/MokraRuntimeTerminal.json",Newtonsoft.Json.JsonConvert.SerializeObject(screen.GetComponentsInChildren<Renderer>(true).Where(r=>r.name.StartsWith("Terminal")||r.name=="Key 1").Select(r=>new{name=r.name,active=r.gameObject.activeInHierarchy,r.enabled,r.forceRenderingOff,layer=r.gameObject.layer,position=r.transform.position.ToString(),bounds=r.bounds.ToString(),material=r.sharedMaterial?r.sharedMaterial.name:"missing"}),Newtonsoft.Json.Formatting.Indented));
            File.WriteAllText("Logs/MokraHiddenRenderers.txt",string.Join("\n",models.Select(r=>r.name+" / "+r.transform.parent.name)));
            try{foreach(var model in models)if(!model.GetComponentInParent<MokraWardrobe>())model.forceRenderingOff=true;screen.OpenScreen(MokraOS.Screen.Home);screen.SendMessage("Update");RenderStable(screen,camera);Save(target,"Logs/MokraDesktopTerminal.png");camera.transform.position=root.position-root.forward*.65f+Vector3.up*.25f;camera.transform.LookAt(root.position-root.forward*.27f-Vector3.up*.16f);camera.fieldOfView=72;RenderStable(screen,camera);Save(target,"Logs/MokraKeyboardDetail.png");}finally{screen.viewCamera=originalCamera;for(int i=0;i<models.Length;i++)models[i].forceRenderingOff=hidden[i];camera.targetTexture=null;target.Release();UnityEngine.Object.Destroy(target);UnityEngine.Object.Destroy(camera.gameObject);}
        }
        public static void RenderStable(MokraWardrobe screen,Camera camera){
            for(int pass=0;pass<2;pass++){foreach(var text in screen.canvas.GetComponentsInChildren<TMPro.TextMeshProUGUI>())text.SetAllDirty();Canvas.ForceUpdateCanvases();camera.Render();}
        }
        static void Save(RenderTexture target,string path){var previous=RenderTexture.active;RenderTexture.active=target;var image=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);try{image.ReadPixels(new Rect(0,0,target.width,target.height),0,0);image.Apply();File.WriteAllBytes(path,image.EncodeToPNG());}finally{RenderTexture.active=previous;UnityEngine.Object.Destroy(image);}}
        #endregion
    }
}
