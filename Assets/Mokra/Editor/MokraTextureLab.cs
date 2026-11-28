using UnityEngine;
using UnityEditor;
using System.IO;

namespace Mokra {
    public static class MokraTextureLab {
        const string path="Assets/Mokra/Textures";
        static readonly string[] names={"Concrete","Steel","Rust","FloorTile","HazardStripe","Water","Gold","Crystal","Fur","Corruption","CaveRock","Rubber"};
        [MenuItem("Mokra/Tools/Generate Original Textures")]
        public static void Generate(){
            Directory.CreateDirectory(path);Directory.CreateDirectory(path+"/Materials");
            foreach(var name in names){
                const int size=256;
                var tex=new Texture2D(size,size,TextureFormat.RGBA32,false);
                var pixels=new Color[size*size];
                for(int y=0;y<size;y++)for(int x=0;x<size;x++)pixels[y*size+x]=Pixel(name,x,y,size);
                tex.SetPixels(pixels);tex.Apply();
                string file=path+"/"+name+".png";
                File.WriteAllBytes(file,tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(file,ImportAssetOptions.ForceUpdate);
                var importer=(TextureImporter)AssetImporter.GetAtPath(file);
                importer.wrapMode=TextureWrapMode.Repeat;importer.filterMode=FilterMode.Bilinear;importer.mipmapEnabled=true;importer.maxTextureSize=256;importer.SaveAndReimport();
                string matPath=path+"/Materials/"+name+".mat";
                var mat=AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if(!mat){mat=new Material(Shader.Find("Standard"));AssetDatabase.CreateAsset(mat,matPath);}
                mat.mainTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(file);
                mat.SetFloat("_Metallic",name=="Gold"||name=="Steel"?.65f:0);
                mat.SetFloat("_Glossiness",name=="Water"||name=="Crystal"?.7f:.15f);
                EditorUtility.SetDirty(mat);
            }
            AssetDatabase.SaveAssets();AssetDatabase.Refresh();
            Debug.Log("Generated "+names.Length+" original textures and materials.");
        }
        static Color Pixel(string name,int x,int y,int size){
            float a=x/(float)size,b=y/(float)size;
            float n=Mathf.PerlinNoise(a*12+7,b*12+3);
            float fine=Mathf.PerlinNoise(a*92+23,b*92+9);
            float grain=.75f+n*.3f+fine*.12f;
            Color c;
            switch(name){
                case "Concrete":c=new Color(.39f,.40f,.39f)*grain;break;
                case "Steel":c=new Color(.39f,.44f,.48f)*(.8f+.25f*Mathf.PerlinNoise(a*90,b*4));break;
                case "Rust":c=Color.Lerp(new Color(.22f,.24f,.24f),new Color(.53f,.23f,.08f),Mathf.SmoothStep(0,1,n))*grain;break;
                case "FloorTile":c=x%64<3||y%64<3?new Color(.12f,.13f,.14f):new Color(.38f,.41f,.43f)*grain;break;
                case "HazardStripe":c=((x+y)/32)%2==0?new Color(.82f,.61f,.12f)*grain:new Color(.12f,.13f,.14f)*grain;break;
                case "Water":c=new Color(.08f,.25f,.34f)*(.75f+.25f*Mathf.Sin(a*45+n*5));break;
                case "Gold":c=new Color(.8f,.55f,.13f)*grain;break;
                case "Crystal":c=new Color(.19f,.58f,.7f)*(.65f+.55f*n);break;
                case "Fur":c=new Color(.68f,.62f,.56f)*(.68f+.35f*Mathf.PerlinNoise(a*125,b*16));break;
                case "Corruption":c=Color.Lerp(new Color(.1f,.12f,.16f),new Color(.29f,.42f,.37f),Mathf.Pow(n,3))*grain;break;
                case "CaveRock":c=new Color(.27f,.25f,.23f)*(.6f+n*.6f);break;
                default:c=new Color(.12f,.14f,.15f)*grain;break;
            }
            c.a=1;return c;
        }
    }
}