using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
namespace Mokra {
    public static class MokraRetroAssets {
        #region Original Pixel Typeface
        public static void Typeface(){
            const string nativePath="Assets/Mokra/Resources/MokraTerminalTypeface.ttf";
            if(System.IO.File.Exists(nativePath)){
                AssetDatabase.ImportAsset(nativePath);var importer=AssetImporter.GetAtPath(nativePath) as TrueTypeFontImporter;
                if(importer&&importer.fontRenderingMode!=FontRenderingMode.HintedRaster){importer.fontRenderingMode=FontRenderingMode.HintedRaster;importer.includeFontData=true;importer.SaveAndReimport();}
                return;
            }
            const string folder="Assets/Mokra/Resources/";
            var patterns=new Dictionary<char,string>();
            string[] glyphs={
                "A:01110/10001/10001/11111/10001/10001/10001","B:11110/10001/10001/11110/10001/10001/11110","C:01111/10000/10000/10000/10000/10000/01111","D:11110/10001/10001/10001/10001/10001/11110","E:11111/10000/10000/11110/10000/10000/11111","F:11111/10000/10000/11110/10000/10000/10000","G:01111/10000/10000/10111/10001/10001/01111","H:10001/10001/10001/11111/10001/10001/10001","I:11111/00100/00100/00100/00100/00100/11111","J:00111/00010/00010/00010/10010/10010/01100","K:10001/10010/10100/11000/10100/10010/10001","L:10000/10000/10000/10000/10000/10000/11111","M:10001/11011/10101/10101/10001/10001/10001","N:10001/11001/10101/10011/10001/10001/10001","O:01110/10001/10001/10001/10001/10001/01110","P:11110/10001/10001/11110/10000/10000/10000","Q:01110/10001/10001/10001/10101/10010/01101","R:11110/10001/10001/11110/10100/10010/10001","S:01111/10000/10000/01110/00001/00001/11110","T:11111/00100/00100/00100/00100/00100/00100","U:10001/10001/10001/10001/10001/10001/01110","V:10001/10001/10001/10001/10001/01010/00100","W:10001/10001/10001/10101/10101/11011/10001","X:10001/10001/01010/00100/01010/10001/10001","Y:10001/10001/01010/00100/00100/00100/00100","Z:11111/00001/00010/00100/01000/10000/11111",
                "0:01110/10001/10011/10101/11001/10001/01110","1:00100/01100/00100/00100/00100/00100/01110","2:01110/10001/00001/00010/00100/01000/11111","3:11110/00001/00001/01110/00001/00001/11110","4:00010/00110/01010/10010/11111/00010/00010","5:11111/10000/10000/11110/00001/00001/11110","6:01110/10000/10000/11110/10001/10001/01110","7:11111/00001/00010/00100/01000/01000/01000","8:01110/10001/10001/01110/10001/10001/01110","9:01110/10001/10001/01111/00001/00001/01110",
                ".:00000/00000/00000/00000/00000/00110/00110",",:00000/00000/00000/00000/00110/00100/01000",":00000/00110/00110/00000/00110/00110/00000",";:00000/00110/00110/00000/00110/00100/01000","!:00100/00100/00100/00100/00100/00000/00100","?:01110/10001/00001/00010/00100/00000/00100","-:00000/00000/00000/11111/00000/00000/00000","_:00000/00000/00000/00000/00000/00000/11111","/:00001/00001/00010/00100/01000/10000/10000","\\:10000/10000/01000/00100/00010/00001/00001","+:00000/00100/00100/11111/00100/00100/00000","=:00000/00000/11111/00000/11111/00000/00000",">:10000/01000/00100/00010/00100/01000/10000","<:00001/00010/00100/01000/00100/00010/00001","[:01110/01000/01000/01000/01000/01000/01110","]:01110/00010/00010/00010/00010/00010/01110","(:00010/00100/01000/01000/01000/00100/00010","):01000/00100/00010/00010/00010/00100/01000","#:01010/11111/01010/01010/11111/01010/01010","*:00000/10101/01110/11111/01110/10101/00000","@:01110/10001/10111/10101/10111/10000/01111","%:11001/11010/00010/00100/01000/01011/10011","|:00100/00100/00100/00100/00100/00100/00100","':00100/00100/00000/00000/00000/00000/00000"};
            foreach(string glyph in glyphs){int split=glyph.IndexOf(':');if(split<1){patterns[':']="00000/00110/00110/00000/00110/00110/00000";continue;}patterns[glyph[0]]=glyph.Substring(split+1);}
            patterns[':']="00000/00110/00110/00000/00110/00110/00000";
            var texture=new Texture2D(128,128,TextureFormat.RGBA32,false){name="Mokra original pixel glyphs",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};var pixels=new Color32[128*128];
            var chars=new List<CharacterInfo>();for(int code=32;code<127;code++){
                int cell=code-32,x=(cell%16)*8+1,y=(cell/16)*12+1;char key=char.ToUpperInvariant((char)code);string pattern=patterns.TryGetValue(key,out var value)?value:code==32?"00000/00000/00000/00000/00000/00000/00000":patterns['?'];var rows=pattern.Split('/');
                for(int row=0;row<7;row++)for(int col=0;col<5;col++)if(rows[row][col]=='1')pixels[(y+6-row)*128+x+col]=new Color32(255,255,255,255);
                chars.Add(new CharacterInfo{index=code,size=0,minX=0,maxX=5,minY=0,maxY=7,advance=6,uvBottomLeft=new Vector2(x/128f,y/128f),uvBottomRight=new Vector2((x+5)/128f,y/128f),uvTopLeft=new Vector2(x/128f,(y+7)/128f),uvTopRight=new Vector2((x+5)/128f,(y+7)/128f)});
            }
            texture.SetPixels32(pixels);texture.Apply();var existing=AssetDatabase.LoadAssetAtPath<Texture2D>(folder+"MokraTerminalGlyphs.asset");if(existing){EditorUtility.CopySerialized(texture,existing);UnityEngine.Object.DestroyImmediate(texture);texture=existing;}else AssetDatabase.CreateAsset(texture,folder+"MokraTerminalGlyphs.asset");
            var material=AssetDatabase.LoadAssetAtPath<Material>(folder+"MokraTerminalPixel.mat");if(!material){material=new Material(Shader.Find("GUI/Text Shader"));AssetDatabase.CreateAsset(material,folder+"MokraTerminalPixel.mat");}material.mainTexture=texture;
            var font=AssetDatabase.LoadAssetAtPath<Font>(folder+"MokraTerminalPixel.fontsettings");if(!font){font=new Font("MokraTerminalPixel");AssetDatabase.CreateAsset(font,folder+"MokraTerminalPixel.fontsettings");}font.material=material;font.characterInfo=chars.ToArray();
            var settings=new SerializedObject(font);foreach(var setting in new[]{("m_FontSize",8),("m_Ascent",7),("m_LineSpacing",9)}){var property=settings.FindProperty(setting.Item1);if(property!=null){if(property.propertyType==SerializedPropertyType.Float)property.floatValue=setting.Item2;else property.intValue=setting.Item2;}}settings.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(font);EditorUtility.SetDirty(material);EditorUtility.SetDirty(texture);
        }
        public static void NormalizeKeyLegends(){
            void Normalize(GameObject root){foreach(var text in root.GetComponentsInChildren<TextMesh>(true))if(text.name=="Key legend"&&text.font&&!text.font.dynamic&&(text.fontSize!=0||text.fontStyle!=FontStyle.Normal)){text.fontSize=0;text.fontStyle=FontStyle.Normal;EditorUtility.SetDirty(text);}}
            foreach(var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())Normalize(root);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            foreach(string path in new[]{"Assets/Mokra/Prefabs/Mokra Local Player.prefab","Assets/Mokra/Mokra OS/Prefabs/Mokra Spawn Screen.prefab"}){
                var root=PrefabUtility.LoadPrefabContents(path);try{Normalize(root);PrefabUtility.SaveAsPrefabAsset(root,path);}finally{PrefabUtility.UnloadPrefabContents(root);}
            }
        }
        #endregion
        #region Original CRT Meshes
        static Vector3[] Ring(float w,float h,float r,float z)=>new[]{new Vector3(-w+r,h,z),new Vector3(w-r,h,z),new Vector3(w,h-r,z),new Vector3(w,-h+r,z),new Vector3(w-r,-h,z),new Vector3(-w+r,-h,z),new Vector3(-w,-h+r,z),new Vector3(-w,h-r,z)};
        public static Mesh ShellMesh(string name,Vector3[] front,Vector3[] back,bool fill){
            var vertices=new List<Vector3>();var triangles=new List<int>();
            for(int i=0;i<8;i++){int n=(i+1)%8,k=vertices.Count;vertices.Add(front[i]);vertices.Add(front[n]);vertices.Add(back[n]);vertices.Add(back[i]);triangles.AddRange(fill?new[]{k,k+2,k+1,k,k+3,k+2}:new[]{k,k+1,k+2,k,k+2,k+3});}
            if(fill)for(int i=1;i<7;i++){int k=vertices.Count;vertices.Add(front[0]);vertices.Add(front[i]);vertices.Add(front[i+1]);triangles.AddRange(new[]{k,k+1,k+2});}
            var mesh=new Mesh{name=name};mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);var uv=new Vector2[vertices.Count];for(int i=0;i<uv.Length;i++)uv[i]=new Vector2(vertices[i].x*.5f+.5f,vertices[i].y*.5f+.5f);mesh.uv=uv;mesh.RecalculateNormals();Unwrapping.GenerateSecondaryUVSet(mesh);return mesh;
        }
        static Mesh Persist(Mesh mesh){string path="Assets/Mokra/Mokra OS/Prefabs/"+mesh.name+".asset";var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(existing){EditorUtility.CopySerialized(mesh,existing);UnityEngine.Object.DestroyImmediate(mesh);return existing;}AssetDatabase.CreateAsset(mesh,path);return mesh;}
        public static void Crt(Transform parent,List<GameObject> parts,Material shell,Material trim,Material rubber){
            void Part(string name,Mesh mesh,Material material){var go=new GameObject(name);go.transform.SetParent(parent,false);go.AddComponent<MeshFilter>().sharedMesh=Persist(mesh);go.AddComponent<MeshRenderer>().sharedMaterial=material;parts.Add(go);}
            Part("Deep tapered CRT cabinet",ShellMesh("Mokra CRT cabinet",Ring(.82f,.65f,.055f,.02f),Ring(.59f,.47f,.07f,.84f),true),shell);
            Part("Chamfered CRT bezel",ShellMesh("Mokra CRT bezel",Ring(.84f,.67f,.055f,-.14f),Ring(.715f,.54f,.025f,-.09f),false),trim);
            Part("CRT inset surround",ShellMesh("Mokra CRT inner lip",Ring(.715f,.54f,.025f,-.09f),Ring(.704f,.53f,.012f,-.065f),false),rubber);
            var collision=parent.gameObject.AddComponent<BoxCollider>();collision.center=new Vector3(0,0,.43f);collision.size=new Vector3(1.64f,1.3f,.82f);
        }
        public static Mesh Keycap(){var mesh=ShellMesh("Mokra sculpted keycap",Ring(.45f,.38f,.04f,-.5f),Ring(.5f,.5f,.04f,.5f),true);var vertices=mesh.vertices;for(int i=0;i<vertices.Length;i++)vertices[i]=Quaternion.Euler(90,0,0)*vertices[i];mesh.vertices=vertices;mesh.RecalculateNormals();return Persist(mesh);}
        public static Material Finish(Material material){
            const string path="Assets/Mokra/Mokra OS/Prefabs/Mokra aged polymer.asset";var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(path);if(!texture){texture=new Texture2D(64,64,TextureFormat.RGBA32,false){name="Mokra aged polymer",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Repeat};var colors=new Color[4096];for(int y=0;y<64;y++)for(int x=0;x<64;x++){uint hash=(uint)((x/2)*374761393+(y/2)*668265263);hash=(hash^(hash>>13))*1274126177;float noise=(hash&255)/255f;float edge=Mathf.Min(Mathf.Min(x,63-x),Mathf.Min(y,63-y))<3?.8f:1;colors[y*64+x]=new Color(1,.97f,.86f)*Mathf.Lerp(.72f,1,noise)*edge;}texture.SetPixels(colors);texture.Apply();AssetDatabase.CreateAsset(texture,path);}material.SetTexture("_BaseMap",texture);return material;
        }
        #endregion
    }
}
