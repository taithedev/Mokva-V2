using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
namespace Mokra {
    public static class MokraIndustrialTerminal {
        #region Installation
        [MenuItem("Mokra/Player/Upgrade Physical Terminal")]
        public static void Install(){
            if(EditorApplication.isPlaying)return;
            MokraRetroAssets.Typeface();
            var screen=Object.FindObjectsOfType<MokraWardrobe>().First(t=>!t.portable&&t.name=="Mokra Spawn Screen");screen.rooms.enabled=true;EditorUtility.SetDirty(screen.rooms);var root=screen.transform;var prior=root.Find("Industrial computer");if(prior)Object.DestroyImmediate(prior.gameObject);
            var anchor=root.GetComponent<MokraSpawnScreenAnchor>();if(anchor)Object.DestroyImmediate(anchor);
            var heading=Vector3.ProjectOnPlane(screen.player.head.forward,Vector3.up).normalized;Vector3 at=screen.player.head.position+heading*2.4f;
            if(Physics.Raycast(at,Vector3.down,out var floor,8,1,QueryTriggerInteraction.Ignore))at.y=floor.point.y+1.65f;else at.y=screen.player.head.position.y-.2f;
            root.SetPositionAndRotation(at,Quaternion.LookRotation(heading));
            var computer=new GameObject("Industrial computer");computer.transform.SetParent(root,false);
            var shell=Material("Terminal graphite",new Color(.52f,.5f,.43f));var trim=Material("Terminal steel",new Color(.68f,.65f,.54f));var rubber=Material("Terminal rubber",new Color(.025f,.03f,.035f));
            MokraRetroAssets.Finish(shell);MokraRetroAssets.Finish(trim);
            var frame=Material("Terminal desk frame",new Color(.11f,.13f,.12f));var desk=Material("Terminal worn desk",new Color(.29f,.21f,.14f));MokraRetroAssets.Finish(desk);
            var parts=new List<GameObject>();
            GameObject Box(string name,Vector3 position,Vector3 size,Material material,bool collider=true){var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.transform.SetParent(computer.transform,false);go.transform.localPosition=position;go.transform.localScale=size;go.GetComponent<Renderer>().sharedMaterial=material;if(!collider)Object.DestroyImmediate(go.GetComponent<Collider>());parts.Add(go);return go;}
            MokraRetroAssets.Crt(computer.transform,parts,shell,trim,rubber);
            Box("CRT rear access cover",new Vector3(0,0,.85f),new Vector3(1.16f,.92f,.025f),shell);
            for(int side=-1;side<=1;side+=2)for(int i=0;i<13;i++){var vent=Box("CRT side vent",new Vector3(side*.734f,.24f-i*.035f,.33f),new Vector3(.016f,.013f,.18f),rubber,false);vent.transform.localRotation=Quaternion.Euler(0,side*15,0);}
            Box("Recessed display",new Vector3(0,0,-.064f),new Vector3(1.42f,1.07f,.015f),rubber,false);
            for(int side=-1;side<=1;side+=2){Box("Desk leg",new Vector3(side*1.0f,-1.23f,.25f),new Vector3(.08f,.79f,.08f),frame);Box("Rubber foot",new Vector3(side*1.0f,-1.625f,.25f),new Vector3(.25f,.045f,.68f),rubber);}
            Box("Desk top",new Vector3(0,-.78f,.05f),new Vector3(2.3f,.09f,1.55f),desk);
            Box("Keyboard deck",new Vector3(0,-.72f,-.35f),new Vector3(2.07f,.055f,.7f),shell);
            Box("Monitor pedestal",new Vector3(0,-.72f,.3f),new Vector3(.45f,.18f,.45f),trim);
            Box("Service enclosure",new Vector3(.68f,-1.08f,.18f),new Vector3(.34f,.52f,.62f),shell);
            for(int i=0;i<8;i++)Box("Cooling louver",new Vector3(.68f,-.88f-i*.045f,-.137f),new Vector3(.14f,.013f,.014f),rubber,false);
            for(int side=-1;side<=1;side+=2)for(int y=-1;y<=1;y+=2)Box("Captive fastener",new Vector3(side*.79f,y*.59f,-.145f),Vector3.one*.022f,rubber,false);
            Box("Desk cross brace",new Vector3(0,-1.35f,.58f),new Vector3(2.04f,.06f,.06f),shell);
            Box("Computer faceplate",new Vector3(.68f,-1.08f,-.145f),new Vector3(.31f,.47f,.025f),trim);
            Box("Optical drive",new Vector3(.68f,-.88f,-.164f),new Vector3(.24f,.035f,.02f),rubber,false);
            Box("Drive release",new Vector3(.76f,-.88f,-.179f),new Vector3(.035f,.009f,.006f),shell,false);
            Box("Computer power switch",new Vector3(.59f,-.96f,-.164f),new Vector3(.035f,.035f,.015f),rubber,false);
            Box("Monitor control strip",new Vector3(.3f,-.602f,-.146f),new Vector3(.5f,.04f,.012f),rubber,false);
            for(int i=0;i<3;i++)Box("Monitor adjustment",new Vector3(.15f+i*.14f,-.602f,-.16f),new Vector3(.034f,.013f,.007f),trim,false);
            var led=GameObject.CreatePrimitive(PrimitiveType.Sphere);led.name="Connection indicator";led.transform.SetParent(computer.transform,false);led.transform.localPosition=new Vector3(.67f,-.602f,-.16f);led.transform.localScale=Vector3.one*.026f;Object.DestroyImmediate(led.GetComponent<Collider>());var ledMaterial=Material("Terminal status",Color.white);ledMaterial.shader=Shader.Find("Universal Render Pipeline/Unlit");led.GetComponent<Renderer>().sharedMaterial=ledMaterial;var status=led.AddComponent<MokraTerminalIndicator>();status.services=screen.services;status.rooms=screen.rooms;status.indicator=led.GetComponent<Renderer>();
            var taskLamp=new GameObject("Terminal task light").AddComponent<Light>();taskLamp.transform.SetParent(computer.transform,false);taskLamp.transform.localPosition=new Vector3(0,.35f,-.85f);taskLamp.type=LightType.Point;taskLamp.color=new Color(.86f,.9f,1);taskLamp.range=3.5f;taskLamp.intensity=1.5f;taskLamp.shadows=LightShadows.None;taskLamp.cullingMask=~((1<<5)|(1<<30));taskLamp.renderMode=LightRenderMode.ForceVertex;
            Vector3[] cable={new Vector3(-.35f,-.25f,.36f),new Vector3(-.35f,-.6f,.55f),new Vector3(-.3f,-.93f,.58f),new Vector3(.55f,-1.18f,.55f)};
            for(int i=0;i<cable.Length-1;i++){var wire=GameObject.CreatePrimitive(PrimitiveType.Cylinder);wire.name="Monitor cable";wire.transform.SetParent(computer.transform,false);wire.transform.localPosition=(cable[i]+cable[i+1])*.5f;wire.transform.localRotation=Quaternion.FromToRotation(Vector3.up,cable[i+1]-cable[i]);wire.transform.localScale=new Vector3(.027f,Vector3.Distance(cable[i],cable[i+1])*.5f,.027f);wire.GetComponent<Renderer>().sharedMaterial=rubber;Object.DestroyImmediate(wire.GetComponent<Collider>());parts.Add(wire);}
            var keyboard=computer.AddComponent<MokraTerminalKeyboard>();keyboard.screen=screen;var keys=new List<MokraTerminalKeyboard.Key>();string[] rows={"1234567890","QWERTYUIOP","ASDFGHJKL","ZXCVBNM.#-"};
            for(int row=0;row<rows.Length;row++)for(int col=0;col<rows[row].Length;col++){var key=Box("Key "+rows[row][col],new Vector3(-.68f+col*.14f+row*.025f,-.665f,-.23f-row*.105f),new Vector3(.12f,.05f,.1f),trim);keys.Add(new MokraTerminalKeyboard.Key{collider=key.GetComponent<Collider>(),value=rows[row][col].ToString()});}
            string[] functions={"HOME","BACK","ENTER"," "};for(int i=0;i<functions.Length;i++){var key=Box("Control "+functions[i],new Vector3(-.63f+i*.42f,-.665f,-.65f),new Vector3(.38f,.05f,.1f),rubber);keys.Add(new MokraTerminalKeyboard.Key{collider=key.GetComponent<Collider>(),value=functions[i]});}
            string[] commands={"UP","DOWN","LEFT","RIGHT","OPTION1","OPTION2","OPTION3"};for(int i=0;i<commands.Length;i++){var key=Box("Control "+commands[i],new Vector3(.94f,-.665f,-.12f-(i%4)*.14f),new Vector3(.17f,.05f,.11f),trim);if(i>=4)key.transform.localPosition=new Vector3(-.95f,-.665f,-.12f-(i-4)*.14f);keys.Add(new MokraTerminalKeyboard.Key{collider=key.GetComponent<Collider>(),value=commands[i]});}
            var font=AssetDatabase.LoadAssetAtPath<Font>("Assets/Mokra/Resources/MokraTerminalPixel.fontsettings")??AssetDatabase.LoadAssetAtPath<Font>("Assets/Mokra/Resources/MokraTerminalTypeface.ttf");
            foreach(var key in keys){if(key.value==" ")continue;var label=new GameObject("Key legend");label.transform.SetParent(key.collider.transform,false);label.transform.localPosition=new Vector3(0,.52f,0);label.transform.localRotation=Quaternion.Euler(90,0,0);label.transform.localScale=new Vector3(1/key.collider.transform.localScale.x,1/key.collider.transform.localScale.z,1/key.collider.transform.localScale.y);var text=label.AddComponent<TextMesh>();text.font=font;text.fontSize=font.dynamic?48:0;text.characterSize=key.value.StartsWith("OPTION")?.003f:key.value.Length>1?.006f:.012f;text.anchor=TextAnchor.MiddleCenter;text.text=key.value;text.color=new Color(.82f,.84f,.82f);var renderer=text.GetComponent<MeshRenderer>();renderer.sharedMaterial=font.material;renderer.shadowCastingMode=ShadowCastingMode.Off;GameObjectUtility.SetStaticEditorFlags(label,0);}
            keyboard.keys=keys.ToArray();
            var cap=MokraRetroAssets.Keycap();for(int i=0;i<keys.Count;i++){keys[i].collider.GetComponent<MeshFilter>().sharedMesh=cap;keys[i].collider.isTrigger=true;var contact=keys[i].collider.gameObject.AddComponent<MokraTerminalKey>();contact.keyboard=keyboard;contact.index=i;}
            var audio=computer.AddComponent<AudioSource>();audio.playOnAwake=false;audio.spatialBlend=1;audio.minDistance=.5f;audio.maxDistance=5;audio.clip=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Mokra/Mokra OS/Audio/Keypress.wav");keyboard.sound=audio;
            var tags=new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);var list=tags.FindProperty("tags");if(!Enumerable.Range(0,list.arraySize).Any(i=>list.GetArrayElementAtIndex(i).stringValue=="FC")){list.InsertArrayElementAtIndex(list.arraySize);list.GetArrayElementAtIndex(list.arraySize-1).stringValue="FC";tags.ApplyModifiedProperties();}
            var binding=Object.FindObjectOfType<MokraTrackedAvatarBinding>();foreach(string side in new[]{"L","R"}){var bone=binding.avatar.GetComponentsInChildren<Transform>(true).First(t=>t.name=="Index3."+side);var finger=bone.Find("FC");if(!finger){finger=new GameObject("FC").transform;finger.SetParent(bone,false);finger.gameObject.tag="FC";finger.gameObject.layer=2;var collider=finger.gameObject.AddComponent<SphereCollider>();collider.isTrigger=true;var body=finger.gameObject.AddComponent<Rigidbody>();body.isKinematic=true;body.useGravity=false;}var sphere=finger.GetComponent<SphereCollider>();var scale=finger.lossyScale;sphere.radius=.014f/Mathf.Max(.0001f,Mathf.Max(Mathf.Abs(scale.x),Mathf.Max(Mathf.Abs(scale.y),Mathf.Abs(scale.z))));}

