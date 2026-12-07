using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace Mokra {
    public static class MokraComputerChecks {
        const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        static int checks;
        static void Require(bool value,string message){if(!value)throw new InvalidOperationException(message);checks++;}
        static object Call(object target,string method,params object[] args)=>target.GetType().GetMethod(method,Private).Invoke(target,args);
        static object Field(object target,string name)=>target.GetType().GetField(name,Private).GetValue(target);
        [MenuItem("Mokra/Computer/Verify geometry and controls")]
        public static void Run(){
            checks=0;Directory.CreateDirectory("Logs/ComputerVerification");
            var screen=SceneManager.GetActiveScene().GetRootGameObjects().Single(g=>g.name=="Mokra Spawn Screen").GetComponent<MokraWardrobe>();
            var hardware=screen.transform.Find("Desktop computer");var keyboard=hardware.GetComponentInChildren<MokraTerminalKeyboard>();
            Require(!screen.canvas.enabled,"Monitor must be black in Edit mode");Require(keyboard.keys.Length==60,"Full 60-key keyboard");
            foreach(var key in keyboard.keys){Require(key.collider&&key.collider.isTrigger,"Every key has its own trigger");Require(key.collider.GetComponent<MokraTerminalKey>().keyboard==keyboard,"Every key is routed to the desktop controller");Require(key.collider.transform.lossyScale.x>0&&key.collider.transform.lossyScale.y>0&&key.collider.transform.lossyScale.z>0,"Positive key scale");var legend=key.collider.GetComponentInChildren<TMPro.TextMeshPro>();legend.ForceMeshUpdate(true);Require(legend.textBounds.size.x*legend.transform.localScale.x<key.collider.GetComponent<MeshFilter>().sharedMesh.bounds.size.x,"Legend fits its own key");}
            foreach(var mesh in hardware.GetComponentsInChildren<MeshFilter>().Select(m=>m.sharedMesh).Distinct()){
                var v=mesh.vertices;var t=mesh.triangles;for(int i=0;i<t.Length;i+=3){var a=v[t[i]];var b=v[t[i+1]];var c=v[t[i+2]];Require(Vector3.Dot(Vector3.Cross(b-a,c-a),(a+b+c)/3)>=-.00000001f,"Outward-facing solid mesh: "+mesh.name);}
            }
            var fingers=Object.FindObjectsOfType<MokraLocalFinger>();Require(fingers.Length==6&&fingers.Count(f=>f.left)==3,"Three local finger contacts on each hand");
            foreach(var finger in fingers){Require(MokraLocalFinger.Accept(finger.GetComponent<Collider>(),out _),"Local fingertip accepted");Require(finger.GetComponent<Collider>().bounds.size.magnitude<.04f,"Fingertip collider size");Require(finger.GetComponent<Rigidbody>().isKinematic,"Finger contact cannot push player physics");}
            Require(screen.player.GetComponent<MokraOSMenu>().template==screen,"Mini menu uses the same computer controls");
            var preview=EditorSceneManager.NewPreviewScene();GameObject copy=null;GameObject impostor=null;GameObject mini=null;
            try{
                copy=Object.Instantiate(screen.gameObject);SceneManager.MoveGameObjectToScene(copy,preview);var terminal=copy.GetComponent<MokraWardrobe>();
                Call(terminal,"Awake");var kb=copy.transform.Find("Desktop computer").GetComponentInChildren<MokraTerminalKeyboard>();kb.haptics=false;kb.sound=null;Call(kb,"Awake");
                string submitted=null;Call(terminal,"BeginEntry","Keyboard check","",60,MokraOS.Screen.Home,(Action<string>)(value=>submitted=value));
                int a=Array.FindIndex(kb.keys,k=>k.value=="A"),b=Array.FindIndex(kb.keys,k=>k.value=="B");var finger=fingers.First(f=>f.left).GetComponent<Collider>();
                kb.Enter(a,finger);Require((string)Field(terminal,"draft")=="a","Local finger types a letter");kb.Enter(a,finger);Require((string)Field(terminal,"draft")=="a","Held contact does not repeat");kb.Exit(finger);kb.Enter(a,finger);Require((string)Field(terminal,"draft")=="a","Cooldown prevents duplicate contact");kb.Exit(finger);
                impostor=new GameObject("Unowned FC test");SceneManager.MoveGameObjectToScene(impostor,preview);impostor.tag="FC";var unowned=impostor.AddComponent<SphereCollider>();kb.Enter(b,unowned);Require((string)Field(terminal,"draft")=="a","Remote or unowned FC cannot type");
                kb.Enter(b,kb.keys[b].collider);Require((string)Field(terminal,"draft")=="a","Non-finger colliders cannot type");
                kb.Press(Array.FindIndex(kb.keys,k=>k.value=="SHIFT"));kb.Enter(b,finger);Require((string)Field(terminal,"draft")=="aB","Shift modifies physical input");kb.Exit(finger);
                kb.Press(Array.FindIndex(kb.keys,k=>k.value=="BACK"));Require((string)Field(terminal,"draft")=="a","Physical backspace works");
                kb.Press(Array.FindLastIndex(kb.keys,k=>k.value=="SHIFT"));kb.Press(Array.FindIndex(kb.keys,k=>k.value=="1"));Require((string)Field(terminal,"draft")=="a!","Shift produces punctuation");
                kb.Press(Array.FindIndex(kb.keys,k=>k.value=="CAPS"));kb.Press(Array.FindIndex(kb.keys,k=>k.value=="C"));Require((string)Field(terminal,"draft")=="a!C","Caps Lock changes letter case");
                kb.Press(Array.FindIndex(kb.keys,k=>k.value=="ENTER"));Require(submitted=="a!C","Enter submits through the existing local form handler");
                terminal.OpenScreen(MokraOS.Screen.Home);Call(terminal,"Draw");
                Call(terminal,"Draw");Require(terminal.canvas.GetComponentsInChildren<TMPro.TextMeshProUGUI>().Any(t=>t.gameObject.activeInHierarchy&&t.text=="M.O.S"),"M.O.S branding");
                var ui=Field(terminal,"ui");var world=terminal.canvas.transform.TransformPoint(new Vector3(221-600,450-328,0));
                int hit=(int)ui.GetType().GetMethod("Touch").Invoke(ui,new object[]{world});Require(hit>=0,"Fingertip reaches an actual UI button");ui.GetType().GetMethod("Press").Invoke(ui,new object[]{hit});Require((MokraOS.Screen)Field(terminal,"screen")==MokraOS.Screen.Rooms,"Touching Rooms opens the Rooms page");
                terminal.OpenScreen(MokraOS.Screen.Home);Call(terminal,"Draw");
                world=terminal.canvas.transform.TransformPoint(new Vector3(601-600,450-328,0));
                var normal=terminal.canvas.transform.forward;
                int aim=(int)ui.GetType().GetMethod("Point").Invoke(ui,new object[]{new Ray(world-normal*.35f,normal),1f,(LayerMask)0});
                Require(aim>=0,"Controller aim hits the Account button");ui.GetType().GetMethod("Press").Invoke(ui,new object[]{aim});
                Require((MokraOS.Screen)Field(terminal,"screen")==MokraOS.Screen.Account,"Trigger target opens Account");
                VerifyWardrobe(preview);
                terminal.OpenScreen(MokraOS.Screen.Home);Call(terminal,"Draw");terminal.canvas.enabled=true;Canvas.ForceUpdateCanvases();
                Capture(copy.transform,preview,"Runtime computer",new Vector3(.70f,.67f,-1.05f),new Vector3(0,.32f,0));
                terminal.canvas.enabled=false;Capture(copy.transform,preview,"Powered off",new Vector3(.70f,.67f,-1.05f),new Vector3(0,.32f,0));
                Capture(copy.transform,preview,"Keyboard",new Vector3(.08f,.65f,-.73f),new Vector3(0,.05f,-.26f));
                copy.SetActive(false);mini=Object.Instantiate(screen.gameObject);SceneManager.MoveGameObjectToScene(mini,preview);var portable=mini.GetComponent<MokraWardrobe>();portable.portable=true;Call(portable,"Awake");Call(portable,"Draw");portable.canvas.enabled=true;Canvas.ForceUpdateCanvases();
                Require(Field(portable,"screenContent")!=portable.canvas.transform,"Mini menu has its own scalable content root");
                Require(portable.canvas.GetComponentsInChildren<TMPro.TextMeshProUGUI>().All(t=>t.text!="STAFF"),"Staff tab stays hidden without backend staff authorization");
                Capture(mini.transform,preview,"Mini menu",new Vector3(0,.42f,-.80f),new Vector3(0,.42f,.035f),true);
            }finally{if(copy)Object.DestroyImmediate(copy);if(mini)Object.DestroyImmediate(mini);if(impostor)Object.DestroyImmediate(impostor);EditorSceneManager.ClosePreviewScene(preview);}
            File.WriteAllText("Logs/ComputerVerification/Report.json",JsonUtility.ToJson(new Report{checks=checks,unity=Application.unityVersion},true));
            Debug.Log("Mokra computer verification: "+checks+" checks passed.");
        }
        static void VerifyWardrobe(Scene preview) {
            var source=Object.FindObjectsOfType<MokraWardrobe>().Single(screen=>screen.WardrobeOnly);
            var copy=Object.Instantiate(source.gameObject);
            try {
                SceneManager.MoveGameObjectToScene(copy,preview);
                var wardrobe=copy.GetComponent<MokraWardrobe>();
                Call(wardrobe,"Awake");
                Call(wardrobe,"Draw");
                var ui=Field(wardrobe,"ui");
                var screen=wardrobe.canvas.transform;
                var point=screen.TransformPoint(new Vector3(1060-600,450-150,0));
                var normal=screen.forward;
                int aim=(int)ui.GetType().GetMethod("Point").Invoke(ui,new object[]{new Ray(point-normal*.35f,normal),1f,(LayerMask)0});
                Require(aim>=0,"Controller aim hits the wardrobe color tab");
                ui.GetType().GetMethod("Press").Invoke(ui,new object[]{aim});
                Require((bool)Field(wardrobe,"wardrobeColors"),"Wardrobe clicks change the active tab");
            } finally { Object.DestroyImmediate(copy); }
        }
        [Serializable]class Report{public int checks;public string unity;public string[] errors=Array.Empty<string>();}
        static void Capture(Transform root,Scene scene,string name,Vector3 from,Vector3 at,bool uiOnly=false){
            var go=new GameObject("Verification camera");SceneManager.MoveGameObjectToScene(go,scene);var camera=go.AddComponent<Camera>();camera.scene=scene;camera.transform.position=root.TransformPoint(from);camera.transform.LookAt(root.TransformPoint(at));camera.nearClipPlane=.01f;camera.farClipPlane=5;camera.fieldOfView=40;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.12f,.13f,.15f);if(uiOnly)camera.cullingMask=1<<5;
            var light=new GameObject("Verification light");SceneManager.MoveGameObjectToScene(light,scene);var lamp=light.AddComponent<Light>();lamp.type=LightType.Directional;lamp.intensity=2;light.transform.rotation=Quaternion.Euler(40,-30,0);
            var rt=new RenderTexture(1440,1080,24);rt.Create();camera.targetTexture=rt;var before=RenderTexture.active;var image=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
            try{Canvas.ForceUpdateCanvases();camera.Render();camera.Render();RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);image.Apply();File.WriteAllBytes("Logs/ComputerVerification/"+name+".png",image.EncodeToPNG());}finally{RenderTexture.active=before;camera.targetTexture=null;rt.Release();Object.DestroyImmediate(rt);Object.DestroyImmediate(image);Object.DestroyImmediate(go);Object.DestroyImmediate(light);}
        }
    }
}
