using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace Mokra {
    public static class MokraSceneBuilder {
        const string folder="Assets/Mokra/Generated";
        [MenuItem("Mokra/Generate Test Map")]
        public static void Build() {
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if(!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/Mokra","Generated");
            MokraTextureLab.Generate();
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var floor=Cube("Floor",new Vector3(0,-.25f,0),new Vector3(120,.5f,96),Color.gray);
            NavStatic(floor);
            for(int i=0;i<4;i++) {
                bool x=i<2;
                float side=i%2==0?(x?60:48):(x?-60:-48);
                NavStatic(Cube("Wall",x?new Vector3(side,3,0):new Vector3(0,3,side),x?new Vector3(.5f,6,96):new Vector3(120,6,.5f),Color.gray));
            }
            NavStatic(Cube("Divider",new Vector3(0,1,-2),new Vector3(8,2,.5f),new Color(.22f,.23f,.26f)));
            NavStatic(Cube("Divider",new Vector3(4,1,4),new Vector3(.5f,2,6),new Color(.22f,.23f,.26f)));
            BuildIndustrial();
            var player=new GameObject("Player");
            player.layer=2;player.transform.position=new Vector3(-8,.05f,-8);
            var body=player.AddComponent<CapsuleCollider>();body.height=1.7f;body.center=new Vector3(0,.85f,0);body.radius=.28f;
            player.AddComponent<Rigidbody>();
            var p=player.AddComponent<MokraPlayer>();p.handSurfaces=1;
            p.head=Child(player,"Head",new Vector3(0,1.6f,0));p.head.gameObject.AddComponent<Camera>();p.head.gameObject.AddComponent<AudioListener>();p.head.gameObject.tag="MainCamera";
            p.leftHand=Child(player,"Left Hand",new Vector3(-.3f,1.05f,.45f));
            p.rightHand=Child(player,"Right Hand",new Vector3(.3f,1.05f,.45f));
            var monster=GameObject.CreatePrimitive(PrimitiveType.Capsule);
            monster.name="AI";monster.transform.position=new Vector3(8,.05f,8);
            Object.DestroyImmediate(monster.GetComponent<Collider>());
            var agent=monster.AddComponent<NavMeshAgent>();agent.radius=.35f;agent.height=2;agent.baseOffset=0;
            var ai=monster.AddComponent<MonsterBrain>();ai.target=player.transform;ai.eyes=Child(monster,"Eyes",new Vector3(0,1,.35f));
            ai.patrol=new[]{Point("Patrol A",new Vector3(8,0,8)),Point("Patrol B",new Vector3(-8,0,8)),Point("Patrol C",new Vector3(8,0,-8)),Point("Patrol D",new Vector3(-8,0,-4)),Point("Warehouse",new Vector3(-35,0,25)),Point("Service",new Vector3(35,0,25)),Point("Shop",new Vector3(35,0,-25))};
            var round=new GameObject("Round").AddComponent<MokraRound>();round.player=p;round.monster=ai;ai.round=round;
            round.progress=round.gameObject.AddComponent<MokraProgress>();p.gameObject.AddComponent<MokraInventory>();
            round.scrapPrefabs=new[]{MakeScrap("Common",20,Color.gray),MakeScrap("Rare",45,new Color(.25f,.65f,.9f)),MakeScrap("Legendary",80,new Color(.9f,.65f,.15f))};
            round.spawnPoints=new[]{Point("Scrap A",new Vector3(-7.7f,1.05f,-7.4f)),Point("Scrap B",new Vector3(-4,.6f,4)),Point("Scrap C",new Vector3(7,.6f,6)),Point("Scrap D",new Vector3(9,.6f,-4)),Point("Scrap E",new Vector3(-8,.6f,7)),Point("Warehouse Scrap",new Vector3(-35,.6f,25)),Point("Service Scrap",new Vector3(35,.6f,25)),Point("Shop Scrap",new Vector3(35,.6f,-25))};
            var extraction=Cube("Extraction",new Vector3(-8,.75f,-10),new Vector3(3,1.5f,2),new Color(.15f,.8f,.4f));extraction.GetComponent<Collider>().isTrigger=true;extraction.GetComponent<Renderer>().enabled=false;extraction.AddComponent<ExtractionZone>().round=round;
            Cube("Extraction Marker",new Vector3(-8,.025f,-10),new Vector3(3,.05f,2),new Color(.15f,.8f,.4f)).GetComponent<Collider>().enabled=false;
            var water=Cube("Water",new Vector3(0,.15f,7),new Vector3(6,.3f,5),new Color(.12f,.35f,.65f));water.GetComponent<Collider>().isTrigger=true;water.AddComponent<SplashZone>();
            var course=new GameObject("Survival Course").AddComponent<SurvivalCourse>();
            course.round=round;round.survival=course;
            course.startPoint=Point("Survival Start",new Vector3(-4,.1f,7));
            var platforms=new System.Collections.Generic.List<SinkingPlatform>();
            for(int i=0;i<4;i++){
                var tile=Cube("Sinking Platform",new Vector3(-2.4f+i*1.6f,.4f,7),new Vector3(1.35f,.2f,1.8f),Color.gray);
                tile.AddComponent<Rigidbody>().isKinematic=true;
                platforms.Add(tile.AddComponent<SinkingPlatform>());
            }
            course.platforms=platforms.ToArray();
            var waterGate=water.AddComponent<SurvivalGate>();waterGate.course=course;waterGate.water=true;
            var finish=Cube("Finish Gate",new Vector3(4.3f,1,7),new Vector3(1,2,2),Color.green);
            finish.GetComponent<Collider>().isTrigger=true;finish.GetComponent<Renderer>().enabled=false;finish.AddComponent<SurvivalGate>().course=course;
            var ore=Cube("Ore Node",new Vector3(-6,.5f,4),Vector3.one,Color.yellow);
            ore.GetComponent<Collider>().isTrigger=true;
            var mining=ore.AddComponent<MokraOre>();mining.player=p;mining.reward=round.scrapPrefabs[2];round.ores=new[]{mining};
            var card=Cube("Access Card",new Vector3(-5,.3f,-8),new Vector3(.2f,.05f,.3f),Color.cyan);
            card.GetComponent<Collider>().isTrigger=true;
            var pickup=card.AddComponent<MokraAccess>();
            var doorRoot=new GameObject("Vault Door");doorRoot.transform.position=new Vector3(8,0,0);
            var trigger=doorRoot.AddComponent<BoxCollider>();trigger.isTrigger=true;trigger.center=Vector3.up;trigger.size=new Vector3(3,2,3);
            var panel=Cube("Vault Panel",new Vector3(8,1.3f,0),new Vector3(2,2.6f,.25f),Color.gray);
            panel.transform.SetParent(doorRoot.transform,true);panel.AddComponent<Rigidbody>().isKinematic=true;
            var door=doorRoot.AddComponent<MokraDoor>();door.panel=panel.transform;door.locked=true;
            var reader=Cube("Card Reader",new Vector3(8,1,-1.4f),new Vector3(.3f,.3f,.3f),Color.cyan);
            reader.GetComponent<Collider>().isTrigger=true;
            var access=reader.AddComponent<MokraAccess>();access.reader=true;access.door=door;access.status=reader.GetComponent<Renderer>();round.access=new[]{pickup,access};
            RenderSettings.ambientLight=new Color(.12f,.13f,.17f);
            var light=new GameObject("Light").AddComponent<Light>();light.type=LightType.Directional;light.intensity=.15f;light.transform.rotation=Quaternion.Euler(50,-30,0);
            for(int x=-8;x<=8;x+=8)for(int z=-8;z<=8;z+=8){
                var lamp=new GameObject("Hall Light").AddComponent<Light>();lamp.transform.position=new Vector3(x,2.65f,z);
                lamp.type=LightType.Point;lamp.range=8;lamp.intensity=1.5f;lamp.color=new Color(.7f,.8f,1);
                if(x==0)lamp.gameObject.AddComponent<AtmosphereLight>();
            }
            var torch=Child(p.rightHand.gameObject,"Flashlight",Vector3.zero).gameObject.AddComponent<Light>();
            torch.type=LightType.Spot;torch.range=14;torch.spotAngle=50;torch.intensity=3;
            p.gameObject.AddComponent<MokraFlashlight>().beam=torch;
            var noise=Cube("Noise Zone",new Vector3(-4,.05f,-4),new Vector3(2,.1f,2),new Color(.6f,.35f,.15f));
            noise.GetComponent<Collider>().isTrigger=true;noise.AddComponent<MokraNoiseTrigger>();
            EditorSceneManager.SaveScene(scene,folder+"/TestMap.unity");
            UnityEditor.AI.NavMeshBuilder.BuildNavMesh();
            EditorSceneManager.SaveScene(scene);
            EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(scene.path,true)};
            AssetDatabase.SaveAssets();
        }
        static void BuildIndustrial() {
            var concrete=new Color(.65f,.64f,.6f);
            var steel=new Color(.19f,.21f,.23f);
            var amber=new Color(.85f,.48f,.09f);
            var green=new Color(.08f,.25f,.19f);
            var root=new GameObject("Industrial Facility");
            GameObject Part(string n,Vector3 p,Vector3 size,Color c,bool solid=true) {
                var go=Cube(n,p,size,c);go.transform.SetParent(root.transform,true);
                if(solid) NavStatic(go);else Object.DestroyImmediate(go.GetComponent<Collider>());
                return go;
            }
            Part("Concrete Ceiling",new Vector3(0,6.2f,0),new Vector3(120,.4f,96),concrete);
            for(int x=-48;x<=48;x+=16) for(int z=-40;z<=40;z+=16) {
                if(Mathf.Abs(x)>10 || Mathf.Abs(z)>12) {
                    Part("Support Column",new Vector3(x,3,z),new Vector3(1.2f,6,1.2f),concrete);
                    Part("Column Base",new Vector3(x,.18f,z),new Vector3(1.35f,.36f,1.35f),steel);
                }
                Part("Ceiling Fixture",new Vector3(x+4,5.93f,z),new Vector3(2,.12f,1),steel,false);
                Part("Diffuser",new Vector3(x+4,5.85f,z),new Vector3(1.75f,.04f,.8f),Color.white,false);
                var light=new GameObject("Facility Baked Light").AddComponent<Light>();
                light.transform.SetParent(root.transform);light.transform.position=new Vector3(x+4,5.65f,z);
                light.type=LightType.Point;light.lightmapBakeType=LightmapBakeType.Baked;light.range=14;light.intensity=2;light.color=new Color(1,.91f,.76f);light.shadows=LightShadows.None;
            }
            for(int side=-1;side<=1;side+=2) {
                for(int z=-32;z<=32;z+=16) {
                    float x=side*22;
                    Part("Room Partition",new Vector3(x,2.5f,z),new Vector3(.5f,5,10),concrete);
                    Part("Dark Wall Trim",new Vector3(x,.65f,z),new Vector3(.6f,1.3f,10),steel);
                    Part("Overhead Beam",new Vector3(x,5.5f,z+8),new Vector3(1,1,6),concrete);
                }
                Part("Service Pipe",new Vector3(side*45,5.25f,0),new Vector3(.45f,.45f,80),green);
            }
            for(int i=0;i<6;i++) {
                float x=-51+i*5;
                for(int z=21;z<=37;z+=8) {
                    for(int y=0;y<3;y++) Part("Warehouse Shelf",new Vector3(x,.25f+y*1.45f,z),new Vector3(3.4f,.16f,1.5f),steel);
                    for(int a=-1;a<=1;a+=2) for(int b=-1;b<=1;b+=2)
                        Part("Rack Upright",new Vector3(x+a*1.6f,2.1f,z+b*.7f),new Vector3(.13f,4.2f,.13f),steel);
                    Part("Storage Crate",new Vector3(x,.85f,z),new Vector3(1.25f,1,1.15f),new Color(.34f,.23f,.15f));
                }
            }
            for(int i=0;i<8;i++) {
                float x=29+i*3.5f;
                Part("Display Pedestal",new Vector3(x,.5f,-34),new Vector3(1.6f,1,1.6f),steel);
                Part("Display Accent",new Vector3(x,1.03f,-34),new Vector3(1.65f,.06f,1.65f),amber,false);
            }
            Part("Showroom Runner",new Vector3(40,.025f,-26),new Vector3(4,.05f,14),steel,false);
            Part("Recycler Housing",new Vector3(40,1.8f,32),new Vector3(5,3.6f,2),green);
            Part("Recycler Screen",new Vector3(39,2.1f,30.95f),new Vector3(1.6f,.85f,.08f),steel,false);
            Part("Recycler Intake",new Vector3(41.3f,2.1f,30.9f),new Vector3(1.5f,1.2f,.1f),steel,false);
            Part("Stash Housing",new Vector3(34,1,32),new Vector3(2,2,2),green);
            Part("Stash Screen",new Vector3(34,1.45f,30.95f),new Vector3(1.5f,.65f,.1f),steel,false);
            void Sign(string label,Vector3 pos) {
                var go=new GameObject(label);go.transform.SetParent(root.transform);go.transform.position=pos;go.transform.rotation=Quaternion.Euler(0,180,0);
                var t=go.AddComponent<TextMesh>();t.text=label;t.anchor=TextAnchor.MiddleCenter;t.alignment=TextAlignment.Center;t.fontSize=80;t.characterSize=.035f;t.color=amber;
            }
            Sign("MOKRA EXCHANGE",new Vector3(40,3.8f,-34));
            Sign("RECYCLER",new Vector3(40,4,31));
            Sign("STASH",new Vector3(34,2.5f,31));
            Sign("STORAGE",new Vector3(-40,4,38));
            Part("Mine Portal Left",new Vector3(-4,2,43),new Vector3(2,4,3),steel);
            Part("Mine Portal Right",new Vector3(4,2,43),new Vector3(2,4,3),steel);
            Part("Mine Portal Lintel",new Vector3(0,4.5f,43),new Vector3(10,1,3),steel);
            Sign("LOWER WORKS",new Vector3(0,4.5f,41.4f));
            foreach(Transform child in root.transform) {
                if(child.GetComponent<MeshRenderer>()) GameObjectUtility.SetStaticEditorFlags(child.gameObject,GameObjectUtility.GetStaticEditorFlags(child.gameObject)|StaticEditorFlags.BatchingStatic|StaticEditorFlags.ContributeGI);
            }
        }
        static Transform Child(GameObject parent,string name,Vector3 pos) {
            var go=new GameObject(name);go.layer=parent.layer;go.transform.SetParent(parent.transform,false);go.transform.localPosition=pos;return go.transform;
        }
        static Transform Point(string name,Vector3 pos) {var go=new GameObject(name);go.transform.position=pos;return go.transform;}
        static void NavStatic(GameObject go) {GameObjectUtility.SetStaticEditorFlags(go,StaticEditorFlags.NavigationStatic);}
        static GameObject Cube(string name,Vector3 pos,Vector3 scale,Color color) {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.transform.position=pos;go.transform.localScale=scale;go.GetComponent<Renderer>().sharedMaterial=MaterialFor(name,color);return go;
        }
        static Material MaterialFor(string name,Color color) {
            var path=folder+"/"+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!m) {m=new Material(Shader.Find("Standard"));AssetDatabase.CreateAsset(m,path);}
            string texture=name=="Floor"?"FloorTile":name=="Wall"?"Concrete":name=="Water"?"Water":name=="Legendary"||name=="Ore Node"?"Gold":name=="Rare"?"Crystal":name=="Sinking Platform"||name=="Vault Panel"?"Steel":name=="Noise Zone"?"HazardStripe":"";
            if(texture!=""){
                var source=AssetDatabase.LoadAssetAtPath<Material>("Assets/Mokra/Textures/Materials/"+texture+".mat");
                if(source)m.CopyPropertiesFromMaterial(source);
                m.color=Color.white;
            }else m.color=color;
            EditorUtility.SetDirty(m);return m;
        }
        static ScrapItem MakeScrap(string name,int value,Color color) {
            var go=Cube(name,Vector3.zero,Vector3.one*.18f,color);
            go.AddComponent<Rigidbody>().mass=.4f;
            var item=go.AddComponent<ScrapItem>();item.value=value;item.rarity=name;
            var prefab=PrefabUtility.SaveAsPrefabAsset(go,folder+"/"+name+".prefab");
            Object.DestroyImmediate(go);
            return prefab.GetComponent<ScrapItem>();
        }
    }
}