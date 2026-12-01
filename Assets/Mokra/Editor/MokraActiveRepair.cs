using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Mokra {
    [InitializeOnLoad]
    public static class MokraActiveRepair {
        static MokraActiveRepair(){EditorApplication.update+=Tick;}
        static void Tick(){
            const string request="Temp/MokraRepairRequest";
            if(!File.Exists(request)||EditorApplication.isCompiling||EditorApplication.isUpdating)return;
            string command;try{command=File.ReadAllText(request).Trim();File.Delete(request);}catch(IOException){return;}
            try {
                if(command=="typeface"){MokraRetroAssets.Typeface();MokraRetroAssets.NormalizeKeyLegends();AssetDatabase.SaveAssets();}
                if(command=="terminalaudit"){var terminal=UnityEngine.Object.FindObjectsOfType<MokraWardrobe>().First(t=>!t.portable);File.WriteAllText("Logs/MokraTerminalAudit.json",Newtonsoft.Json.JsonConvert.SerializeObject(terminal.GetComponentsInChildren<Renderer>(true).Select(r=>new{name=r.name,parent=r.transform.parent.name,layer=r.gameObject.layer,active=r.gameObject.activeInHierarchy,r.enabled,r.forceRenderingOff,avatar=r.GetComponentInParent<MokraAvatar>()?.name,material=r.sharedMaterial?r.sharedMaterial.name:"missing"}),Newtonsoft.Json.Formatting.Indented));}
                if(command=="enablecustom"){var proof=Newtonsoft.Json.Linq.JArray.Parse(File.ReadAllText("Logs/MokraCustomAuthProbe.json"));if(proof.Count!=2||proof.Any(p=>(bool?)p["connected"]!=true||(bool?)p["identityMatched"]!=true))throw new InvalidOperationException("Both apps must verify before activation");MokraData.Current.photonAuthentication=MokraPhotonAuthentication.PlayFabCustom;EditorUtility.SetDirty(MokraData.Current);AssetDatabase.SaveAssets();}
                if(command=="authprobe")MokraCustomAuthProbe.Begin();
                if(command=="compact")MokraCompactTerminal.Install();
                if(command=="tmp")MokraTMPUpgrade.Install();
                if(command=="control")MokraControlSetup.Install();
                if(command=="terminal")MokraIndustrialTerminal.Install();
                if(command=="offline"){SessionState.SetBool("MokraSmokeOffline",true);MokraSceneSmoke.Begin();}
                if(command=="test")MokraSceneSmoke.Begin();
                if(command=="menu"){
                    var menu=UnityEngine.Object.FindObjectOfType<MokraOSMenu>();
                    var field=typeof(MokraOSMenu).GetField("view",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
                    var before=new{found=(bool)menu,enabled=menu&&menu.enabled,player=menu&&(bool)menu.player,template=menu&&(bool)menu.template,camera=menu&&field.GetValue(menu)!=null};
                    menu?.Open();File.WriteAllText("Logs/MokraMenuCheck.json",Newtonsoft.Json.JsonConvert.SerializeObject(new{before,opened=MokraOSMenu.IsOpen,inputMode=UnityEngine.InputSystem.InputSystem.settings.updateMode.ToString(),menus=UnityEngine.Object.FindObjectsOfType<MokraOSMenu>().Select(m=>new{name=m.name,m.enabled}),screens=UnityEngine.Object.FindObjectsOfType<MokraWardrobe>().Select(t=>new{name=t.name,t.enabled,t.portable,canvas=(bool)t.canvas,canvasEnabled=t.canvas&&t.canvas.enabled})},Newtonsoft.Json.Formatting.Indented));
                }
                if(command=="save"){
                    EditorUtility.ClearProgressBar();EditorSceneManager.SaveOpenScenes();AssetDatabase.SaveAssets();
                    var entries=typeof(EditorApplication).Assembly.GetType("UnityEditor.LogEntries");entries?.GetMethod("Clear",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.Public)?.Invoke(null,null);
                }
                if(command=="validate")MokraReleaseValidation.Validate();
                if(command=="compile")MokraReleaseValidation.CompilePlayers();
                if(command=="photon")MokraPhotonVerification.Begin();
                if(command=="props")MokraIndustrialProps.Build();
                if(command=="verify")MokraIntegrationVerification.Begin();
                if(command=="complete")MokraCompleteSetup.Install();
                if(command=="install")MokraCurrentScenePlayer.Install();
                if(command=="inspect") {
                    var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
                    var info=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<Transform>(true)).Where(t=>t.GetComponent<Camera>()||t.GetComponent<Prism.Locomotion.AYLYN.AYLYN>()||t.GetComponent<MokraPlayer>()||t.name.Contains("Playerblend")).Select(t=>new {name=t.name,path=PathFor(t),position=t.position.ToString(),components=t.GetComponents<Component>().Where(c=>c).Select(c=>c.GetType().FullName).ToArray()});
                    File.WriteAllText("Logs/MokraActiveInspection.json",Newtonsoft.Json.JsonConvert.SerializeObject(info,Newtonsoft.Json.Formatting.Indented));
                    EditorSceneManager.SaveOpenScenes();
                }
            } catch(Exception e){File.WriteAllText("Logs/MokraRepairFailure.txt",e.ToString());Debug.LogException(e);}
        }
        static string PathFor(Transform t)=>t.parent?PathFor(t.parent)+"/"+t.name:t.name;
    }
}









