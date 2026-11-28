using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Mokra {
    public static class MokraAnnexBuilder {
        public const int HalfDepth=108;
        static readonly Color Steel=new Color(.38f,.42f,.44f);
        static readonly Color Paint=new Color(.16f,.34f,.31f);
        static readonly Color Amber=new Color(.9f,.64f,.19f);
        static readonly Color Cool=new Color(.62f,.82f,1);
        static readonly Color Warm=new Color(1,.79f,.48f);
        static readonly Color Mint=new Color(.66f,1,.83f);
        static readonly float[] Columns={-72,-42,-14,14,42,72};
        public static readonly Vector3[] Checkpoints={
            new Vector3(-28,0,75),new Vector3(28,0,75),
            new Vector3(-28,0,-75),new Vector3(28,0,-75)
        };

        public static bool TallBay(int x,int z) => TallBayAt(x,z);
        public static bool TallBayAt(float x,float z) =>
            (x>-84&&x<-60&&z>72&&z<96)||(x>60&&x<84&&z<-72&&z>-96);

        sealed class Workshop {
            readonly Transform root;
            readonly List<Light> lights;
            readonly List<Transform> spawns;
            readonly Vector3 origin;
            readonly float height;
            readonly Color tone;

            public Workshop(Transform parent,string name,float x,float z,float h,Color tint,List<Light> lamps,List<Transform> points) {
                root=new GameObject(name).transform;root.SetParent(parent,false);
                origin=new Vector3(x,0,z);root.position=origin;height=h;tone=tint;lights=lamps;spawns=points;
            }
            public GameObject Part(string material,float x,float y,float z,float sx,float sy,float sz,bool solid=true) {
                Color color=material=="Paint"?Paint:material=="Hazard"?Amber:material=="Lamp"?Color.white:Steel;
                var go=MokraSceneBuilder.Cube("Expansion "+material,origin+new Vector3(x,y,z),new Vector3(sx,sy,sz),color);
                go.transform.SetParent(root,true);
                Static(go,solid);return go;
            }
            static void Static(GameObject go,bool solid) {
                var flags=StaticEditorFlags.BatchingStatic|StaticEditorFlags.ContributeGI;
                if(solid)flags|=StaticEditorFlags.NavigationStatic;
                else {var c=go.GetComponent<Collider>();if(c)Object.DestroyImmediate(c);}
                GameObjectUtility.SetStaticEditorFlags(go,flags);
            }
            public void Round(string material,float x,float y,float z,float diameter,float length,Quaternion rotation,bool solid=true) {
                var go=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                go.name=material+" Cylinder";go.transform.SetParent(root,false);
                go.transform.localPosition=new Vector3(x,y,z);go.transform.localRotation=rotation;
                go.transform.localScale=new Vector3(diameter,length*.5f,diameter);
                go.GetComponent<Renderer>().sharedMaterial=MokraSceneBuilder.MaterialFor("Expansion "+material,material=="Paint"?Paint:Steel);
                if(solid) {
                    Object.DestroyImmediate(go.GetComponent<Collider>());
                    var collider=go.AddComponent<MeshCollider>();
                    collider.sharedMesh=go.GetComponent<MeshFilter>().sharedMesh;
                }
                Static(go,solid);
            }
            public void Beam(Vector3 a,Vector3 b,float width,string material="Steel",bool solid=true) {
                var delta=b-a;var p=(a+b)*.5f;
                var go=Part(material,p.x,p.y,p.z,width,delta.magnitude,width,solid);
                go.transform.rotation=Quaternion.FromToRotation(Vector3.up,delta.normalized);
            }
            public void Spawn(float x,float y,float z) {
                var point=new GameObject("Scrap Spawn").transform;point.SetParent(root,false);
                point.localPosition=new Vector3(x,y,z);spawns.Add(point);
            }
            public void Lamp(float x,float y,float z,float range=10,float intensity=2.4f) {
                Part("Steel",x,y+.2f,z,1.8f,.16f,.55f,false);
                Part("Lamp",x,y+.09f,z,1.55f,.06f,.38f,false);
                var light=new GameObject("Annex Point Light").AddComponent<Light>();
                light.transform.SetParent(root,false);light.transform.localPosition=new Vector3(x,y,z);
                MokraSceneBuilder.ConfigurePoint(light,range,intensity,tone);lights.Add(light);
            }
            void Wall(float x,float z,bool alongX,float span,string material) {
                const float door=4,doorHeight=2.8f;
                float segment=(span-door)*.5f;
                for(int side=-1;side<=1;side+=2) {
                    float offset=side*(door+segment)*.5f;
                    float px=x+(alongX?offset:0),pz=z+(alongX?0:offset);
                    Part(material,px,height*.5f,pz,alongX?segment:.4f,height,alongX?.4f:segment);
                    Part("Trim",px,.45f,pz,alongX?segment:.46f,.9f,alongX?.46f:segment,false);
                    float edge=side*(door*.5f+.12f);
                    Part("Steel",x+(alongX?edge:0),doorHeight*.5f,z+(alongX?0:edge),alongX?.24f:.65f,doorHeight,alongX?.65f:.24f);
                }
                Part(material,x,(height+doorHeight)*.5f,z,alongX?door:.4f,height-doorHeight,alongX?.4f:door);
                Part("Steel",x,doorHeight+.12f,z,alongX?door+.48f:.65f,.24f,alongX?.65f:door+.48f);
                Part("Hazard",x,.018f,z,alongX?door:.65f,.036f,alongX?.65f:door,false);
            }
            public void Room(string material) {
                Wall(0,-12,true,24,material);Wall(0,12,true,24,material);
                Wall(-12,0,false,24,material);Wall(12,0,false,24,material);
                for(int side=-1;side<=1;side+=2)for(int z=-9;z<=9;z+=6) {
                    Part("Steel",side*11.65f,height*.5f,z,.22f,height,.42f);
                }
                for(int z=-8;z<=8;z+=8) {
                    Part("Steel",0,height-.22f,z,23.6f,.35f,.42f);
                    Lamp(0,height-.5f,z,height>5?15:11,height>5?3.1f:2.2f);
                }
            }
            public void Bench(float x,float z,string material="Tread") {
                Part("Steel",x,.1f,z,4.2f,.2f,1.6f);
                for(int side=-1;side<=1;side+=2)Part("Steel",x+side*1.8f,.57f,z,.15f,.85f,1.25f);
                Part(material,x,1.05f,z,4.2f,.16f,1.6f);
            }
            public void Rack(float x,float z) {
                for(int y=0;y<3;y++)Part("Tread",x,.28f+y*1.05f,z,3.5f,.12f,1.55f);
                for(int a=-1;a<=1;a+=2)for(int b=-1;b<=1;b+=2)
                    Part("Steel",x+a*1.64f,1.55f,z+b*.7f,.12f,3.1f,.12f);
            }
            public void Tank(float x,float z,float diameter,float h) {
                Part("Tread",x,.15f,z,diameter+.5f,.3f,diameter+.5f);
                Round("Paint",x,.3f+h*.5f,z,diameter,h,Quaternion.identity);
                for(int side=-1;side<=1;side+=2)Round("Steel",x,.3f+h*.5f+side*h*.36f,z,diameter+.1f,.14f,Quaternion.identity,false);
                Round("Steel",x,.4f+h,z,diameter*.65f,.2f,Quaternion.identity);
                Round("Steel",x,.68f+h,z,.3f,.5f,Quaternion.identity);
            }
            public void Guard(Vector3 a,Vector3 b) {
                Beam(a+Vector3.up*.9f,b+Vector3.up*.9f,.1f);
                Beam(a+Vector3.up*.46f,b+Vector3.up*.46f,.075f);
                int n=Mathf.Max(1,Mathf.CeilToInt(Vector3.Distance(a,b)/2));
                for(int i=0;i<=n;i++){var p=Vector3.Lerp(a,b,i/(float)n);Beam(p,p+Vector3.up*.9f,.09f);}
            }
            public void Mezzanine() {
                for(int side=-1;side<=1;side+=2) {
                    float x=side*8;
                    for(int i=0;i<16;i++) {
                        float h=(i+1)*.2f;
                        Part("Tread",x,h*.5f,-8.75f+i*.5f,3.2f,h,.5f);
                    }
                    Part("Tread",x,3.08f,5.25f,4,.24f,12.5f);
                    for(int z=0;z<=10;z+=5) {
                        Part("Steel",x+side*1.8f,1.48f,z,.25f,2.96f,.25f);
                        Beam(new Vector3(x+side*1.8f,.4f,z),new Vector3(x-side*1.8f,2.96f,z),.17f);
                    }
                    Guard(new Vector3(x+side*2,3.2f,-1),new Vector3(x+side*2,3.2f,11.5f));
                    Guard(new Vector3(x-side*2,3.2f,-1),new Vector3(x-side*2,3.2f,8.5f));
                    Spawn(x,3.55f,5);
                    Lamp(x,5.7f,5,9,2.1f);
                }
                Part("Tread",0,3.08f,10,12,.24f,3);
                Guard(new Vector3(-6,3.2f,8.5f),new Vector3(6,3.2f,8.5f));
                Guard(new Vector3(-10,3.2f,11.5f),new Vector3(10,3.2f,11.5f));
                Spawn(0,3.55f,10);
            }
            public void Machinery() {
                for(int side=-1;side<=1;side+=2) {
                    for(int z=-7;z<=7;z+=7) {
                        float x=side*7;
                        Part("Tread",x,.15f,z,4.4f,.3f,3.4f);
                        Round("Paint",x,1.05f,z,1.5f,2.8f,Quaternion.Euler(0,0,90));
                        Round("Steel",x+side*1.45f,1.05f,z,1.75f,.28f,Quaternion.Euler(0,0,90));
                        Part("Steel",x,.48f,z,2.5f,.36f,1.5f);
                    }
                    Beam(new Vector3(side*10,2.9f,-9),new Vector3(side*10,2.9f,9),.32f,"Paint",false);
                }
                Spawn(0,.35f,6);
            }
        }

        public static Transform[] Build(List<Light> lights) {
            var root=new GameObject("North and South Annexes").transform;
            var spawns=new List<Transform>();
            Workshop Make(string name,int index,int side,Color tint,string wall="Concrete",bool tall=false) {
                var room=new Workshop(root,name,Columns[index],side*(tall?84:90),tall?8.4f:4.2f,tint,lights,spawns);
                room.Room(wall);return room;
            }
            var freight=Make("North Freight Gantry",0,1,Warm,"Concrete",true);
            freight.Mezzanine();
            for(int z=-7;z<=7;z+=7) {
                freight.Part("Tread",0,.14f,z,3.6f,.28f,2.5f);
                freight.Part("Paint",0,.87f,z,3.2f,1.18f,2.2f);
                freight.Part("Steel",0,1.5f,z,3.3f,.12f,2.3f);
            }
            var archives=Make("North Records Archive",1,1,Warm,"Brick");
            for(int side=-1;side<=1;side+=2)for(int z=-8;z<=8;z+=8)archives.Rack(side*7,z);
            archives.Bench(-3,6);archives.Spawn(-3,1.35f,6);
            var pump=Make("North Coolant Pump Station",2,1,Cool,"Brick");
            pump.Machinery();
            for(int side=-1;side<=1;side+=2)pump.Tank(side*4,-7,2,2.2f);
            var command=Make("North Operations Control",3,1,Cool,"Trim");
            for(int side=-1;side<=1;side+=2) {
                command.Bench(side*7,-6,"Steel");
                command.Bench(side*7,6,"Steel");
                for(int z=-6;z<=6;z+=12) {
                    command.Part("Steel",side*7,1.56f,z+.52f,3.6f,.85f,.2f);
                    command.Part("Lamp",side*7,1.62f,z+.38f,2.8f,.45f,.06f,false);
                }
                command.Spawn(side*7,1.35f,-6);
            }
            var power=Make("North Relay Bank",4,1,Mint);
            for(int side=-1;side<=1;side+=2)for(int z=-7;z<=7;z+=7) {
                power.Part("Steel",side*8,.15f,z,3.2f,.3f,3.6f);
                power.Part("Paint",side*8,1.5f,z,2.8f,2.4f,3.2f);
                for(int i=0;i<5;i++)power.Part("Trim",side*6.56f,.75f+i*.25f,z,.07f,.12f,2.4f,false);
                power.Part("Lamp",side*6.53f,2.2f,z,.06f,.18f,1.4f,false);
            }
            power.Spawn(0,.35f,-6);
            var mine=Make("North Mineral Sorting",5,1,Warm,"Rock");
            for(int side=-1;side<=1;side+=2) {
                mine.Part("Tread",side*7,.55f,0,3.8f,1.1f,12);
                for(int z=-5;z<=5;z+=2) {
                    mine.Round("Rock",side*7,1.35f,z,1.4f,.45f,Quaternion.Euler(17,0,25),false);
                }
                mine.Spawn(side*7,1.45f,6);
            }

            var repair=Make("South Fabrication Shop",0,-1,Warm);
            for(int side=-1;side<=1;side+=2)for(int z=-6;z<=6;z+=12) {
                repair.Bench(side*7,z);
                repair.Part("Rust",side*7,1.52f,z+.5f,3.5f,.8f,.18f);
                repair.Spawn(side*7,1.35f,z);
            }
            var storage=Make("South Equipment Warehouse",1,-1,Warm);
            for(int side=-1;side<=1;side+=2)for(int z=-7;z<=7;z+=7) {
                storage.Rack(side*7,z);
                storage.Part("Paint",side*7,.65f,z,1.25f,.6f,1.15f);
            }
            storage.Spawn(0,.35f,7);
            var wash=Make("South Decontamination",2,-1,Cool,"Brick");
            for(int side=-1;side<=1;side+=2) {
                for(int z=-7;z<=7;z+=7) {
                    wash.Part("Brick",side*7,1.5f,z,5,.12f+2.6f,.3f);
                    wash.Part("Steel",side*9,2.95f,z+1,.22f,.25f,2);
                    wash.Round("Steel",side*9,2.72f,z+1,.6f,.12f,Quaternion.identity,false);
                }
                wash.Part("Tread",side*7,.025f,0,3,.05f,19,false);
            }
            wash.Spawn(0,.35f,6);
            var hydro=Make("South Reservoir Plant",3,-1,Mint,"Brick");
            for(int side=-1;side<=1;side+=2)for(int z=-6;z<=6;z+=12)hydro.Tank(side*7,z,3.3f,2.45f);
            hydro.Spawn(0,.35f,6);
            var dispatch=Make("South Dispatch Office",4,-1,Cool,"Trim");
            for(int side=-1;side<=1;side+=2) {
                dispatch.Bench(side*7,5,"Steel");dispatch.Rack(side*7,-6);
                dispatch.Part("Paint",side*7,1.65f,5.6f,3.4f,1,.2f);
                dispatch.Spawn(side*7,1.35f,5);
            }
            var training=Make("South Vertical Training Hall",5,-1,Mint,"Concrete",true);
            training.Mezzanine();
            for(int side=-1;side<=1;side+=2)for(int i=0;i<4;i++) {
                float y=.35f+i*.52f;
                training.Part("Tread",side*3,y*.5f,-6+i*3,2.3f,y,1.8f);
            }
            training.Spawn(0,.35f,0);

            for(int side=-1;side<=1;side+=2) {
                var lane=new Workshop(root,side>0?"North Transfer Spine":"South Transfer Spine",0,side*75,4.2f,side>0?Warm:Cool,lights,spawns);
                for(int x=-84;x<=84;x+=12) {
                    lane.Part("Trim",x,.016f,0,11.6f,.032f,.22f,false);
                    if(x>-60&&x<60&&x%24==0)lane.Lamp(x,3.8f,0,11,1.9f);
                }
                for(int x=-90;x<=90;x+=12) {
                    if(Mathf.Abs(x)>60)continue;
                    lane.Part("Hazard",x,.018f,side*2,2.6f,.036f,.18f,false);
                }
                var rear=new Workshop(root,side>0?"North Rear Passage":"South Rear Passage",0,side*105,4.2f,side>0?Cool:Warm,lights,spawns);
                for(int x=-84;x<=84;x+=24) {
                    rear.Part("Trim",x,.016f,0,11.6f,.032f,.24f,false);
                    rear.Lamp(x,3.8f,0,12,2.1f);
                }
                for(int i=0;i<Columns.Length-1;i++) {
                    float x=(Columns[i]+Columns[i+1])*.5f;
                    var cross=new Workshop(root,"Annex Cross Passage",x,side*90,4.2f,Mint,lights,spawns);
                    cross.Lamp(0,3.8f,-9,9,1.8f);
                    cross.Lamp(0,3.8f,9,9,1.8f);
                    cross.Part("Trim",0,.014f,0,.2f,.028f,18,false);
                }
            }
            return spawns.ToArray();
        }
    }
}