            foreach(var material in new[]{shell,trim,rubber,frame,desk}){
                var items=parts.Where(p=>!p.name.StartsWith("Key ")&&!p.name.StartsWith("Control ")&&p.GetComponent<Renderer>()&&p.GetComponent<Renderer>().sharedMaterial==material).ToArray();var mesh=new Mesh();mesh.CombineMeshes(items.Select(p=>new CombineInstance{mesh=p.GetComponent<MeshFilter>().sharedMesh,transform=computer.transform.worldToLocalMatrix*p.transform.localToWorldMatrix}).ToArray());Unwrapping.GenerateSecondaryUVSet(mesh);string path="Assets/Mokra/Mokra OS/Prefabs/"+material.name+".asset";var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(existing){EditorUtility.CopySerialized(mesh,existing);Object.DestroyImmediate(mesh);mesh=existing;}else AssetDatabase.CreateAsset(mesh,path);
                var visual=new GameObject(material.name);visual.transform.SetParent(computer.transform,false);visual.AddComponent<MeshFilter>().sharedMesh=mesh;visual.AddComponent<MeshRenderer>().sharedMaterial=material;GameObjectUtility.SetStaticEditorFlags(visual,StaticEditorFlags.BatchingStatic|StaticEditorFlags.ContributeGI|StaticEditorFlags.OccludeeStatic);
                foreach(var item in items){Object.DestroyImmediate(item.GetComponent<MeshRenderer>());Object.DestroyImmediate(item.GetComponent<MeshFilter>());}
            }
            screen.canvas.GetComponent<RectTransform>().sizeDelta=MokraWardrobe.ScreenPixels;screen.canvas.transform.localScale=Vector3.one*.00116f;screen.canvas.transform.localPosition=new Vector3(0,0,-.105f);MokraCompleteSetup.SaveLocalPlayer(Object.FindObjectOfType<MokraTrackedAvatarBinding>(),screen.services,screen);PrefabUtility.SaveAsPrefabAsset(root.gameObject,"Assets/Mokra/Mokra OS/Prefabs/Mokra Spawn Screen.prefab");EditorSceneManager.MarkSceneDirty(root.gameObject.scene);EditorSceneManager.SaveOpenScenes();AssetDatabase.SaveAssets();MokraTMPUpgrade.Install();File.WriteAllText("Logs/MokraPhysicalTerminal.txt","Installed physical monitor, recessed screen, keyboard, ventilation, supports and cabinet. Existing runtime services and IDs preserved.");
        }
        static Material Material(string name,Color color){string path="Assets/Mokra/Mokra OS/Prefabs/"+name+".mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);if(!mat){mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(mat,path);}mat.SetColor("_BaseColor",color);mat.SetColor("_EmissionColor",color*.2f);mat.EnableKeyword("_EMISSION");mat.enableInstancing=true;EditorUtility.SetDirty(mat);return mat;}
        #endregion
    }
}


