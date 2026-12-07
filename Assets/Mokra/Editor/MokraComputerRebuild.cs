using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;
using Object=UnityEngine.Object;

namespace Mokra {
    [InitializeOnLoad]
    public static class MokraComputerRebuild {
        const string Folder="Assets/Mokra/Mokra OS/Desktop Hardware";
        static MokraComputerRebuild(){EditorApplication.update+=Poll;}
        static void Poll(){
            if(EditorApplication.isCompiling||EditorApplication.isPlayingOrWillChangePlaymode||!File.Exists("Logs/MokraRebuildComputer.request"))return;
            File.Delete("Logs/MokraRebuildComputer.request");
            try{Build();MokraComputerChecks.Run();if(File.Exists("Logs/MokraComputer.error"))File.Delete("Logs/MokraComputer.error");}catch(Exception e){File.WriteAllText("Logs/MokraComputer.error",e.ToString());Debug.LogException(e);}
        }
        static Material Material(string name,Color color,float smoothness=.22f){
            string path=Folder+"/"+name+".mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!mat){mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(mat,path);}
            mat.SetColor("_BaseColor",color);mat.SetFloat("_Smoothness",smoothness);mat.SetTexture("_BaseMap",null);mat.SetFloat("_Metallic",0);mat.EnableKeyword("_EMISSION");mat.SetColor("_EmissionColor",color*.65f);EditorUtility.SetDirty(mat);return mat;
        }
        static Vector3[] Ring(float x,float y,float z,float clip)=>new[]{new Vector3(-x+clip,y,z),new Vector3(x-clip,y,z),new Vector3(x,y-clip,z),new Vector3(x,-y+clip,z),new Vector3(x-clip,-y,z),new Vector3(-x+clip,-y,z),new Vector3(-x,-y+clip,z),new Vector3(-x,y-clip,z)};
        // Closed convex mesh. Each face is explicitly oriented away from its centre.
        static Mesh Solid(string name,List<Vector3[]> rings,bool key){
            var vertices=new List<Vector3>();var triangles=new List<int>();
            void Face(Vector3 a,Vector3 b,Vector3 c){
                if(key){a=Quaternion.Euler(90,0,0)*a;b=Quaternion.Euler(90,0,0)*b;c=Quaternion.Euler(90,0,0)*c;}
                if(Vector3.Dot(Vector3.Cross(b-a,c-a),(a+b+c)/3)<0){var swap=b;b=c;c=swap;}
                int start=vertices.Count;vertices.Add(a);vertices.Add(b);vertices.Add(c);triangles.AddRange(new[]{start,start+1,start+2});
            }
            for(int j=0;j<rings.Count-1;j++)for(int i=0;i<8;i++){int n=(i+1)%8;Face(rings[j][i],rings[j][n],rings[j+1][n]);Face(rings[j][i],rings[j+1][n],rings[j+1][i]);}
            foreach(var ring in new[]{rings[0],rings[rings.Count-1]})for(int i=1;i<7;i++)Face(ring[0],ring[i],ring[i+1]);
            var mesh=new Mesh{name=name};mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
            string path=Folder+"/"+name+".asset";var old=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(old){EditorUtility.CopySerialized(mesh,old);Object.DestroyImmediate(mesh);return old;}AssetDatabase.CreateAsset(mesh,path);return mesh;
        }
        static Mesh Bevel(string name,Vector3 size,float b)=>Solid(name,new List<Vector3[]>{Ring(size.x/2-b,size.y/2-b,-size.z/2,b),Ring(size.x/2,size.y/2,-size.z/2+b,b),Ring(size.x/2,size.y/2,size.z/2-b,b),Ring(size.x/2-b,size.y/2-b,size.z/2,b)},false);
        static GameObject Part(string name,Transform parent,Vector3 at,Mesh mesh,Material material,bool collision=false){
            var go=new GameObject(name);Undo.RegisterCreatedObjectUndo(go,"Create computer part");go.transform.SetParent(parent,false);go.transform.localPosition=at;
            go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=material;
            if(collision){var box=go.AddComponent<BoxCollider>();box.center=mesh.bounds.center;box.size=mesh.bounds.size;}
            return go;
        }
        static void Label(Transform parent,string text,Vector3 at,Vector2 size,float fontSize,bool top=false){
            var go=new GameObject("Legend "+text);go.transform.SetParent(parent,false);go.transform.localPosition=at;go.transform.localRotation=top?Quaternion.Euler(90,0,0):Quaternion.identity;
            var label=go.AddComponent<TextMeshPro>();label.font=Resources.Load<TMP_FontAsset>("MokraTerminalTMP");label.text=text;label.fontSize=20;label.enableAutoSizing=false;label.alignment=TextAlignmentOptions.Center;label.color=new Color(.85f,.87f,.89f);label.rectTransform.sizeDelta=new Vector2(1000,100);label.enableWordWrapping=false;label.ForceMeshUpdate(true,true);
            var bounds=label.textBounds;float fit=Mathf.Min(size.x/Mathf.Max(.0001f,bounds.size.x),size.y/Mathf.Max(.0001f,bounds.size.y));label.transform.localScale=Vector3.one*fit;
        }
        [MenuItem("Mokra/Computer/Rebuild monitor and keyboard")]
        public static void Build(){
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Stop Play mode before rebuilding.");
            var scene=SceneManager.GetActiveScene();if(scene.path!=MokraLocomotionBuild.MainScene)throw new InvalidOperationException("Open MainUPDATED before rebuilding its computer.");
            if(!AssetDatabase.IsValidFolder(Folder))AssetDatabase.CreateFolder("Assets/Mokra/Mokra OS","Desktop Hardware");
            var screen=scene.GetRootGameObjects().Single(g=>g.name=="Mokra Spawn Screen").GetComponent<MokraWardrobe>();
            var desk=scene.GetRootGameObjects().Single(g=>g.name=="Cube (4)").GetComponent<Renderer>();
            if(!screen.canvas)throw new InvalidOperationException("The desk controller needs its existing canvas.");
            Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Rebuild desktop computer");
            foreach(Transform old in screen.transform.Cast<Transform>().ToArray())if(old.name=="Desktop computer")Undo.DestroyObjectImmediate(old.gameObject);else if(old.name=="Compact industrial computer"||old.name=="Industrial computer"){Undo.RecordObject(old.gameObject,"Archive old hardware");old.gameObject.SetActive(false);}
            Undo.RecordObject(screen.transform,"Place desktop computer");screen.transform.SetPositionAndRotation(new Vector3(desk.bounds.center.x,desk.bounds.max.y+.004f,desk.bounds.center.z+.045f),Quaternion.identity);
            var root=new GameObject("Desktop computer");Undo.RegisterCreatedObjectUndo(root,"Create desktop computer");root.transform.SetParent(screen.transform,false);
            var graphite=Material("Graphite polymer",new Color(.055f,.06f,.07f));var bezel=Material("Bezel charcoal",new Color(.025f,.028f,.033f));var keys=Material("Keycap charcoal",new Color(.12f,.13f,.145f));var function=Material("Function keys",new Color(.21f,.22f,.24f));var glass=Material("Powered-off black glass",Color.black,.45f);var metal=Material("Stand steel",new Color(.16f,.17f,.19f),.35f);
            Part("Solid monitor cabinet",root.transform,new Vector3(0,.42f,.18f),Bevel("Monitor cabinet",new Vector3(.62f,.48f,.26f),.016f),graphite,true);
            var frame=new GameObject("Raised screen bezel").transform;frame.SetParent(root.transform,false);frame.localPosition=new Vector3(0,.42f,.034f);
            Part("Top bezel",frame,new Vector3(0,.218f,0),Bevel("Horizontal bezel",new Vector3(.62f,.044f,.035f),.006f),bezel);
            Part("Bottom bezel",frame,new Vector3(0,-.218f,0),AssetDatabase.LoadAssetAtPath<Mesh>(Folder+"/Horizontal bezel.asset"),bezel);
            for(int side=-1;side<=1;side+=2)Part("Side bezel",frame,new Vector3(side*.285f,0,0),Bevel("Vertical bezel",new Vector3(.05f,.399f,.035f),.005f),bezel);
            Part("Black glass display",root.transform,new Vector3(0,.42f,.040f),Bevel("Black screen glass",new Vector3(.518f,.390f,.008f),.001f),glass);
            Part("Monitor neck",root.transform,new Vector3(0,.12f,.19f),Bevel("Monitor neck",new Vector3(.09f,.18f,.08f),.009f),metal,true);
            Part("Weighted monitor foot",root.transform,new Vector3(0,.018f,.15f),Bevel("Monitor foot",new Vector3(.29f,.036f,.23f),.009f),graphite,true);
            Label(root.transform,"M O K R A",new Vector3(0,.202f,.014f),new Vector2(.12f,.018f),1.2f);
            for(int i=0;i<9;i++)Part("Rear ventilation slot",root.transform,new Vector3(-.16f+i*.04f,.54f,.313f),Bevel("Vent slot",new Vector3(.017f,.10f,.004f),.001f),bezel);
            Part("Power button",root.transform,new Vector3(.267f,.203f,.011f),Bevel("Power button",new Vector3(.025f,.012f,.009f),.002f),metal);
            var fill=new GameObject("Keyboard task light");fill.transform.SetParent(root.transform,false);fill.transform.localPosition=new Vector3(0,.8f,-.26f);fill.transform.localRotation=Quaternion.Euler(90,0,0);var light=fill.AddComponent<Light>();light.type=LightType.Spot;light.spotAngle=75;light.innerSpotAngle=45;light.range=1.4f;light.intensity=.55f;light.shadows=LightShadows.None;
            var deck=new GameObject("Mechanical keyboard");deck.transform.SetParent(root.transform,false);deck.transform.localPosition=new Vector3(0,.038f,-.26f);deck.transform.localRotation=Quaternion.Euler(-6,0,0);
            Part("Solid keyboard chassis",deck.transform,new Vector3(0,-.014f,0),Bevel("Keyboard chassis",new Vector3(.72f,.032f,.263f),.009f),graphite,true);
            var keyboard=deck.AddComponent<MokraTerminalKeyboard>();keyboard.screen=screen;keyboard.travel=.003f;keyboard.releaseSpeed=.04f;keyboard.contactInset=0;keyboard.cooldown=.12f;
            keyboard.sound=deck.AddComponent<AudioSource>();keyboard.sound.spatialBlend=1;keyboard.sound.minDistance=.3f;keyboard.sound.maxDistance=4;keyboard.sound.playOnAwake=false;keyboard.sound.clip=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Mokra/Mokra OS/Audio/Keypress.wav");
            var list=new List<MokraTerminalKeyboard.Key>();
            string[][] rows={new[]{"ESC:1","1:1","2:1","3:1","4:1","5:1","6:1","7:1","8:1","9:1","0:1","-:1","=:1","BACK:2"},new[]{"TAB:1.5","Q:1","W:1","E:1","R:1","T:1","Y:1","U:1","I:1","O:1","P:1","[:1","]:1","\\:1.5"},new[]{"CAPS:1.75","A:1","S:1","D:1","F:1","G:1","H:1","J:1","K:1","L:1",";:1","':1","ENTER:2.25"},new[]{"SHIFT:2.25","Z:1","X:1","C:1","V:1","B:1","N:1","M:1",",:1",".:1","/:1","SHIFT:2.75"},new[]{"HOME:1.5","LEFT:1","DOWN:1"," :8","RIGHT:1","UP:1","ESC:1.5"}};
            for(int row=0;row<rows.Length;row++){
                float cursor=-15*.044f/2;
                foreach(string token in rows[row]){
                    int split=token.LastIndexOf(':');string value=token.Substring(0,split);float units=float.Parse(token.Substring(split+1),System.Globalization.CultureInfo.InvariantCulture);float width=units*.044f-.004f;
                    string meshName="Closed keycap "+units.ToString("0.00",System.Globalization.CultureInfo.InvariantCulture);
                    var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(Folder+"/"+meshName+".asset");if(!mesh)mesh=Solid(meshName,new List<Vector3[]>{Ring(width/2,.019f,.008f,.003f),Ring(width/2-.003f,.016f,-.008f,.003f)},true);
                    var key=Part("Key "+(value==" "?"SPACE":value),deck.transform,new Vector3(cursor+units*.044f/2,.009f,.09f-row*.045f),mesh,value.Length>1?function:keys);
                    var collider=key.AddComponent<BoxCollider>();collider.center=new Vector3(0,.004f,0);collider.size=new Vector3(width,.018f,.036f);collider.isTrigger=true;
                    var relay=key.AddComponent<MokraTerminalKey>();relay.keyboard=keyboard;relay.index=list.Count;list.Add(new MokraTerminalKeyboard.Key{collider=collider,value=value});
                    Label(key.transform,value==" "?"SPACE":value,new Vector3(0,.0086f,0),new Vector2(width-.012f,value.Length>1||value==" "?.010f:.014f),value.Length>1?1.3f:2, true);cursor+=units*.044f;
                }
            }
            keyboard.keys=list.ToArray();
            Undo.RecordObject(screen.canvas.transform,"Fit UI into monitor");var rect=(RectTransform)screen.canvas.transform;rect.sizeDelta=MokraWardrobe.ScreenPixels;rect.localPosition=new Vector3(0,.42f,.0345f);rect.localRotation=Quaternion.identity;rect.localScale=Vector3.one*.000425f;screen.canvas.enabled=false;
            var power=screen.GetComponent<MokraMonitorPower>();if(!power)power=Undo.AddComponent<MokraMonitorPower>(screen.gameObject);power.screen=screen.canvas;
            InstallFingers(scene);
            var player=screen.player;if(!player)player=Object.FindObjectOfType<MokraPlayer>();
            var menu=player.GetComponent<MokraOSMenu>();if(!menu)menu=Undo.AddComponent<MokraOSMenu>(player.gameObject);Undo.RecordObject(menu,"Connect mini menu");menu.player=player;menu.template=screen;menu.services=screen.services;
            Physics.SyncTransforms();Undo.CollapseUndoOperations(group);EditorSceneManager.MarkSceneDirty(scene);AssetDatabase.SaveAssets();Selection.activeGameObject=root;
            if(SceneView.lastActiveSceneView)SceneView.lastActiveSceneView.LookAtDirect(screen.transform.position+Vector3.up*.30f,Quaternion.Euler(22,0,0),.58f);
        }
        static void InstallFingers(Scene scene){
            var binding=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<MokraTrackedAvatarBinding>()).First(b=>b.avatar&&b.proxy);
            foreach(string side in new[]{"L","R"})foreach(string digit in new[]{"Index","Grip","Thumb"}){
                string boneName=digit+(digit=="Thumb"?"2.":"3.")+side;
                var bone=binding.avatar.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name==boneName);if(!bone)throw new InvalidOperationException("Missing fingertip bone: "+boneName);
                var prior=bone.GetComponentsInChildren<Collider>(true).FirstOrDefault(c=>c.CompareTag("FC"));GameObject go;
                if(prior)go=prior.gameObject;else{go=new GameObject("FC "+digit);Undo.RegisterCreatedObjectUndo(go,"Add fingertip contact");go.transform.SetParent(bone,false);}
                Undo.RecordObject(go,"Configure fingertip");go.name="FC "+digit;go.tag="FC";go.layer=2;
                Undo.RecordObject(go.transform,"Position fingertip contact");var end=bone.Find(boneName+"_end");if(end)go.transform.position=end.position;
                var sphere=go.GetComponent<SphereCollider>();if(!sphere)sphere=Undo.AddComponent<SphereCollider>(go);Undo.RecordObject(sphere,"Size finger contact");sphere.isTrigger=true;sphere.enabled=true;var scale=go.transform.lossyScale;sphere.radius=.009f/Mathf.Max(.0001f,Mathf.Max(Mathf.Abs(scale.x),Mathf.Max(Mathf.Abs(scale.y),Mathf.Abs(scale.z))));
                var body=go.GetComponent<Rigidbody>();if(!body)body=Undo.AddComponent<Rigidbody>(go);body.isKinematic=true;body.useGravity=false;
                var local=go.GetComponent<MokraLocalFinger>();if(!local)local=Undo.AddComponent<MokraLocalFinger>(go);local.owner=binding;local.left=side=="L";
            }
        }
    }
}
