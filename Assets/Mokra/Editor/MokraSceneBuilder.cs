using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace Mokra {
    public static class MokraSceneBuilder {
        const string folder="Assets/Mokra/Generated";
        static readonly System.Collections.Generic.Dictionary<string,Material> materials=new System.Collections.Generic.Dictionary<string,Material>();
        [MenuItem("Mokra/Generate Test Map")]
        public static void Build() {
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if(!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/Mokra","Generated");
            MokraTextureLab.EnsureGenerated();
            materials.Clear();
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            for(int x=-90;x<=90;x+=12)for(int z=-MokraAnnexBuilder.HalfDepth+6;z<=MokraAnnexBuilder.HalfDepth-6;z+=12)
                NavStatic(Cube("Floor",new Vector3(x,-.25f,z),new Vector3(12,.5f,12),Color.gray));
            for(int side=-1;side<=1;side+=2) {
                for(int z=-MokraAnnexBuilder.HalfDepth+6;z<=MokraAnnexBuilder.HalfDepth-6;z+=12) NavStatic(Cube("Wall",new Vector3(side*96,2.1f,z),new Vector3(.5f,4.2f,12),Color.gray));
                for(int x=-90;x<=90;x+=12) NavStatic(Cube("Wall",new Vector3(x,2.1f,side*MokraAnnexBuilder.HalfDepth),new Vector3(12,4.2f,.5f),Color.gray));
            }
            var fixtures=new System.Collections.Generic.List<Light>();
            var stations=BuildIndustrial(fixtures);
            var expansion=MokraFacilityExpansion.Build(fixtures);
            var landmarks=MokraLandmarkBuilder.Build(fixtures);
            var annex=MokraAnnexBuilder.Build(fixtures);
            var player=new GameObject("Player");
            player.layer=2;player.transform.position=new Vector3(-8,.05f,-8);
            var body=player.AddComponent<CapsuleCollider>();body.height=1.7f;body.center=new Vector3(0,.85f,0);body.radius=.28f;
            player.AddComponent<Rigidbody>();
            var p=player.AddComponent<MokraPlayer>();p.handSurfaces=1;p.armReach=1.05f;p.handRadius=.075f;p.launchMultiplier=1.15f;
            player.AddComponent<MokraComfort>();player.AddComponent<MokraRecovery>().facilityHalfExtents=new Vector2(98,MokraAnnexBuilder.HalfDepth+2);
            p.head=Child(player,"Head",new Vector3(0,1.6f,0));p.head.gameObject.AddComponent<Camera>();p.head.gameObject.AddComponent<AudioListener>();p.head.gameObject.tag="MainCamera";
            p.leftHand=Child(player,"Left Hand",new Vector3(-.3f,1.05f,.45f));
            p.rightHand=Child(player,"Right Hand",new Vector3(.3f,1.05f,.45f));
            var round=new GameObject("Round").AddComponent<MokraRound>();round.player=p;
            var account=new GameObject("Mokra Account").AddComponent<MokraPlayFab>();
            BuildTerminal(round,account);
            round.stations=stations;foreach(var station in stations)station.round=round;
            round.progress=round.gameObject.AddComponent<MokraProgress>();p.gameObject.AddComponent<MokraInventory>();
            round.scrapPrefabs=new[]{MakeScrap("Common",20,Color.gray),MakeScrap("Rare",45,new Color(.25f,.65f,.9f)),MakeScrap("Legendary",80,new Color(.9f,.65f,.15f))};
            round.spawnPoints=new[]{Point("Scrap A",new Vector3(-7.7f,1.05f,-7.4f)),Point("Scrap B",new Vector3(-4,.6f,4)),Point("Scrap C",new Vector3(7,.6f,6)),Point("Scrap D",new Vector3(9,.6f,-4)),Point("Scrap E",new Vector3(-8,.6f,7)),Point("Warehouse Scrap",new Vector3(-35,.6f,25)),Point("Service Scrap",new Vector3(35,.6f,25)),Point("Shop Scrap",new Vector3(35,.6f,-25))};
            var spawns=new System.Collections.Generic.List<Transform>(round.spawnPoints);spawns.AddRange(expansion);spawns.AddRange(landmarks);spawns.AddRange(annex);round.spawnPoints=spawns.ToArray();
            round.roundLength=420;round.scoreGoal=200;round.mode=MokraRound.Mode.Explore;
            AddSupply(round,new Vector3(-8,0,-8));AddSupply(round,new Vector3(36,0,27));AddSupply(round,new Vector3(-76,0,0));AddSupply(round,new Vector3(76,0,0));AddSupply(round,new Vector3(0,0,-58));
            foreach(var checkpoint in MokraAnnexBuilder.Checkpoints)AddSupply(round,checkpoint);
            var extraction=Cube("Extraction",new Vector3(-8,.75f,-10),new Vector3(3,1.5f,2),new Color(.15f,.8f,.4f));extraction.GetComponent<Collider>().isTrigger=true;extraction.GetComponent<Renderer>().enabled=false;extraction.AddComponent<ExtractionZone>().round=round;
            var extractFrame=Cube("Extraction Threshold",new Vector3(-8,.035f,-9),new Vector3(3,.07f,.18f),Color.gray);extractFrame.GetComponent<Collider>().enabled=false;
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
            ore.GetComponent<Renderer>().enabled=false;
            for(int i=0;i<5;i++){
                var chunk=GameObject.CreatePrimitive(PrimitiveType.Sphere);chunk.name="Mineral Deposit";chunk.transform.SetParent(ore.transform,false);
                float a=i*2.39996f;chunk.transform.localPosition=new Vector3(Mathf.Cos(a)*.28f,-.23f+i*.04f,Mathf.Sin(a)*.28f);
                chunk.transform.localScale=new Vector3(.45f,.48f,.38f);chunk.transform.localRotation=Quaternion.Euler(i*19,0,i*27);
                chunk.GetComponent<Renderer>().sharedMaterial=MaterialFor(i%2==0?"Ore Node":"Cave Deposit",Color.gray);
                Object.DestroyImmediate(chunk.GetComponent<Collider>());
            }
            ore.GetComponent<Collider>().isTrigger=true;
            var mining=ore.AddComponent<MokraOre>();mining.player=p;mining.reward=round.scrapPrefabs[2];round.ores=new[]{mining};
            NavStatic(Cube("Access Counter",new Vector3(-5,.5f,-8),new Vector3(1.4f,1,.85f),Color.gray));
            AddModeConsole(round);
            var card=Cube("Access Card",new Vector3(-5,1.035f,-8),new Vector3(.2f,.05f,.3f),Color.cyan);
            var cardTrigger=card.GetComponent<BoxCollider>();cardTrigger.isTrigger=true;cardTrigger.center=new Vector3(0,-.1f,-.65f);cardTrigger.size=new Vector3(1.3f,1.5f,1.3f);
            var pickup=card.AddComponent<MokraAccess>();
            for(int side=-1;side<=1;side+=2){
                NavStatic(Cube("Vault Surround",new Vector3(8+side*2.1f,2.1f,0),new Vector3(2.2f,4.2f,.6f),Color.gray));
                NavStatic(Cube("Vault Frame",new Vector3(8+side*1.08f,1.35f,-.31f),new Vector3(.18f,2.7f,.18f),Color.gray));
            }
            NavStatic(Cube("Vault Header",new Vector3(8,3.45f,0),new Vector3(2,1.5f,.6f),Color.gray));
            var doorRoot=new GameObject("Vault Door");doorRoot.transform.position=new Vector3(8,0,0);
            var trigger=doorRoot.AddComponent<BoxCollider>();trigger.isTrigger=true;trigger.center=Vector3.up;trigger.size=new Vector3(3,2,3);
            var panel=Cube("Vault Panel",new Vector3(8,1.3f,0),new Vector3(2,2.6f,.25f),Color.gray);
            panel.transform.SetParent(doorRoot.transform,true);panel.AddComponent<Rigidbody>().isKinematic=true;
            var door=doorRoot.AddComponent<MokraDoor>();door.panel=panel.transform;door.locked=true;
            var reader=Cube("Card Reader",new Vector3(9.38f,1.15f,-.36f),new Vector3(.24f,.36f,.12f),Color.cyan);
            var readerTrigger=reader.GetComponent<BoxCollider>();readerTrigger.isTrigger=true;readerTrigger.center=new Vector3(0,-.15f,-.5f);readerTrigger.size=new Vector3(.85f,1.6f,1.05f);
            var access=reader.AddComponent<MokraAccess>();access.reader=true;access.door=door;access.status=reader.GetComponent<Renderer>();round.access=new[]{pickup,access};
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight=new Color(.19f,.20f,.22f);
            RenderSettings.fog=false;
            MokraLightingProfile.Apply();
            var lighting=new GameObject("Facility Light Budget").AddComponent<MokraFacilityLighting>();
            lighting.viewer=p.head;lighting.fixtures=fixtures.ToArray();
            var torch=Child(p.rightHand.gameObject,"Flashlight",Vector3.zero).gameObject.AddComponent<Light>();
            torch.type=LightType.Spot;torch.lightmapBakeType=LightmapBakeType.Realtime;torch.range=14;torch.spotAngle=58;torch.intensity=2.5f;torch.shadows=LightShadows.None;
            p.gameObject.AddComponent<MokraFlashlight>().beam=torch;
            var noise=Cube("Noise Zone",new Vector3(-4,.05f,-4),new Vector3(2,.1f,2),new Color(.6f,.35f,.15f));
            noise.GetComponent<Collider>().isTrigger=true;noise.GetComponent<Renderer>().enabled=false;noise.AddComponent<MokraNoiseTrigger>();
            MokraLightingProfile.AddProbes();
            EditorSceneManager.SaveScene(scene,folder+"/TestMap.unity");
            EditorSceneManager.SaveScene(scene);
            EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(scene.path,true)};
            AssetDatabase.SaveAssets();
        }
        static void BuildTerminal(MokraRound round,MokraPlayFab account){
            var root=new GameObject("Operations Terminal");
            root.transform.position=new Vector3(-10,0,-5.8f);
            GameObject Part(string name,Vector3 offset,Vector3 scale,Color color,bool solid){
                var part=Cube(name,root.transform.position+offset,scale,color);
                part.transform.SetParent(root.transform,true);
                if(!solid)Object.DestroyImmediate(part.GetComponent<Collider>());
                return part;
            }
            Part("Terminal Pedestal",new Vector3(0,.38f,0),new Vector3(.72f,.76f,.48f),new Color(.15f,.19f,.2f),true);
            Part("Terminal Housing",new Vector3(0,1.33f,0),new Vector3(1.82f,1.18f,.38f),new Color(.16f,.19f,.22f),true);
            Part("Terminal Display",new Vector3(0,1.42f,-.205f),new Vector3(1.65f,.88f,.025f),new Color(.015f,.035f,.04f),false);
            for(int side=-1;side<=1;side+=2)
                Part("Terminal Frame",new Vector3(side*.85f,1.42f,-.23f),new Vector3(.055f,.94f,.07f),new Color(.42f,.48f,.49f),false);
            var text=Child(root,"Display Content",new Vector3(-.76f,1.82f,-.23f)).gameObject.AddComponent<TextMesh>();
            text.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if(text.font)text.GetComponent<MeshRenderer>().sharedMaterial=text.font.material;
            text.anchor=TextAnchor.UpperLeft;text.alignment=TextAlignment.Left;text.fontSize=48;text.characterSize=.018f;text.lineSpacing=.85f;text.color=new Color(.69f,.9f,.84f);text.richText=false;
            var terminal=root.AddComponent<MokraTerminal>();terminal.account=account;terminal.round=round;terminal.screen=text;
            terminal.refreshButton=Part("Console Blue",new Vector3(-.42f,.89f,-.24f),new Vector3(.25f,.12f,.10f),new Color(.08f,.45f,.9f),false).transform;
            terminal.claimButton=Part("Console Green",new Vector3(.42f,.89f,-.24f),new Vector3(.25f,.12f,.10f),new Color(.08f,.8f,.32f),false).transform;
        }
        static void AddModeConsole(MokraRound round) {
            var root=new GameObject("Round Mode Console");
            root.transform.position=new Vector3(-5,1.05f,-8.2f);
            var panel=Cube("Console Housing",root.transform.position,new Vector3(1.15f,.1f,.32f),Color.gray);
            panel.transform.SetParent(root.transform,true);
            var console=root.AddComponent<MokraModeConsole>();console.round=round;
            Transform Button(string name,float x,Color color){
                var button=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                button.name=name;button.transform.SetParent(root.transform,false);
                button.transform.localPosition=new Vector3(x,.08f,0);
                button.transform.localScale=new Vector3(.16f,.025f,.16f);
                button.GetComponent<Renderer>().sharedMaterial=MaterialFor(name,color);
                Object.DestroyImmediate(button.GetComponent<Collider>());
                return button.transform;
            }
            console.scrapButton=Button("Console Amber",-.36f,new Color(1,.5f,.08f));
            console.survivalButton=Button("Console Blue",0,new Color(.12f,.55f,1));
            console.exploreButton=Button("Console Green",.36f,new Color(.15f,1,.3f));
        }
        static void AddSupply(MokraRound round,Vector3 position) {
            var root=new GameObject("Supply Checkpoint");root.transform.position=position;
            var trigger=root.AddComponent<BoxCollider>();trigger.isTrigger=true;trigger.center=Vector3.up;trigger.size=new Vector3(3,2,3);
            var station=root.AddComponent<MokraSupplyZone>();station.round=round;
            station.respawn=Child(root,"Recovery Position",new Vector3(0,.08f,0));
        }
        internal static void ConfigurePoint(Light light,float range,float intensity,Color color) {
            light.type=LightType.Point;light.lightmapBakeType=LightmapBakeType.Mixed;
            light.range=range;light.intensity=intensity;light.color=color;light.shadows=LightShadows.None;
            light.renderMode=LightRenderMode.Auto;
        }
        static MokraServiceStation[] BuildIndustrial(System.Collections.Generic.List<Light> fixtures) {
            var concrete=new Color(.65f,.64f,.6f);
            var steel=new Color(.19f,.21f,.23f);
            var amber=new Color(.85f,.48f,.09f);
            var green=new Color(.08f,.25f,.19f);
            var root=new GameObject("Industrial Facility");
            GameObject Part(string n,Vector3 p,Vector3 size,Color c,bool solid=true) {
                var go=Cube(n,p,size,c);go.transform.SetParent(root.transform,true);
                if(solid) {
                    NavStatic(go);
                    if(n=="Concrete Ceiling") GameObjectUtility.SetNavMeshArea(go,1);
                }else Object.DestroyImmediate(go.GetComponent<Collider>());
                return go;
            }
            GameObject RoundPart(string n,Vector3 p,float diameter,float length,Color c,Quaternion rotation) {
                var go=GameObject.CreatePrimitive(PrimitiveType.Cylinder);go.name=n;go.transform.SetParent(root.transform,false);
                go.transform.position=p;go.transform.rotation=rotation;go.transform.localScale=new Vector3(diameter,length*.5f,diameter);
                go.GetComponent<Renderer>().sharedMaterial=MaterialFor(n,c);
                Object.DestroyImmediate(go.GetComponent<Collider>());return go;
            }
            for(int x=-90;x<=90;x+=12)for(int z=-MokraAnnexBuilder.HalfDepth+6;z<=MokraAnnexBuilder.HalfDepth-6;z+=12)
                Part("Concrete Ceiling",new Vector3(x,MokraLandmarkBuilder.TallBay(x,z)||MokraAnnexBuilder.TallBay(x,z)?8.6f:4.4f,z),new Vector3(12,.4f,12),concrete);
            for(int x=-90;x<=90;x+=12) for(int z=-MokraAnnexBuilder.HalfDepth+6;z<=MokraAnnexBuilder.HalfDepth-6;z+=12) {
                if(!MokraLandmarkBuilder.TallBay(x,z)&&(Mathf.Abs(x)>10 || Mathf.Abs(z)>12) && Mathf.Abs(x)<60 && Mathf.Abs(z)<48) {
                    Part("Support Column",new Vector3(x,2.1f,z),new Vector3(.9f,4.2f,.9f),concrete);
                    Part("Column Base",new Vector3(x,.18f,z),new Vector3(1.05f,.36f,1.05f),steel);
                }
                if(MokraLandmarkBuilder.TallBay(x,z)||Mathf.Abs(z)>72)continue;
                Part("Ceiling Fixture",new Vector3(x+3,4.12f,z),new Vector3(2,.12f,1),steel,false);
                Part("Diffuser",new Vector3(x+3,4.04f,z),new Vector3(1.75f,.04f,.8f),Color.white,false);
                for(int rail=-1;rail<=1;rail+=2)Part("Fixture Rail",new Vector3(x+3,4.025f,z+rail*.42f),new Vector3(1.9f,.08f,.06f),steel,false);
                var light=new GameObject("Facility Point Light").AddComponent<Light>();
                light.transform.SetParent(root.transform);light.transform.position=new Vector3(x+3,3.85f,z);
                Color tone=z>42?new Color(.93f,.74f,.48f):x<-60?new Color(1,.83f,.62f):x>60?new Color(.65f,.83f,1):z<-42?new Color(.78f,.91f,1):new Color(1,.94f,.84f);
                ConfigurePoint(light,11.5f,2.1f,tone);fixtures.Add(light);
            }
            for(int side=-1;side<=1;side+=2) {
                for(int z=-32;z<=32;z+=16) {
                    float x=side*22;
                    Part("Room Partition",new Vector3(x,2.1f,z),new Vector3(.5f,4.2f,10),concrete);
                    Part("Dark Wall Trim",new Vector3(x,.65f,z),new Vector3(.6f,1.3f,10),steel);
                    Part("Overhead Beam",new Vector3(x,3.95f,z+8),new Vector3(1,.5f,6),concrete);
                }
                for(int z=-36;z<=36;z+=8) {
                    RoundPart("Pipe Segment",new Vector3(side*45,3.65f,z),.42f,8,green,Quaternion.Euler(90,0,0));
                    RoundPart("Pipe Collar",new Vector3(side*45,3.65f,z-4),.54f,.18f,steel,Quaternion.Euler(90,0,0));
                    Part("Pipe Hanger",new Vector3(side*45,4.02f,z-4),new Vector3(.12f,.38f,.12f),steel,false);
                }
            }
            for(int i=0;i<6;i++) {
                float x=-51+i*5;
                for(int z=21;z<=37;z+=8) {
                    for(int y=0;y<3;y++) Part("Warehouse Shelf",new Vector3(x,.25f+y*1.45f,z),new Vector3(3.4f,.16f,1.5f),steel);
                    for(int a=-1;a<=1;a+=2) for(int b=-1;b<=1;b+=2)
                        Part("Rack Upright",new Vector3(x+a*1.6f,1.85f,z+b*.7f),new Vector3(.13f,3.7f,.13f),steel);
                    if((i+z)%3==0)continue;
                    Part("Storage Crate",new Vector3(x,.85f,z),new Vector3(1.25f,1,1.15f),new Color(.34f,.23f,.15f));
                    for(int side=-1;side<=1;side+=2){
                        Part("Crate Batten",new Vector3(x+side*.49f,.85f,z-.59f),new Vector3(.12f,1.03f,.06f),steel,false);
                        Part("Crate Batten",new Vector3(x+side*.49f,.85f,z+.59f),new Vector3(.12f,1.03f,.06f),steel,false);
                    }
                }
            }
            Part("Exchange Counter",new Vector3(40,.65f,-34),new Vector3(8,1.3f,1.25f),steel);
            Part("Counter Worktop",new Vector3(40,1.35f,-34),new Vector3(8.2f,.14f,1.45f),concrete);
            Part("Counter Front Trim",new Vector3(40,.24f,-33.32f),new Vector3(8,.2f,.08f),steel,false);
            Part("Showroom Back Wall",new Vector3(41,2.1f,-38),new Vector3(29,4.2f,.5f),concrete);
            Part("Service Back Wall",new Vector3(40,2.1f,34),new Vector3(22,4.2f,.5f),concrete);
            Part("Service Wall Trim",new Vector3(40,.6f,33.7f),new Vector3(22,1.2f,.12f),steel,false);
            Part("Recycler Base",new Vector3(40,.2f,32),new Vector3(5.1f,.4f,2.1f),steel);
            Part("Recycler Housing",new Vector3(40,1.85f,32),new Vector3(5,2.9f,1.8f),green);
            Part("Machine Cap",new Vector3(40,3.35f,32),new Vector3(5.15f,.2f,2),steel,false);
            Part("Screen Bezel",new Vector3(38.9f,2.15f,31.05f),new Vector3(1.85f,1.1f,.18f),steel,false);
            Part("Recycler Screen",new Vector3(38.9f,2.15f,30.94f),new Vector3(1.6f,.85f,.05f),Color.black,false);
            Part("Intake Back",new Vector3(41.3f,1.95f,30.99f),new Vector3(1.6f,1.35f,.08f),steel,false);
            for(int edge=-1;edge<=1;edge+=2){
                Part("Hazard Frame",new Vector3(41.3f+edge*.86f,1.95f,30.86f),new Vector3(.15f,1.5f,.24f),amber,false);
                Part("Hazard Frame",new Vector3(41.3f,1.95f+edge*.72f,30.86f),new Vector3(1.65f,.15f,.24f),amber,false);
            }
            for(int i=0;i<7;i++)Part("Vent Slat",new Vector3(40.9f, .7f+i*.075f,30.98f),new Vector3(1.9f,.035f,.09f),steel,false);
            Part("Stash Base",new Vector3(34,.12f,32),new Vector3(2.15f,.24f,2.15f),steel);
            Part("Stash Housing",new Vector3(34,1.12f,32),new Vector3(2,1.8f,1.8f),green);
            Part("Screen Bezel",new Vector3(34,1.45f,31.05f),new Vector3(1.85f,1.1f,.18f),steel,false);
            Part("Stash Screen",new Vector3(34,1.45f,30.94f),new Vector3(1.6f,.85f,.05f),Color.black,false);
            Part("Stash Output Tray",new Vector3(34,.9f,30.65f),new Vector3(1.5f,.12f,.75f),steel);
            MokraServiceStation Station(string label,Vector3 pos,MokraServiceStation.StationType type){
                var button=RoundPart("Station Button",pos,.25f,.12f,Color.green,Quaternion.Euler(90,0,0));
                var station=button.AddComponent<MokraServiceStation>();station.stationType=type;
                station.indicator=button.GetComponent<Renderer>();station.output=Point(label+" Output",pos+new Vector3(0,.1f,-.6f));
                return station;
            }
            var recycler=Station("Recycler",new Vector3(38.9f,1.35f,30.75f),MokraServiceStation.StationType.Recycler);
            var stash=Station("Stash",new Vector3(34,1.15f,30.75f),MokraServiceStation.StationType.Stash);
            Part("Mine Portal Left",new Vector3(-4,1.65f,43),new Vector3(2,3.3f,3),steel);
            Part("Mine Portal Right",new Vector3(4,1.65f,43),new Vector3(2,3.3f,3),steel);
            Part("Mine Portal Lintel",new Vector3(0,3.75f,43),new Vector3(10,.9f,3),steel);
            for(int side=-1;side<=1;side+=2){
                Part("Tunnel Side",new Vector3(side*2.8f,1.7f,45.6f),new Vector3(.5f,3.4f,4.4f),concrete);
                Part("Hazard Frame",new Vector3(side*3,1.65f,41.4f),new Vector3(.25f,3.3f,.08f),amber,false);
                Part("Tunnel Rib",new Vector3(side*2.5f,1.6f,46.8f),new Vector3(.22f,3.2f,.3f),steel);
            }
            Part("Tunnel Roof",new Vector3(0,3.5f,45.6f),new Vector3(6,.25f,4.4f),steel);
            
            var tunnelLamp=new GameObject("Tunnel Lamp").AddComponent<Light>();tunnelLamp.transform.SetParent(root.transform);tunnelLamp.transform.position=new Vector3(0,3.15f,45);
            ConfigurePoint(tunnelLamp,5,1.5f,new Color(1,.65f,.32f));fixtures.Add(tunnelLamp);
            for(int i=0;i<4;i++) {
                var accent=new GameObject("Warm Service Light").AddComponent<Light>();accent.transform.SetParent(root.transform);accent.transform.position=new Vector3(30+i*7,2.9f,29);
                ConfigurePoint(accent,6,1.8f,new Color(1,.65f,.3f));fixtures.Add(accent);
            }
            for(int i=0;i<4;i++){
                float x=31+i*6;
                Part("Vent Housing",new Vector3(x,2.8f,33.67f),new Vector3(1.5f,.72f,.18f),steel,false);
                for(int slat=0;slat<6;slat++)
                    Part("Vent Slat",new Vector3(x,2.54f+slat*.10f,33.55f),new Vector3(1.35f,.045f,.07f),concrete,false);
                for(int side=-1;side<=1;side+=2)
                    Part("Vent Frame",new Vector3(x+side*.71f,2.8f,33.53f),new Vector3(.06f,.68f,.08f),steel,false);
            }
            for(int i=0;i<5;i++){
                float x=29+i*6;
                Part("Service Cable Tray",new Vector3(x,3.72f,33.55f),new Vector3(5.9f,.13f,.3f),steel,false);
                Part("Cable Tray Bracket",new Vector3(x,3.48f,33.58f),new Vector3(.15f,.45f,.22f),steel,false);
            }
            foreach(Transform child in root.transform) {
                if(child.GetComponent<MeshRenderer>()&&!child.GetComponent<MokraServiceStation>()) GameObjectUtility.SetStaticEditorFlags(child.gameObject,GameObjectUtility.GetStaticEditorFlags(child.gameObject)|StaticEditorFlags.BatchingStatic|StaticEditorFlags.ContributeGI);
            }
            return new[]{recycler,stash};
        }
        static Transform Child(GameObject parent,string name,Vector3 pos) {
            var go=new GameObject(name);go.layer=parent.layer;go.transform.SetParent(parent.transform,false);go.transform.localPosition=pos;return go.transform;
        }
        static Transform Point(string name,Vector3 pos) {var go=new GameObject(name);go.transform.position=pos;return go.transform;}
        static void NavStatic(GameObject go) {GameObjectUtility.SetStaticEditorFlags(go,StaticEditorFlags.NavigationStatic|StaticEditorFlags.BatchingStatic|StaticEditorFlags.ContributeGI);}
        internal static GameObject Cube(string name,Vector3 pos,Vector3 scale,Color color) {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.transform.position=pos;MokraSurfaceMesh.Apply(go,scale,name=="Floor"?2f:name=="Noise Zone"?.8f:1f);go.GetComponent<Renderer>().sharedMaterial=MaterialFor(name,color);return go;
        }
        internal static Material MaterialFor(string name,Color color) {
            if(materials.TryGetValue(name,out var cached)&&cached)return cached;
            var path=folder+"/"+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!m) {m=new Material(Shader.Find("Standard"));AssetDatabase.CreateAsset(m,path);}
            string texture=name.StartsWith("Expansion Tread")?"TreadPlate":name.StartsWith("Expansion Brick")?"GlazedBrick":name.StartsWith("Expansion Rust")?"Rust":name.StartsWith("Expansion Concrete")?"Concrete":name.StartsWith("Expansion Trim")?"DarkTrim":name.StartsWith("Expansion Steel")?"Steel":name.StartsWith("Expansion Hazard")?"HazardStripe":name.StartsWith("Expansion Rubber")?"Rubber":name.StartsWith("Expansion Rock")?"CaveRock":name.StartsWith("Expansion Paint")?"PaintedSteel":name.EndsWith("Wall")||name=="Concrete Ceiling"||name=="Support Column"||name=="Room Partition"||name=="Overhead Beam"||name=="Divider"?"Concrete":name=="Service Wall Trim"||name=="Intake Back"||name=="Screen Bezel"||name=="Vent Slat"||name=="Dark Wall Trim"||name=="Column Base"||name=="Showroom Runner"?"DarkTrim":name=="Storage Crate"||name=="Crate Batten"?"Wood":name=="Pipe Segment"||name=="Service Pipe"||name=="Recycler Housing"||name=="Stash Housing"?"PaintedSteel":name=="Hazard Frame"?"HazardStripe":name=="Console Housing"||name=="Access Counter"||name.StartsWith("Vault")||name.StartsWith("Counter")||name=="Exchange Counter"||name=="Extraction Threshold"||name=="Scrap Metal"||name=="Fixture Rail"||name.StartsWith("Tunnel")||name=="Pipe Collar"||name=="Pipe Hanger"||name=="Display Disc"||name=="Display Backplate"||name=="Recycler Base"||name=="Machine Cap"||name=="Stash Base"||name=="Stash Output Tray"||name=="Warehouse Shelf"||name=="Rack Upright"||name=="Display Pedestal"||name=="Ceiling Fixture"||name.StartsWith("Mine Portal")?"Steel":name=="Floor"?"FloorTile":name=="Wall"?"Concrete":name=="Cave Deposit"?"CaveRock":name=="Water"?"Water":name=="Legendary"||name=="Ore Node"?"Gold":name=="Rare"?"Crystal":name=="Sinking Platform"||name=="Vault Panel"?"Steel":name=="Noise Zone"?"HazardStripe":"";
            if(texture!=""){
                var source=AssetDatabase.LoadAssetAtPath<Material>("Assets/Mokra/Textures/Materials/"+texture+".mat");
                if(source)m.CopyPropertiesFromMaterial(source);
                m.color=texture=="PaintedSteel"?color*1.8f:Color.white;
            }else {m.mainTexture=null;m.SetTexture("_BumpMap",null);m.DisableKeyword("_NORMALMAP");m.color=color;}
            if(name.StartsWith("Console ")&&name!="Console Housing"||name=="Expansion Lamp"||name=="Diffuser"||name=="Display Accent"||name=="Station Button"||name.EndsWith("Screen")) {
                m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",name=="Diffuser"?Color.white*1.5f:name.EndsWith("Screen")?new Color(.04f,.42f,.17f):color*.8f);
                m.globalIlluminationFlags=MaterialGlobalIlluminationFlags.None;
            }
            EditorUtility.SetDirty(m);materials[name]=m;return m;
        }
        static ScrapItem MakeScrap(string name,int value,Color color) {
            var go=new GameObject(name);
            var collider=go.AddComponent<BoxCollider>();collider.size=new Vector3(.23f,.18f,.23f);
            void Detail(string suffix,PrimitiveType shape,Vector3 pos,Vector3 size,Color tint,Quaternion rotation){
                var child=GameObject.CreatePrimitive(shape);child.name=suffix;child.transform.SetParent(go.transform,false);
                child.transform.localPosition=pos;child.transform.localScale=size;child.transform.localRotation=rotation;
                child.GetComponent<Renderer>().sharedMaterial=MaterialFor(suffix,tint);
                Object.DestroyImmediate(child.GetComponent<Collider>());
            }
            if(name=="Common"){
                Detail("Scrap Metal",PrimitiveType.Cylinder,Vector3.zero,new Vector3(.2f,.045f,.2f),color,Quaternion.identity);
                Detail("Scrap Metal",PrimitiveType.Cylinder,new Vector3(0,.07f,0),new Vector3(.1f,.03f,.1f),color,Quaternion.identity);
                for(int i=0;i<8;i++){
                    float a=i*Mathf.PI/4;
                    Detail("Scrap Metal",PrimitiveType.Cube,new Vector3(Mathf.Cos(a)*.095f,0,Mathf.Sin(a)*.095f),new Vector3(.045f,.055f,.034f),color,Quaternion.Euler(0,-a*Mathf.Rad2Deg,0));
                }
                Detail("Dark Trim",PrimitiveType.Cylinder,new Vector3(0,.047f,0),new Vector3(.07f,.012f,.07f),new Color(.14f,.16f,.17f),Quaternion.identity);
            }else if(name=="Rare"){
                Detail("Dark Trim",PrimitiveType.Cylinder,new Vector3(0,-.055f,0),new Vector3(.19f,.025f,.19f),new Color(.15f,.17f,.19f),Quaternion.identity);
                Detail("Rare",PrimitiveType.Capsule,Vector3.zero,new Vector3(.095f,.145f,.095f),color,Quaternion.identity);
                for(int i=0;i<3;i++){
                    float a=i*2.0944f;
                    Detail("Rare",PrimitiveType.Cube,new Vector3(Mathf.Cos(a)*.052f,-.015f,Mathf.Sin(a)*.052f),new Vector3(.05f,.095f,.05f),color,Quaternion.Euler(15,i*120,30));
                }
            }else{
                Detail("Legendary",PrimitiveType.Cube,Vector3.zero,new Vector3(.2f,.09f,.12f),color,Quaternion.identity);
                Detail("Legendary",PrimitiveType.Cube,new Vector3(0,.05f,0),new Vector3(.16f,.02f,.09f),color,Quaternion.identity);
                for(int i=-1;i<=1;i+=2){
                    Detail("Scrap Metal",PrimitiveType.Cube,new Vector3(i*.075f,.008f,0),new Vector3(.022f,.115f,.132f),Color.gray,Quaternion.identity);
                    Detail("Dark Trim",PrimitiveType.Cube,new Vector3(i*.045f,0,.065f),new Vector3(.028f,.052f,.013f),new Color(.12f,.14f,.15f),Quaternion.identity);
                }
                Detail("Legendary",PrimitiveType.Cylinder,new Vector3(0,.071f,0),new Vector3(.058f,.01f,.058f),color,Quaternion.identity);
            }
            var rb=go.AddComponent<Rigidbody>();rb.mass=.4f;rb.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
            var item=go.AddComponent<ScrapItem>();item.value=value;item.rarity=name;
            var prefab=PrefabUtility.SaveAsPrefabAsset(go,folder+"/"+name+".prefab");
            Object.DestroyImmediate(go);
            return prefab.GetComponent<ScrapItem>();
        }
    }
}