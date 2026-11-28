using UnityEngine;
using UnityEditor;
using System.IO;

namespace Mokra {
    public static class MokraTextureLab {
        const string path="Assets/Mokra/Textures";
        const string Revision="6";
        static readonly string[] names={"Concrete","Steel","Rust","FloorTile","HazardStripe","Water","Gold","Crystal","Fur","Corruption","CaveRock","Rubber","PaintedSteel","Wood","DarkTrim","TreadPlate","GlazedBrick"};
        [MenuItem("Mokra/Tools/Generate Original Textures")]
        public static void Generate(){ GenerateInternal(true); }
        public static void EnsureGenerated(){ GenerateInternal(false); }
        static void GenerateInternal(bool force){
            string revisionFile=path+"/TextureRevision.txt";
            if(!force&&File.Exists(revisionFile)&&File.ReadAllText(revisionFile)==Revision){
                bool valid=true;
                foreach(var name in names){
                    var mat=AssetDatabase.LoadAssetAtPath<Material>(path+"/Materials/"+name+".mat");
                    if(!mat||!mat.mainTexture||!mat.GetTexture("_BumpMap")||!mat.GetTexture("_MetallicGlossMap")){valid=false;break;}
                }
                if(valid)return;
            }
            Directory.CreateDirectory(path);Directory.CreateDirectory(path+"/Materials");
            AssetDatabase.Refresh();
            foreach(var name in names){
                const int size=512;
                var tex=new Texture2D(size,size,TextureFormat.RGBA32,false);
                var pixels=new Color[size*size];
                for(int y=0;y<size;y++)for(int x=0;x<size;x++)pixels[y*size+x]=Pixel(name,x,y,size);
                tex.SetPixels(pixels);tex.Apply();
                string file=path+"/"+name+".png";
                File.WriteAllBytes(file,tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(file,ImportAssetOptions.ForceUpdate);
                var importer=(TextureImporter)AssetImporter.GetAtPath(file);
                importer.wrapMode=TextureWrapMode.Repeat;importer.filterMode=FilterMode.Trilinear;importer.anisoLevel=8;importer.mipmapEnabled=true;importer.maxTextureSize=512;importer.SaveAndReimport();
                string matPath=path+"/Materials/"+name+".mat";
                var mat=AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if(!mat){mat=new Material(Shader.Find("Standard"));AssetDatabase.CreateAsset(mat,matPath);}
                mat.mainTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(file);
                mat.mainTextureScale=Vector2.one;mat.color=Color.white;
                mat.SetTexture("_BumpMap",NormalMap(name,pixels,size));mat.EnableKeyword("_NORMALMAP");
                mat.SetFloat("_BumpScale",name=="Concrete"||name=="CaveRock"?.8f:.45f);
                mat.SetFloat("_Metallic",name=="Gold"||name=="Steel"||name=="TreadPlate"?.65f:name=="PaintedSteel"||name=="Rust"?.25f:0);
                mat.SetTexture("_MetallicGlossMap",SurfaceMap(name,pixels,size));
                mat.EnableKeyword("_METALLICGLOSSMAP");mat.SetFloat("_GlossMapScale",1);mat.SetFloat("_Glossiness",.5f);
                EditorUtility.SetDirty(mat);
            }
            File.WriteAllText(revisionFile,Revision);
            AssetDatabase.SaveAssets();AssetDatabase.Refresh();
            Debug.Log("Generated "+names.Length+" original textures and materials.");
        }
        static Texture2D SurfaceMap(string name,Color[] pixels,int size) {
            var tex=new Texture2D(size,size,TextureFormat.RGBA32,false,true);
            var output=new Color[pixels.Length];
            float metal=name=="Gold"?.85f:name=="Steel"||name=="TreadPlate"?.72f:name=="Rust"||name=="PaintedSteel"?.18f:0;
            float smooth=name=="Water"||name=="Crystal"?.72f:name=="GlazedBrick"?.5f:name=="Steel"||name=="Gold"?.42f:name=="TreadPlate"?.32f:.14f;
            for(int y=0;y<size;y++)for(int x=0;x<size;x++){
                int i=y*size+x;
                float wear=TileNoise(x/(float)size,y/(float)size,18,22,41,7);
                float micro=TileNoise(x/(float)size,y/(float)size,96,96,11,27);
                float l=pixels[i].grayscale;
                float m=metal*Mathf.Lerp(.7f,1,wear);
                float gloss=Mathf.Clamp01(smooth+(wear-.5f)*.18f+(micro-.5f)*.06f+(l-.5f)*.12f);
                output[i]=new Color(m,0,0,gloss);
            }
            tex.SetPixels(output);tex.Apply();
            string file=path+"/"+name+"_MetallicSmoothness.png";
            File.WriteAllBytes(file,tex.EncodeToPNG());Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(file,ImportAssetOptions.ForceUpdate);
            var importer=(TextureImporter)AssetImporter.GetAtPath(file);
            importer.sRGBTexture=false;importer.alphaSource=TextureImporterAlphaSource.FromInput;importer.alphaIsTransparency=false;
            importer.wrapMode=TextureWrapMode.Repeat;importer.filterMode=FilterMode.Trilinear;importer.anisoLevel=4;importer.mipmapEnabled=true;importer.maxTextureSize=512;importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(file);
        }
        static Texture2D NormalMap(string name,Color[] pixels,int size) {
            var tex=new Texture2D(size,size,TextureFormat.RGBA32,false,true);
            var output=new Color[pixels.Length];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++){
                float dx=pixels[y*size+(x+1)%size].grayscale-pixels[y*size+(x+size-1)%size].grayscale;
                float dy=pixels[((y+1)%size)*size+x].grayscale-pixels[((y+size-1)%size)*size+x].grayscale;
                var n=new Vector3(-dx*2,-dy*2,1).normalized;
                output[y*size+x]=new Color(n.x*.5f+.5f,n.y*.5f+.5f,n.z*.5f+.5f,1);
            }
            tex.SetPixels(output);tex.Apply();
            string file=path+"/"+name+"_Normal.png";
            File.WriteAllBytes(file,tex.EncodeToPNG());Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(file,ImportAssetOptions.ForceUpdate);
            var importer=(TextureImporter)AssetImporter.GetAtPath(file);
            importer.textureType=TextureImporterType.NormalMap;importer.wrapMode=TextureWrapMode.Repeat;importer.filterMode=FilterMode.Trilinear;
            importer.mipmapEnabled=true;importer.anisoLevel=8;importer.maxTextureSize=512;importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(file);
        }
        static float TileNoise(float a,float b,float sx,float sy,float ox,float oy){
            float n0=Mathf.Lerp(Mathf.PerlinNoise(ox+a*sx,oy+b*sy),Mathf.PerlinNoise(ox+(a-1)*sx,oy+b*sy),a);
            float n1=Mathf.Lerp(Mathf.PerlinNoise(ox+a*sx,oy+(b-1)*sy),Mathf.PerlinNoise(ox+(a-1)*sx,oy+(b-1)*sy),a);
            return Mathf.Lerp(n0,n1,b);
        }
        static Color Pixel(string name,int x,int y,int size){
            float a=x/(float)size,b=y/(float)size;
            float n=TileNoise(a,b,12,12,7,3);
            float fine=TileNoise(a,b,92,92,23,9);
            float grain=.75f+n*.3f+fine*.12f;
            Color c;
            switch(name){
                case "Concrete":{
                    float stain=TileNoise(a,b,3,4,31,19);
                    float damp=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.52f,.79f,TileNoise(a,b,5,11,17,29)));
                    float aggregate=TileNoise(a,b,160,160,18,37);
                    float pit=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.65f,.85f,fine));
                    c=Color.Lerp(new Color(.46f,.45f,.42f),new Color(.72f,.70f,.65f),stain)*(.88f+n*.18f-pit*.16f-damp*.18f+aggregate*.06f);
                    break;
                }
                case "Steel":{
                    float brushed=TileNoise(a,b,125,3,13,5);
                    float scrape=Mathf.Pow(TileNoise(a,b,150,5,29,9),8);
                    c=new Color(.41f,.43f,.45f)*(.72f+brushed*.42f+scrape*.35f);
                    break;
                }
                case "Rust":c=Color.Lerp(new Color(.22f,.24f,.24f),new Color(.53f,.23f,.08f),Mathf.SmoothStep(0,1,n))*grain;break;
                case "FloorTile":{
                    int tile=size/4,tx=x%tile,ty=y%tile;
                    float edge=Mathf.Min(Mathf.Min(tx,tile-1-tx),Mathf.Min(ty,tile-1-ty));
                    c=Color.Lerp(new Color(.25f,.25f,.24f),new Color(.52f,.51f,.48f)*grain,Mathf.SmoothStep(0,1,edge/3f));
                    break;
                }
                case "TreadPlate":{
                    float u=a*8,v=b*8;
                    int ix=Mathf.FloorToInt(u),iy=Mathf.FloorToInt(v);
                    float dx=Mathf.Repeat(u,1)-.5f,dy=Mathf.Repeat(v,1)-.5f;
                    float along=(dx+dy)*.7071f,across=(dx-dy)*.7071f;
                    if((ix+iy)%2==1){float t=along;along=across;across=t;}
                    float d=Mathf.Pow(Mathf.Abs(along)/.36f,2)+Mathf.Pow(Mathf.Abs(across)/.105f,2);
                    float raised=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.55f,1.05f,d));
                    c=new Color(.29f,.32f,.33f)*(.85f+.25f*n+.1f*fine+raised*.85f);
                    break;
                }
                case "GlazedBrick":{
                    float row=b*8;
                    float col=a*4+(Mathf.FloorToInt(row)%2)*.5f;
                    float edge=Mathf.Min(Mathf.Min(Mathf.Repeat(row,1),1-Mathf.Repeat(row,1)),Mathf.Min(Mathf.Repeat(col,1),1-Mathf.Repeat(col,1)));
                    float glaze=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.025f,.065f,edge));
                    c=Color.Lerp(new Color(.17f,.19f,.19f),new Color(.39f,.49f,.46f)*(.85f+.25f*n),glaze);
                    break;
                }
                case "Wood":{
                    float fiber=TileNoise(a,b,94,5,5,7);
                    float plank=Mathf.Min(x%(size/4),size/4-1-x%(size/4));
                    c=new Color(.48f,.32f,.20f)*(.65f+.48f*fiber+.12f*fine)*Mathf.Lerp(.5f,1,Mathf.Clamp01(plank/3f));
                    break;
                }
                case "PaintedSteel":{
                    float chip=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.68f,.81f,TileNoise(a,b,38,42,19,23)));
                    float wear=TileNoise(a,b,5,16,11,13);
                    c=Color.Lerp(new Color(.57f,.62f,.57f)*(.78f+.28f*wear),new Color(.82f,.78f,.69f),chip)*grain;
                    break;
                }
                case "DarkTrim":c=new Color(.22f,.23f,.24f)*(.8f+.25f*n+.08f*fine);break;
                case "HazardStripe":c=((x+y)/32)%2==0?new Color(.82f,.61f,.12f)*grain:new Color(.12f,.13f,.14f)*grain;break;
                case "Water":c=new Color(.08f,.25f,.34f)*(.75f+.25f*Mathf.Sin(a*Mathf.PI*14+n*5));break;
                case "Gold":c=new Color(.8f,.55f,.13f)*grain;break;
                case "Crystal":c=new Color(.19f,.58f,.7f)*(.65f+.55f*n);break;
                case "Fur":c=new Color(.68f,.62f,.56f)*(.68f+.35f*TileNoise(a,b,125,16,2,4));break;
                case "Corruption":c=Color.Lerp(new Color(.1f,.12f,.16f),new Color(.29f,.42f,.37f),Mathf.Pow(n,3))*grain;break;
                case "CaveRock":c=new Color(.27f,.25f,.23f)*(.6f+n*.6f);break;
                default:c=new Color(.12f,.14f,.15f)*grain;break;
            }
            c.a=1;return c;
        }
    }
}