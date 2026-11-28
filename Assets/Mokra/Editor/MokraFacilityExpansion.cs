using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Mokra {
    public static class MokraFacilityExpansion {
        static readonly Color Concrete=new Color(.62f,.60f,.56f);
        static readonly Color Steel=new Color(.25f,.28f,.29f);
        static readonly Color Paint=new Color(.18f,.36f,.29f);
        static readonly Color Amber=new Color(.88f,.55f,.12f);

        public static Transform[] Build(List<Light> lights) {
            var root=new GameObject("Outer Facility").transform;
            var spawns=new List<Transform>();
            Transform Zone(string name) {
                var zone=new GameObject(name).transform;zone.SetParent(root,false);return zone;
            }
            GameObject Part(Transform parent,string material,Vector3 p,Vector3 size,bool solid=true) {
                Color tint=material=="Paint"?Paint:material=="Hazard"?Amber:material=="Concrete"?Concrete:material=="Lamp"?Color.white:Steel;
                var go=MokraSceneBuilder.Cube("Expansion "+material,p,size,tint);
                go.transform.SetParent(parent,true);
                GameObjectUtility.SetStaticEditorFlags(go,StaticEditorFlags.BatchingStatic|StaticEditorFlags.ContributeGI);
                if(!solid)Object.DestroyImmediate(go.GetComponent<Collider>());
                return go;
            }
            void Spawn(Transform parent,Vector3 p) {
                var point=new GameObject("Scrap Spawn").transform;point.SetParent(parent,false);point.position=p;spawns.Add(point);
            }
            void Lamp(Transform parent,Vector3 p,Color color,float range=9) {
                Part(parent,"Steel",p+Vector3.up*.22f,new Vector3(1.4f,.13f,.55f),false);
                Part(parent,"Lamp",p+Vector3.up*.12f,new Vector3(1.2f,.08f,.42f),false);
                var lamp=new GameObject("Room Point Light").AddComponent<Light>();lamp.transform.SetParent(parent,false);lamp.transform.position=p;
                MokraSceneBuilder.ConfigurePoint(lamp,range,1.7f,color);lights.Add(lamp);
            }
            void Wall(Transform parent,float x,float z,float length,bool alongX,float gap=0) {
                void Segment(float offset,float span) {
                    if(span<=0)return;
                    Vector3 p=new Vector3(x+(alongX?offset:0),2.1f,z+(alongX?0:offset));
                    Part(parent,"Concrete",p,alongX?new Vector3(span,4.2f,.4f):new Vector3(.4f,4.2f,span));
                    Part(parent,"Trim",p-Vector3.up*1.55f,alongX?new Vector3(span,1.1f,.46f):new Vector3(.46f,1.1f,span),false);
                }
                if(gap<=0){Segment(0,length);return;}
                float span=(length-gap)*.5f;
                Segment(-(gap+span)*.5f,span);Segment((gap+span)*.5f,span);
                Part(parent,"Steel",new Vector3(x,3.7f,z),alongX?new Vector3(gap,1,.44f):new Vector3(.44f,1,gap));
            }
            void Room(Transform parent,float x,float z,float width,float depth) {
                Wall(parent,x,z-depth*.5f,width,true,4);
                Wall(parent,x,z+depth*.5f,width,true,4);
                Wall(parent,x-width*.5f,z,depth,false,4);
                Wall(parent,x+width*.5f,z,depth,false,4);
            }
            var freight=Zone("West Freight Terminal");
            Room(freight,-76,0,30,54);
            for(int z=-20;z<=20;z+=10) {
                for(int side=-1;side<=1;side+=2) {
                    float x=-76+side*9;
                    Part(freight,"Steel",new Vector3(x,.15f,z),new Vector3(4,.3f,3));
                    Part(freight,"Paint",new Vector3(x,1.05f,z),new Vector3(3.5f,1.5f,2.6f));
                    Part(freight,"Steel",new Vector3(x,1.87f,z),new Vector3(3.8f,.14f,2.9f));
                    for(int i=-1;i<=1;i++)Part(freight,"Trim",new Vector3(x+i*.95f,1.03f,z-1.33f),new Vector3(.09f,1.4f,.09f),false);
                }
                if(z%20==0)Spawn(freight,new Vector3(-76,.3f,z+3));
            }
            Lamp(freight,new Vector3(-76,3.8f,-14),new Color(1,.84f,.62f));
            Lamp(freight,new Vector3(-76,3.8f,14),new Color(1,.84f,.62f));

            var power=Zone("East Power Workshop");
            Room(power,76,0,30,54);
            for(int z=-19;z<=19;z+=9) {
                Part(power,"Steel",new Vector3(86,.2f,z),new Vector3(5,.4f,4));
                Part(power,"Paint",new Vector3(86,1.35f,z),new Vector3(4.3f,2.3f,3.3f));
                Part(power,"Trim",new Vector3(83.79f,1.4f,z),new Vector3(.12f,1.6f,2.4f),false);
                for(int i=0;i<5;i++)Part(power,"Steel",new Vector3(83.7f,.9f+i*.22f,z),new Vector3(.12f,.08f,2.1f),false);
                Part(power,"Hazard",new Vector3(81,.015f,z),new Vector3(1,.03f,4),false);
            }
            for(int z=-15;z<=15;z+=15) {
                Part(power,"Steel",new Vector3(65,.6f,z),new Vector3(3,1.2f,1.2f));
                Part(power,"Rubber",new Vector3(65,1.24f,z),new Vector3(3.1f,.08f,1.3f));
                Spawn(power,new Vector3(65,1.46f,z));
            }
            Lamp(power,new Vector3(76,3.8f,-14),new Color(.72f,.85f,1));
            Lamp(power,new Vector3(76,3.8f,14),new Color(.72f,.85f,1));

            var tunnels=Zone("North Maintenance Network");
            Wall(tunnels,-34,54,58,true,4);Wall(tunnels,34,54,58,true,4);
            Wall(tunnels,-34,66,58,true,4);Wall(tunnels,34,66,58,true,4);
            for(int side=-1;side<=1;side+=2) {
                for(int x=8;x<=56;x+=8) {
                    Part(tunnels,"Steel",new Vector3(side*x,3.85f,60),new Vector3(.35f,.6f,11.5f));
                    Part(tunnels,"Rock",new Vector3(side*x,.3f,64.8f),new Vector3(3,.6f,1));
                }
                Spawn(tunnels,new Vector3(side*34,.3f,60));
                Lamp(tunnels,new Vector3(side*30,3.4f,60),new Color(1,.69f,.4f));
            }

            var arrival=Zone("South Arrival and Transfer");
            Room(arrival,0,-58,40,22);
            for(int side=-1;side<=1;side+=2) {
                Part(arrival,"Steel",new Vector3(side*12,.6f,-60),new Vector3(6,1.2f,1.5f));
                Part(arrival,"Rubber",new Vector3(side*12,1.24f,-60),new Vector3(6.2f,.08f,1.6f));
                Spawn(arrival,new Vector3(side*12,1.45f,-60));
                Lamp(arrival,new Vector3(side*10,3.8f,-58),new Color(.84f,.93f,1));
            }
            Part(arrival,"Hazard",new Vector3(0,.015f,-48),new Vector3(4,.03f,1),false);
            var course=Zone("South Climbing Gallery");
            Room(course,-55,-54,24,28);
            for(int i=0;i<6;i++){
                float y=.35f+i*.48f;
                Part(course,"Steel",new Vector3(-62,y,-63+i*3.4f),new Vector3(2.8f,.22f,2.5f));
                Part(course,"Steel",new Vector3(-63.4f,y*.5f,-63+i*3.4f),new Vector3(.14f,y,.14f));
            }
            Part(course,"Steel",new Vector3(-55,2.85f,-46),new Vector3(12,.22f,3));
            Part(course,"Steel",new Vector3(-55,3.35f,-44.55f),new Vector3(12,.8f,.12f));
            Spawn(course,new Vector3(-55,3.18f,-46));
            Lamp(course,new Vector3(-52,3.85f,-55),new Color(.85f,1,.85f));
            var routes=Zone("Transfer Corridors");
            for(int side=-1;side<=1;side+=2) {
                for(int x=24;x<=54;x+=10) {
                    Part(routes,"Trim",new Vector3(side*x,.025f,0),new Vector3(9.8f,.05f,.16f),false);
                    Part(routes,"Trim",new Vector3(side*x,.025f,4),new Vector3(9.8f,.05f,.16f),false);
                }
                for(int z=-34;z<=34;z+=12) {
                    Part(routes,"Hazard",new Vector3(side*59,.02f,z),new Vector3(.3f,.04f,3),false);
                }
            }
            var loading=Zone("South East Loading Depot");
            Room(loading,58,-53,28,30);
            for(int z=-62;z<=-44;z+=9) {
                Part(loading,"Steel",new Vector3(66,.25f,z),new Vector3(4,.5f,5));
                Part(loading,"Paint",new Vector3(66,1.45f,z),new Vector3(3.6f,1.9f,4.4f));
                Part(loading,"Steel",new Vector3(66,2.46f,z),new Vector3(3.9f,.12f,4.7f));
                Spawn(loading,new Vector3(53,.25f,z));
            }
            Lamp(loading,new Vector3(58,3.8f,-60),new Color(1,.9f,.75f));
            Lamp(loading,new Vector3(58,3.8f,-46),new Color(1,.9f,.75f));
            return spawns.ToArray();
        }
    }
}