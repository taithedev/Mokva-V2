using System;
using System.IO;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace Mokra {
    [ScriptedImporter(1, "mokratx")]
    public sealed class MokraSurfaceImporter : ScriptedImporter {
        [Serializable] sealed class Definition {
            public string family, variant, map, pattern, baseColor, accentColor;
            public int seed, resolution=256;
            public float metallic, smoothness, wear, brightness=1;
        }
        static float Hash(int x,int y,int seed){
            unchecked {
                uint n=(uint)(x*374761393+y*668265263+seed*144269);
                n=(n^(n>>13))*1274126177u;
                return (n^(n>>16))/4294967295f;
            }
        }
        static int Wrap(int n,int period)=>((n%period)+period)%period;
        static float Noise(float u,float v,int nx,int ny,int seed){
            float x=u*nx,y=v*ny;int ix=Mathf.FloorToInt(x),iy=Mathf.FloorToInt(y);
            float a=x-ix,b=y-iy;a=a*a*(3-2*a);b=b*b*(3-2*b);
            int x0=Wrap(ix,nx),x1=Wrap(ix+1,nx),y0=Wrap(iy,ny),y1=Wrap(iy+1,ny);
            return Mathf.Lerp(Mathf.Lerp(Hash(x0,y0,seed),Hash(x1,y0,seed),a),Mathf.Lerp(Hash(x0,y1,seed),Hash(x1,y1,seed),a),b);
        }
        static float Edge(float v)=>Mathf.Min(Mathf.Repeat(v,1),1-Mathf.Repeat(v,1));
        static float Ridge(float v,float width)=>1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(width*.4f,width,Edge(v)));
        static float Pattern(Definition d,float u,float v,float n,float detail){
            switch(d.pattern){
                case "brush":return .65f*Noise(u,v,128,4,d.seed+7)+.35f*detail;
                case "chips":return Mathf.SmoothStep(0,1,Mathf.InverseLerp(.48f,.72f,n+detail*.13f));
                case "rust":return Mathf.SmoothStep(0,1,Mathf.InverseLerp(.28f,.78f,n*.72f+detail*.28f));
                case "tread":{
                    float x=u*8,y=v*8;int ix=Mathf.FloorToInt(x),iy=Mathf.FloorToInt(y);x=Mathf.Repeat(x,1)-.5f;y=Mathf.Repeat(y,1)-.5f;
                    if(((ix+iy)&1)==0)y=-y;
                    return (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.08f,.17f,Mathf.Abs(x+y))))*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.36f,.72f,Mathf.Abs(x-y))));
                }
                case "rib":return .5f+.5f*Mathf.Cos(u*Mathf.PI*48);
                case "brick":return Mathf.Min(1-Ridge(v*8,.06f),1-Ridge(u*4+Mathf.FloorToInt(v*8)*.5f,.045f));
                case "tile":return Mathf.Min(1-Ridge(u*6,.04f),1-Ridge(v*6,.04f));
                case "speck":return Mathf.SmoothStep(0,1,Mathf.InverseLerp(.45f,.75f,detail));
                case "layer":return .5f+.5f*Mathf.Sin(v*Mathf.PI*32+n*3);
                case "grain":return .5f+.5f*Mathf.Sin(u*Mathf.PI*38+Noise(u,v,5,3,d.seed+9)*7);
                case "plank":return (1-Ridge(u*6,.035f))*(.7f+.3f*Mathf.Sin(u*Mathf.PI*90+n*5));
                case "panel":return Mathf.Min(1-Ridge(u*4,.025f),1-Ridge(v*4,.025f));
                case "stripe":return Mathf.SmoothStep(0,1,Mathf.InverseLerp(.44f,.56f,Mathf.Repeat((u+v)*6,1)));
                case "circuit":return Mathf.Max(Ridge(u*12+Mathf.FloorToInt(v*8)*.25f,.055f),Ridge(v*8,.035f)*(.5f+.5f*n));
                case "weave":return .5f+.5f*Mathf.Cos(u*Mathf.PI*48)*Mathf.Cos(v*Mathf.PI*48);
                case "fur":return .72f*Noise(u,v,96,8,d.seed+19)+.28f*detail;
                case "leaf":return Mathf.Max(Ridge(u*6,.055f),Ridge((v+Mathf.Abs(Mathf.Repeat(u*6,1)-.5f)*.6f)*8,.045f)*.7f);
                case "vein":return 1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.025f,.16f,Mathf.Abs(Mathf.Sin(n*13+detail))));
                default:return .6f*n+.4f*detail;
            }
        }
        static Color Parse(string value,Color fallback)=>ColorUtility.TryParseHtmlString("#"+value,out Color c)?c:fallback;
        public override void OnImportAsset(AssetImportContext ctx){
            var d=JsonUtility.FromJson<Definition>(File.ReadAllText(ctx.assetPath));
            int size=Mathf.Clamp(d.resolution,64,512);bool normal=d.map=="Normal",packed=d.map=="MetallicSmoothness";
            var tex=new Texture2D(size,size,TextureFormat.RGBA32,true,normal||packed);
            tex.name=d.family+"_"+d.variant+"_"+d.map;tex.wrapMode=TextureWrapMode.Repeat;tex.filterMode=FilterMode.Trilinear;tex.anisoLevel=4;
            Color a=Parse(d.baseColor,Color.gray),b=Parse(d.accentColor,Color.black);
            var pixels=new Color32[size*size];var heights=normal?new float[pixels.Length]:null;
            for(int y=0;y<size;y++)for(int x=0;x<size;x++){
                float u=x/(float)size,v=y/(float)size;
                float n=Noise(u,v,7,7,d.seed),fine=Noise(u,v,61,61,d.seed+2),detail=Noise(u,v,23,23,d.seed+3);
                float p=Pattern(d,u,v,n,fine),wear=Mathf.Clamp01(d.wear);
                float mix=Mathf.Clamp01(p*.75f+n*.25f+(wear-.35f)*.25f);
                if(normal) heights[y*size+x]=p*.45f+n*.17f+fine*.09f+detail*.12f;
                else if(packed){float m=Mathf.Clamp01(d.metallic*(.68f+.32f*n)*(1-.25f*wear*mix));float gloss=Mathf.Clamp01(d.smoothness+(p-.5f)*.19f+(fine-.5f)*.08f-wear*.13f);pixels[y*size+x]=new Color(m,0,0,gloss);}
                else {Color c=Color.Lerp(a,b,mix)*((.86f+.22f*detail+.08f*fine)*d.brightness);c.a=1;pixels[y*size+x]=c;}
            }
            if(normal)for(int y=0;y<size;y++)for(int x=0;x<size;x++){
                float dx=heights[y*size+(x+1)%size]-heights[y*size+(x+size-1)%size];
                float dy=heights[((y+1)%size)*size+x]-heights[((y+size-1)%size)*size+x];
                var n=new Vector3(-dx*2.5f,-dy*2.5f,1).normalized;
                pixels[y*size+x]=new Color(n.x*.5f+.5f,n.y*.5f+.5f,n.z*.5f+.5f,1);
            }
            tex.SetPixels32(pixels);tex.Apply(true,false);
            ctx.AddObjectToAsset("Texture",tex);ctx.SetMainObject(tex);
        }
    }
    public static class MokraSurfaceTools {
        const string Root="Assets/Mokra/Textures/SurfaceLibrary";
        [MenuItem("Mokra/Textures/Generate Surface Materials")]
        public static void Materials(){
            var shader=Shader.Find("Standard");if(!shader){Debug.LogError("Built-in Standard shader unavailable.");return;}
            int count=0;
            foreach(string id in AssetDatabase.FindAssets("",new[]{Root})){
                string path=AssetDatabase.GUIDToAssetPath(id);
                if(!path.EndsWith("_Albedo.mokratx",StringComparison.Ordinal))continue;
                string stem=path.Substring(0,path.Length-"_Albedo.mokratx".Length);
                if(AssetDatabase.LoadAssetAtPath<Material>(stem+".mat"))continue;
                var color=AssetDatabase.LoadAssetAtPath<Texture2D>(path);var normal=AssetDatabase.LoadAssetAtPath<Texture2D>(stem+"_Normal.mokratx");var packed=AssetDatabase.LoadAssetAtPath<Texture2D>(stem+"_MetallicSmoothness.mokratx");
                if(!color||!normal||!packed)continue;
                var mat=new Material(shader);mat.mainTexture=color;mat.SetTexture("_BumpMap",normal);mat.EnableKeyword("_NORMALMAP");mat.SetTexture("_MetallicGlossMap",packed);mat.EnableKeyword("_METALLICGLOSSMAP");mat.SetFloat("_GlossMapScale",1);
                AssetDatabase.CreateAsset(mat,stem+".mat");count++;
            }
            AssetDatabase.SaveAssets();Debug.Log("Mokra: created "+count+" surface materials.");
        }
        [MenuItem("Mokra/Textures/Export Selected PNGs")]
        public static void Export(){
            string dir=EditorUtility.OpenFolderPanel("Export Mokra textures","","");if(string.IsNullOrEmpty(dir))return;
            int count=0;
            foreach(var obj in Selection.objects){
                string path=AssetDatabase.GetAssetPath(obj);if(!path.EndsWith(".mokratx",StringComparison.Ordinal))continue;
                var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(path);if(!tex)continue;
                File.WriteAllBytes(Path.Combine(dir,tex.name+".png"),tex.EncodeToPNG());count++;
            }
            Debug.Log("Mokra: exported "+count+" PNGs.");
        }
    }
}
