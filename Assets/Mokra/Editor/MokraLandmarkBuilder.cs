using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Mokra {
    public static class MokraLandmarkBuilder {
        static readonly Color Gray=new Color(.38f,.4f,.41f);
        static readonly Color Green=new Color(.18f,.36f,.29f);
        static readonly Color Gold=new Color(.9f,.63f,.16f);

        public static bool TallBay(int x,int z) => Mathf.Abs(x)<=6&&(z==18||z==30);

        public static Transform[] Build(List<Light> fixtures) {
            var root=new GameObject("Facility Landmarks").transform;
            var spawns=new List<Transform>();
            Transform Group(string name) {
                var t=new GameObject(name).transform;t.SetParent(root,false);return t;
            }
            GameObject Part(Transform parent,string material,Vector3 p,Vector3 s,bool solid=true) {
                var go=MokraSceneBuilder.Cube("Expansion "+material,p,s,material=="Paint"?Green:material=="Hazard"?Gold:material=="Lamp"?Color.white:Gray);
                go.transform.SetParent(parent,true);
                var flags=StaticEditorFlags.BatchingStatic|StaticEditorFlags.ContributeGI;
                if(solid)flags|=StaticEditorFlags.NavigationStatic;
                else Object.DestroyImmediate(go.GetComponent<Collider>());
                GameObjectUtility.SetStaticEditorFlags(go,flags);
                return go;
            }
            void Spawn(Transform parent,Vector3 p) {
                var point=new GameObject("Scrap Spawn").transform;
                point.SetParent(parent,false);point.position=p;spawns.Add(point);
            }
            void Beam(Transform parent,Vector3 a,Vector3 b,float width,string material="Steel",bool solid=true) {
                Vector3 delta=b-a;
                var go=Part(parent,material,(a+b)*.5f,new Vector3(width,delta.magnitude,width),solid);
                go.transform.rotation=Quaternion.FromToRotation(Vector3.up,delta.normalized);
            }
            void Lamp(Transform parent,Vector3 p,Color tint,float range,float strength) {
                Part(parent,"Steel",p+Vector3.up*.2f,new Vector3(1.4f,.16f,.5f),false);
                Part(parent,"Lamp",p+Vector3.up*.09f,new Vector3(1.15f,.08f,.35f),false);
                var light=new GameObject("Landmark Light").AddComponent<Light>();
                light.transform.SetParent(parent,false);light.transform.position=p;
                MokraSceneBuilder.ConfigurePoint(light,range,strength,tint);fixtures.Add(light);
            }
            void Wall(Transform parent,float x,float z,float length,bool alongX,float height,float gap,string material) {
                Vector3 Size(float span,float h,float thickness)=>alongX?new Vector3(span,h,thickness):new Vector3(thickness,h,span);
                Vector3 Pos(float offset,float y)=>new Vector3(x+(alongX?offset:0),y,z+(alongX?0:offset));
                void Segment(float offset,float span) {
                    Part(parent,material,Pos(offset,height*.5f),Size(span,height,.4f));
                    Part(parent,"Trim",Pos(offset,.45f),Size(span,.9f,.46f),false);
                }
                float wing=(length-gap)*.5f;
                Segment(-(gap+wing)*.5f,wing);Segment((gap+wing)*.5f,wing);
                const float doorHeight=2.8f;
                Part(parent,"Concrete",Pos(0,(height+doorHeight)*.5f),Size(gap,height-doorHeight,.4f));
                Part(parent,"Steel",Pos(0,doorHeight+.12f),Size(gap+.4f,.24f,.62f));
                for(int side=-1;side<=1;side+=2)Part(parent,"Steel",Pos(side*(gap*.5f+.1f),1.4f),Size(.2f,2.8f,.62f));
            }
            void Room(Transform parent,float x,float z,float width,float depth,float height,string material) {
                Wall(parent,x,z-depth*.5f,width,true,height,4,material);
                Wall(parent,x,z+depth*.5f,width,true,height,4,material);
                Wall(parent,x-width*.5f,z,depth,false,height,4,material);
                Wall(parent,x+width*.5f,z,depth,false,height,4,material);
            }
            void Rail(Transform parent,Vector3 a,Vector3 b) {
                Beam(parent,a+Vector3.up*.9f,b+Vector3.up*.9f,.11f);
                Beam(parent,a+Vector3.up*.45f,b+Vector3.up*.45f,.07f);
                int count=Mathf.CeilToInt(Vector3.Distance(a,b)/2.4f);
                for(int i=0;i<=count;i++){
                    var p=Vector3.Lerp(a,b,i/(float)count);
                    Beam(parent,p,p+Vector3.up*.9f,.09f);
                }
            }
            var hall=Group("North Turbine Atrium");
            Room(hall,0,24,24,24,8.4f,"Concrete");
            for(int side=-1;side<=1;side+=2) {
                float x=side*8.5f;
                Part(hall,"Tread",new Vector3(x,2.28f,27),new Vector3(4,.24f,13.5f));
                for(int i=0;i<12;i++){
                    float h=(i+1)*.2f;
                    Part(hall,"Tread",new Vector3(x,h*.5f,14.5f+i*.5f),new Vector3(3.3f,h,.5f));
                }
                Rail(hall,new Vector3(side*6.5f,2.4f,20.25f),new Vector3(side*6.5f,2.4f,30.6f));
                Rail(hall,new Vector3(side*10.5f,2.4f,20.25f),new Vector3(side*10.5f,2.4f,33.75f));
                for(int z=22;z<=32;z+=5) {
                    Part(hall,"Steel",new Vector3(side*10.1f,1.08f,z),new Vector3(.3f,2.16f,.3f));
                    Beam(hall,new Vector3(side*10.1f,.3f,z),new Vector3(side*6.8f,2.16f,z),.18f);
                }
                Spawn(hall,new Vector3(x,2.7f,26));
                for(int z=18;z<=30;z+=12)Lamp(hall,new Vector3(side*8.5f,4.1f,z),new Color(.7f,.85f,1),9,2.5f);
                for(int z=17;z<=33;z+=8) {
                    Part(hall,"Steel",new Vector3(side*11.65f,4.2f,z),new Vector3(.3f,8.4f,.5f));
                }
            }
            Part(hall,"Tread",new Vector3(0,2.28f,32),new Vector3(13,.24f,2.8f));
            Rail(hall,new Vector3(-6.5f,2.4f,30.6f),new Vector3(6.5f,2.4f,30.6f));
            Rail(hall,new Vector3(-10.5f,2.4f,33.4f),new Vector3(10.5f,2.4f,33.4f));
            Spawn(hall,new Vector3(0,2.7f,32));
            for(int z=18;z<=30;z+=12) {
                Part(hall,"Steel",new Vector3(0,8.15f,z),new Vector3(23.6f,.5f,.4f));
                Lamp(hall,new Vector3(0,7.7f,z),new Color(.8f,.91f,1),14,3.3f);
            }
            for(int side=-1;side<=1;side+=2) {
                Part(hall,"Hazard",new Vector3(side*2.4f,.018f,24),new Vector3(.25f,.036f,18),false);
                Part(hall,"Trim",new Vector3(side*3.15f,.016f,24),new Vector3(.18f,.032f,18),false);
            }

            var processing=Group("West Processing Plant");
            Room(processing,-42,-22,28,24,4.2f,"Brick");
            for(int z=-29;z<=-15;z+=7) {
                for(int side=-1;side<=1;side+=2) {
                    float x=-42+side*9;
                    Part(processing,"Steel",new Vector3(x,.18f,z),new Vector3(4.4f,.36f,3.8f));
                    Part(processing,"Paint",new Vector3(x,1.25f,z),new Vector3(3.7f,1.78f,3.1f));
                    Part(processing,"Steel",new Vector3(x,2.19f,z),new Vector3(3.9f,.1f,3.3f));
                    for(int i=0;i<5;i++)Part(processing,"Trim",new Vector3(x-side*1.87f,.8f+i*.22f,z),new Vector3(.07f,.09f,2.2f),false);
                    Part(processing,"Hazard",new Vector3(x-side*2.5f,.016f,z),new Vector3(.55f,.032f,3.5f),false);
                }
                Lamp(processing,new Vector3(-39,3.8f,z),new Color(.6f,1,.82f),8,2.1f);
            }
            Spawn(processing,new Vector3(-33,2.5f,-22));
            Spawn(processing,new Vector3(-51,2.5f,-15));

            var workshop=Group("East Repair Workshop");
            Room(workshop,43,-14,26,16,4.2f,"Concrete");
            for(int side=-1;side<=1;side+=2) {
                float x=43+side*8;
                for(int z=-19;z<=-9;z+=10) {
                    Part(workshop,"Steel",new Vector3(x,.55f,z),new Vector3(4.4f,1.1f,1.7f));
                    Part(workshop,"Tread",new Vector3(x,1.17f,z),new Vector3(4.6f,.14f,1.85f));
                    Part(workshop,"Rust",new Vector3(x,1.6f,z+Mathf.Sign(z+14)*.7f),new Vector3(3.6f,.72f,.2f));
                    Spawn(workshop,new Vector3(x,1.5f,z));
                }
                Lamp(workshop,new Vector3(x,3.8f,-14),new Color(1,.72f,.43f),10,2.6f);
            }
            var guidance=Group("Transfer Lane Markings");
            for(int side=-1;side<=1;side+=2) {
                for(int x=27;x<=57;x+=6) {
                    Part(guidance,"Hazard",new Vector3(side*x,.012f,1.1f),new Vector3(2.4f,.024f,.16f),false);
                    Part(guidance,"Hazard",new Vector3(side*x,.012f,2.9f),new Vector3(2.4f,.024f,.16f),false);
                }
            }
            for(int z=14;z<=38;z+=6)Part(guidance,"Trim",new Vector3(0,.012f,z),new Vector3(.18f,.024f,2),false);
            return spawns.ToArray();
        }
    }
}
