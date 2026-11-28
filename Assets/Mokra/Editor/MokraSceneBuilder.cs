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
            var floor=Cube("Floor",new Vector3(0,-.25f,0),new Vector3(24,.5f,24),Color.gray);
            NavStatic(floor);
            for(int i=0;i<4;i++) {
                bool x=i<2;
                float side=i%2==0?12:-12;
                NavStatic(Cube("Wall",x?new Vector3(side,1.5f,0):new Vector3(0,1.5f,side),x?new Vector3(.5f,3,24):new Vector3(24,3,.5f),Color.gray));
            }
            NavStatic(Cube("Divider",new Vector3(0,1,-2),new Vector3(8,2,.5f),new Color(.22f,.23f,.26f)));
            NavStatic(Cube("Divider",new Vector3(4,1,4),new Vector3(.5f,2,6),new Color(.22f,.23f,.26f)));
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
            ai.patrol=new[]{Point("Patrol A",new Vector3(8,0,8)),Point("Patrol B",new Vector3(-8,0,8)),Point("Patrol C",new Vector3(8,0,-8)),Point("Patrol D",new Vector3(-8,0,-4))};
            var round=new GameObject("Round").AddComponent<MokraRound>();round.player=p;round.monster=ai;ai.round=round;
            round.progress=round.gameObject.AddComponent<MokraProgress>();p.gameObject.AddComponent<MokraInventory>();
            round.scrapPrefabs=new[]{MakeScrap("Common",20,Color.gray),MakeScrap("Rare",45,new Color(.25f,.65f,.9f)),MakeScrap("Legendary",80,new Color(.9f,.65f,.15f))};
            round.spawnPoints=new[]{Point("Scrap A",new Vector3(-7.7f,1.05f,-7.4f)),Point("Scrap B",new Vector3(-4,.6f,4)),Point("Scrap C",new Vector3(7,.6f,6)),Point("Scrap D",new Vector3(9,.6f,-4)),Point("Scrap E",new Vector3(-8,.6f,7))};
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