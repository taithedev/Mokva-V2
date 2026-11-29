using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Mokra {
    [DefaultExecutionOrder(-150)]
    public sealed class MokraSectorGrid : MonoBehaviour {
        public static MokraSectorGrid Active {get;private set;}
        const int Min=-4, Max=5;
        const float W=192f, D=216f, H=6f, Gap=12f;
        readonly Dictionary<Vector2Int,GameObject> loaded=new Dictionary<Vector2Int,GameObject>();
        readonly Dictionary<Vector3,Mesh> tiled=new Dictionary<Vector3,Mesh>();
        readonly List<Vector2Int> stale=new List<Vector2Int>();
        MokraPlayer player;
        Material floor,wall,trim;
        Vector2Int cell=new Vector2Int(int.MinValue,int.MinValue);
        public string Location => cell==Vector2Int.zero ? "CENTRAL HUB" : "SECTOR "+(cell.x-Min+1)+"-"+(cell.y-Min+1);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install(){
            SceneManager.sceneLoaded-=OnScene;
            SceneManager.sceneLoaded+=OnScene;
            OnScene(SceneManager.GetActiveScene(),LoadSceneMode.Single);
        }
        static void OnScene(Scene scene,LoadSceneMode mode){
            if(scene.name!="TestMap"||!scene.isLoaded)return;
            foreach(var root in scene.GetRootGameObjects()){
                if(!root.TryGetComponent<MokraPlayer>(out var player))continue;
                if(player.GetComponent<MokraSectorGrid>())return;
                player.gameObject.AddComponent<MokraSectorGrid>();
                return;
            }
        }
        void Awake(){
            player=GetComponent<MokraPlayer>();
            if(!player){enabled=false;return;}
            Active=this;
            var scene=gameObject.scene;
            int gates=0;
            foreach(var root in scene.GetRootGameObjects()){
                if(root.name=="Floor"&&!floor&&root.TryGetComponent<Renderer>(out var f))floor=f.sharedMaterial;
                if(root.name=="Wall"){
                    if(!wall&&root.TryGetComponent<Renderer>(out var r))wall=r.sharedMaterial;
                    Vector3 p=root.transform.position;
                    if((Mathf.Abs(Mathf.Abs(p.x)-96f)<.1f&&Mathf.Abs(p.z-6f)<.1f)||
                       (Mathf.Abs(Mathf.Abs(p.z)-108f)<.1f&&Mathf.Abs(p.x-6f)<.1f)){
                        root.SetActive(false);gates++;
                    }
                }
                if(!trim&&root.name=="Support Column"&&root.TryGetComponent<Renderer>(out var t))trim=t.sharedMaterial;
            }
            if(gates!=4)Debug.LogWarning("Mokra expansion: expected four legacy boundary gates, found "+gates+".");
            var recovery=GetComponent<MokraRecovery>();
            if(recovery)recovery.facilityHalfExtents=new Vector2(1060,1192);
            Refresh();
        }
        void Update()=>Refresh();
        void Refresh(){
            var pos=player.transform.position;
            var next=new Vector2Int(Mathf.Clamp(Mathf.FloorToInt((pos.x+W*.5f)/W),Min,Max),Mathf.Clamp(Mathf.FloorToInt((pos.z+D*.5f)/D),Min,Max));
            if(next==cell)return;
            cell=next;stale.Clear();
            foreach(var entry in loaded)if(Mathf.Abs(entry.Key.x-cell.x)>1||Mathf.Abs(entry.Key.y-cell.y)>1)stale.Add(entry.Key);
            foreach(var key in stale){var sector=loaded[key];loaded.Remove(key);if(sector){sector.SetActive(false);Destroy(sector);}}
            for(int x=Mathf.Max(Min,cell.x-1);x<=Mathf.Min(Max,cell.x+1);x++)
                for(int z=Mathf.Max(Min,cell.y-1);z<=Mathf.Min(Max,cell.y+1);z++){
                    var key=new Vector2Int(x,z);
                    if(key==Vector2Int.zero||loaded.ContainsKey(key))continue;
                    loaded.Add(key,Build(key));
                }
        }
        GameObject Build(Vector2Int key){
            var sector=new GameObject("Mokra Sector "+key.x+" "+key.y);
            SceneManager.MoveGameObjectToScene(sector,gameObject.scene);
            sector.transform.position=new Vector3(key.x*W,0,key.y*D);
            Transform parent=sector.transform;
            void Box(string name,float x,float y,float z,float sx,float sy,float sz,Material mat){
                var obj=GameObject.CreatePrimitive(PrimitiveType.Cube);
                obj.name=name;obj.transform.SetParent(parent,false);
                obj.transform.localPosition=new Vector3(x,y,z);
                obj.transform.localScale=new Vector3(sx,sy,sz);
                if(mat)obj.GetComponent<Renderer>().sharedMaterial=mat;
                Tile(obj,new Vector3(sx,sy,sz));
            }
            void XWall(float z,float a,float b,float opening,bool door){
                if(!door){Box("Wall", (a+b)*.5f,H*.5f,z,b-a,H,.5f,wall);return;}
                float left=opening-Gap*.5f,right=opening+Gap*.5f;
                if(left>a)Box("Wall",(a+left)*.5f,H*.5f,z,left-a,H,.5f,wall);
                if(b>right)Box("Wall",(right+b)*.5f,H*.5f,z,b-right,H,.5f,wall);
                Box("Door header",opening,H-.5f,z,Gap,1,.5f,wall);
            }
            void ZWall(float x,float a,float b,float opening,bool door){
                if(!door){Box("Wall",x,H*.5f,(a+b)*.5f,.5f,H,b-a,wall);return;}
                float left=opening-Gap*.5f,right=opening+Gap*.5f;
                if(left>a)Box("Wall",x,H*.5f,(a+left)*.5f,.5f,H,left-a,wall);
                if(b>right)Box("Wall",x,H*.5f,(right+b)*.5f,.5f,H,b-right,wall);
                Box("Door header",x,H-.5f,opening,.5f,1,Gap,wall);
            }
            Box("Sector floor",0,-.25f,0,W,.5f,D,floor);
            Box("Sector ceiling",0,H+.2f,0,W,.4f,D,wall);
            XWall(-D*.5f+.25f,-W*.5f,W*.5f,6,key.y>Min);
            XWall(D*.5f-.25f,-W*.5f,W*.5f,6,key.y<Max);
            ZWall(-W*.5f+.25f,-D*.5f,D*.5f,6,key.x>Min);
            ZWall(W*.5f-.25f,-D*.5f,D*.5f,6,key.x<Max);
            foreach(float x in new[]{0f,12f}){
                ZWall(x,-D*.5f,0,-48,true);
                ZWall(x,12,D*.5f,60,true);
            }
            foreach(float z in new[]{0f,12f}){
                XWall(z,-W*.5f,0,-48,true);
                XWall(z,12,W*.5f,54,true);
            }
            int pattern=Mathf.Abs(key.x*17+key.y*31)%4;
            foreach(int side in new[]{-1,1})foreach(int depth in new[]{-1,1}){
                float cx=side<0?-48:54,cz=depth<0?-54:60;
                for(int i=0;i<3;i++){
                    float x=cx+(i-1)*18f;
                    if(pattern==0)Box("Freight rack",x,1.5f,cz+depth*16,4,3,10,trim?trim:wall);
                    if(pattern==1)Box("Climbing platform",x,.4f+i*.65f,cz+depth*16,6,.8f+i*1.3f,5,trim?trim:wall);
                    if(pattern==2)Box("Utility column",x,3,cz+depth*16,3,6,3,trim?trim:wall);
                    if(pattern==3)Box("Storage island",x,1,cz+depth*16,8,2,6,trim?trim:wall);
                }
            }
            return sector;
        }
        void Tile(GameObject obj,Vector3 size) {
            var filter=obj.GetComponent<MeshFilter>();
            if(!tiled.TryGetValue(size,out var mesh)) {
                mesh=Instantiate(filter.sharedMesh);
                mesh.name="Mokra streamed surface";
                var vertices=mesh.vertices;
                var normals=mesh.normals;
                var uv=mesh.uv;
                for(int i=0;i<uv.Length;i++) {
                    Vector3 p=Vector3.Scale(vertices[i],size);
                    Vector3 n=normals[i];
                    uv[i]=Mathf.Abs(n.y)>.5f?new Vector2(p.x,p.z)/2.8f:
                        Mathf.Abs(n.x)>.5f?new Vector2(p.z,p.y)/2.8f:new Vector2(p.x,p.y)/2.8f;
                }
                mesh.uv=uv;
                mesh.RecalculateTangents();
                mesh.UploadMeshData(true);
                tiled.Add(size,mesh);
            }
            filter.sharedMesh=mesh;
        }
        void OnDestroy(){
            if(Active==this)Active=null;
            foreach(var sector in loaded.Values)if(sector)Destroy(sector);
            loaded.Clear();
            foreach(var mesh in tiled.Values)if(mesh)Destroy(mesh);
            tiled.Clear();
        }
    }
}
