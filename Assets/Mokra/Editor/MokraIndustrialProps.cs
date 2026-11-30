using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Mokra {
    public static class MokraIndustrialProps {
        const string Root="Assets/Mokra/Environment/Props";
        static readonly string[] names={"Steel","Dark","Paint","Amber","Rubber","Glass","Concrete","Wood","Copper","White","Red","Blue","Brass"};
        static readonly Color[] palette={new Color(.3f,.34f,.36f),new Color(.1f,.13f,.15f),new Color(.18f,.32f,.29f),new Color(.78f,.43f,.1f),new Color(.035f,.045f,.05f),new Color(.19f,.42f,.48f),new Color(.47f,.47f,.43f),new Color(.35f,.23f,.14f),new Color(.52f,.25f,.12f),new Color(.76f,.79f,.73f),new Color(.52f,.12f,.1f),new Color(.13f,.29f,.51f),new Color(.63f,.46f,.19f)};
        #region Build
        [MenuItem("Mokra/Environment/Build Industrial Prop Collection")]
        public static void Build(){
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play Mode before building props");
            MokraWorkshopAssets.Ensure(Root+"/Meshes");MokraWorkshopAssets.Ensure(Root+"/Materials");MokraWorkshopAssets.Ensure(Root+"/Prefabs");
            var material=Atlas();var report=new List<object>();
            var sources=Directory.GetFiles("Assets/Mokra/Art/EnvironmentModels","*.obj",SearchOption.AllDirectories).Where(p=>!p.Contains("Collectibles")&&(!p.Contains("Architecture")||p.EndsWith("WallVent.obj"))).Concat(Directory.Exists(Root+"/Sources")?Directory.GetFiles(Root+"/Sources","*.obj"):Array.Empty<string>()).OrderBy(p=>p).ToArray();
            foreach(var file in sources)for(int variant=0;variant<2;variant++){
                string label=Path.GetFileNameWithoutExtension(file)+(variant==0?" Facility":" Oxide");string meshPath=Root+"/Meshes/"+label+".asset";
                var mesh=ReadMesh(file,variant);mesh.name=label;
                var previous=AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);if(previous){EditorUtility.CopySerialized(mesh,previous);UnityEngine.Object.DestroyImmediate(mesh);mesh=previous;}else AssetDatabase.CreateAsset(mesh,meshPath);
                var root=new GameObject(label);root.AddComponent<MeshFilter>().sharedMesh=mesh;var renderer=root.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;renderer.receiveGI=ReceiveGI.Lightmaps;renderer.scaleInLightmap=.5f;
                Colliders(root,mesh,file);
                foreach(var transform in root.GetComponentsInChildren<Transform>())GameObjectUtility.SetStaticEditorFlags(transform.gameObject,StaticEditorFlags.BatchingStatic|StaticEditorFlags.ContributeGI|StaticEditorFlags.OccludeeStatic|StaticEditorFlags.ReflectionProbeStatic);
                var saved=PrefabUtility.SaveAsPrefabAsset(root,Root+"/Prefabs/"+label+".prefab");if(!saved)throw new InvalidOperationException("Prefab save failed: "+label);
                report.Add(new{name=label,triangles=mesh.triangles.Length/3,vertices=mesh.vertexCount,lightmapUv=mesh.uv2.Length,colliders=root.GetComponentsInChildren<Collider>().Length});UnityEngine.Object.DestroyImmediate(root);
            }
            AssetDatabase.SaveAssets();File.WriteAllText("Logs/MokraIndustrialProps.json",Newtonsoft.Json.JsonConvert.SerializeObject(report,Newtonsoft.Json.Formatting.Indented));Place();
        }
        static Material Atlas(){
            const int size=256,tile=64;var texture=new Texture2D(size,size,TextureFormat.RGB24,false);var surface=new Texture2D(size,size,TextureFormat.RGBA32,false);
            for(int y=0;y<size;y++)for(int x=0;x<size;x++){
                int slot=x/tile+(y/tile)*4;var baseColor=palette[Mathf.Min(slot,palette.Length-1)];uint hash=unchecked((uint)(x*374761393+y*668265263));hash=(hash^(hash>>13))*1274126177;float grain=((hash&255)/255f-.5f)*.09f;
                bool wood=slot==7;float wear=wood?Mathf.Sin((x%tile)*.85f+Mathf.Sin(y*.07f)*.5f)*.06f:((x%tile==5||y%tile==6)?-.025f:0);
                texture.SetPixel(x,y,baseColor*(1+grain+wear));float metal=slot==0||slot==8||slot==12?.65f:wood||slot==4?0:.2f;surface.SetPixel(x,y,new Color(metal,metal,metal,wood?.15f:.3f));
            }
            File.WriteAllBytes(Root+"/Materials/FacilityAtlas.png",texture.EncodeToPNG());File.WriteAllBytes(Root+"/Materials/FacilitySurface.png",surface.EncodeToPNG());UnityEngine.Object.DestroyImmediate(texture);UnityEngine.Object.DestroyImmediate(surface);
            foreach(var name in new[]{"FacilityAtlas","FacilitySurface"}){string path=Root+"/Materials/"+name+".png";AssetDatabase.ImportAsset(path);var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.maxTextureSize=256;importer.mipmapEnabled=true;importer.wrapMode=TextureWrapMode.Clamp;importer.sRGBTexture=name=="FacilityAtlas";importer.textureCompression=TextureImporterCompression.Compressed;importer.SaveAndReimport();}
            string matPath=Root+"/Materials/Facility Industrial.mat";var material=AssetDatabase.LoadAssetAtPath<Material>(matPath);if(!material){material=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(material,matPath);}material.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"/Materials/FacilityAtlas.png"));material.SetColor("_BaseColor",Color.white);material.SetTexture("_MetallicGlossMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"/Materials/FacilitySurface.png"));material.SetFloat("_Metallic",1);material.SetFloat("_Smoothness",.7f);material.EnableKeyword("_METALLICSPECGLOSSMAP");material.enableInstancing=true;EditorUtility.SetDirty(material);return material;
        }
        static Mesh ReadMesh(string path,int variant){
            var source=new List<Vector3>();var sourceUV=new List<Vector2>();var normals=new List<Vector3>();var vertices=new List<Vector3>();var outputNormals=new List<Vector3>();var uv=new List<Vector2>();var triangles=new List<int>();int material=0;
            float Number(string value)=>float.Parse(value,CultureInfo.InvariantCulture);Vector3 Map(Vector3 v)=>new Vector3(v.x,v.z,-v.y);
            foreach(string line in File.ReadLines(path)){
                var p=line.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);if(p.Length==0)continue;
                if(p[0]=="v")source.Add(Map(new Vector3(Number(p[1]),Number(p[2]),Number(p[3]))));
                else if(p[0]=="vn")normals.Add(Map(new Vector3(Number(p[1]),Number(p[2]),Number(p[3]))));
                else if(p[0]=="vt")sourceUV.Add(new Vector2(Number(p[1]),Number(p[2])));
                else if(p[0]=="usemtl"){material=Mathf.Max(0,Array.IndexOf(names,p[1]));if(variant==1){if(material==2)material=10;else if(material==7&&path.EndsWith("SupplyCrate.obj"))material=0;else if(material==0)material=8;}}
                else if(p[0]=="f"){
                    int begin=vertices.Count;Vector2 min=Vector2.positiveInfinity,max=Vector2.negativeInfinity;
                    for(int j=1;j<p.Length;j++){var fields=p[j].Split('/');if(fields.Length>1&&fields[1].Length>0){Vector2 coordinate=sourceUV[int.Parse(fields[1])-1];min=Vector2.Min(min,coordinate);max=Vector2.Max(max,coordinate);}}
                    for(int i=1;i<p.Length;i++){var index=p[i].Split('/');int vi=int.Parse(index[0]);vertices.Add(source[vi>0?vi-1:source.Count+vi]);Vector2 v=index.Length>1&&index[1].Length>0?sourceUV[int.Parse(index[1])-1]:Vector2.zero;v=new Vector2(max.x-min.x>.0001f?(v.x-min.x)/(max.x-min.x):.5f,max.y-min.y>.0001f?(v.y-min.y)/(max.y-min.y):.5f);uv.Add(new Vector2((material%4+(4+v.x*56)/64f)/4f,(material/4+(4+v.y*56)/64f)/4f));outputNormals.Add(index.Length>2&&index[2].Length>0?normals[int.Parse(index[2])-1]:Vector3.up);}
                    for(int i=1;i<p.Length-2;i++){triangles.Add(begin);triangles.Add(begin+i);triangles.Add(begin+i+1);}
                }
            }
            var mesh=new Mesh();mesh.SetVertices(vertices);mesh.SetNormals(outputNormals);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);mesh.RecalculateBounds();mesh.RecalculateTangents();Unwrapping.GenerateSecondaryUVSet(mesh);return mesh;
        }
        static void Colliders(GameObject root,Mesh mesh,string file){
            var b=mesh.bounds;
            if(file.Contains("Shelf")){for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2)Box(new Vector3(b.center.x+x*(b.extents.x-.04f),b.center.y,b.center.z+z*(b.extents.z-.04f)),new Vector3(.08f,b.size.y,.08f));for(int i=0;i<4;i++)Box(new Vector3(b.center.x,b.min.y+.1f+(b.size.y-.2f)*i/3,b.center.z),new Vector3(b.size.x,.07f,b.size.z));}
            else if(file.Contains("Pipe")||file.Contains("Valve")||file.Contains("Cable")||file.Contains("Conduit")||file.Contains("Duct")){root.AddComponent<MeshCollider>().sharedMesh=mesh;}
            else if(file.Contains("Drum")||file.Contains("Tank")){var capsule=root.AddComponent<CapsuleCollider>();capsule.center=b.center;capsule.height=b.size.y;capsule.radius=Mathf.Max(b.extents.x,b.extents.z);}
            else Box(b.center,b.size);
            void Box(Vector3 center,Vector3 size){var box=root.AddComponent<BoxCollider>();box.center=center;box.size=size;}
        }
        #endregion
        #region Placement
        [MenuItem("Mokra/Environment/Place Industrial Props Near Spawn")]
        public static void Place(){
            if(EditorApplication.isPlaying)return;var binding=UnityEngine.Object.FindObjectOfType<MokraTrackedAvatarBinding>();if(!binding)return;var previous=GameObject.Find("Mokra Industrial Dressing");if(previous)return;
            var holder=new GameObject("Mokra Industrial Dressing");Vector3 origin=binding.transform.position;int placed=0;var used=new List<Vector3>();string[] choices={"SupplyCrate Facility","OilDrum Oxide","StorageShelf Facility","Pump Facility","Pallet Facility","ShippingCase Oxide"};
            Physics.SyncTransforms();for(int i=0;i<32&&placed<8;i++){
                Vector3 direction=Quaternion.Euler(0,i*11.25f,0)*Vector3.forward;Vector3 from=origin+Vector3.up*.4f;
                if(!Physics.Raycast(from,direction,out var wall,14,1,QueryTriggerInteraction.Ignore)||wall.distance<4||Mathf.Abs(wall.normal.y)>.1f)continue;
                string path=Root+"/Prefabs/"+choices[placed%choices.Length]+".prefab";var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);var bounds=prefab.GetComponent<MeshFilter>().sharedMesh.bounds;
                Quaternion rotation=Quaternion.LookRotation(wall.normal);Vector3 at=wall.point+wall.normal*(bounds.extents.z+.12f);if(used.Any(v=>(v-at).sqrMagnitude<6.25f))continue;
                if(!Physics.Raycast(at+Vector3.up*1.5f,Vector3.down,out var floor,4,1,QueryTriggerInteraction.Ignore)||floor.normal.y<.95f)continue;
                at.y=floor.point.y-bounds.min.y+.015f;Vector3 center=at+rotation*bounds.center;Vector3 half=bounds.extents-new Vector3(.03f,.03f,.03f);
                if(Physics.CheckBox(center,half,rotation,1,QueryTriggerInteraction.Ignore))continue;
                bool supported=true;foreach(int side in new[]{-1,1})if(!Physics.Raycast(at+rotation*new Vector3(bounds.extents.x*side,.4f,0),Vector3.down,.6f,1,QueryTriggerInteraction.Ignore))supported=false;if(!supported)continue;
                var item=(GameObject)PrefabUtility.InstantiatePrefab(prefab,holder.transform);item.transform.SetPositionAndRotation(at,rotation);used.Add(at);placed++;Physics.SyncTransforms();
            }
            if(placed==0){UnityEngine.Object.DestroyImmediate(holder);throw new InvalidOperationException("No safe wall locations found for industrial dressing");}
            var scene=holder.scene;EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);File.WriteAllText("Logs/MokraIndustrialPlacement.txt",placed+" props placed near room edges, minimum 4m from initial spawn ray origin; floor support and collider overlap checked. Existing lightmaps preserved.");
        }
        #endregion
    }
}
