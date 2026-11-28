using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace Mokra {
    [ScriptedImporter(1,"mokrafont")]
    public sealed class MokraBitmapFontImporter : ScriptedImporter {
        [Serializable] sealed class Style {public string name;public int sx,sy,bold,slant,stencil,mode;}
        static readonly Dictionary<char,int[]> Glyphs=new Dictionary<char,int[]>{
            {'A',new[]{14,17,17,31,17,17,17}},{'B',new[]{30,17,17,30,17,17,30}},{'C',new[]{14,17,16,16,16,17,14}},
            {'D',new[]{30,17,17,17,17,17,30}},{'E',new[]{31,16,16,30,16,16,31}},{'F',new[]{31,16,16,30,16,16,16}},
            {'G',new[]{14,17,16,23,17,17,14}},{'H',new[]{17,17,17,31,17,17,17}},{'I',new[]{31,4,4,4,4,4,31}},
            {'J',new[]{7,2,2,2,2,18,12}},{'K',new[]{17,18,20,24,20,18,17}},{'L',new[]{16,16,16,16,16,16,31}},
            {'M',new[]{17,27,21,21,17,17,17}},{'N',new[]{17,25,21,19,17,17,17}},{'O',new[]{14,17,17,17,17,17,14}},
            {'P',new[]{30,17,17,30,16,16,16}},{'Q',new[]{14,17,17,17,21,18,13}},{'R',new[]{30,17,17,30,20,18,17}},
            {'S',new[]{15,16,16,14,1,1,30}},{'T',new[]{31,4,4,4,4,4,4}},{'U',new[]{17,17,17,17,17,17,14}},
            {'V',new[]{17,17,17,17,17,10,4}},{'W',new[]{17,17,17,21,21,27,17}},{'X',new[]{17,17,10,4,10,17,17}},
            {'Y',new[]{17,17,10,4,4,4,4}},{'Z',new[]{31,1,2,4,8,16,31}},
            {'0',new[]{14,17,19,21,25,17,14}},{'1',new[]{4,12,4,4,4,4,14}},{'2',new[]{14,17,1,2,4,8,31}},
            {'3',new[]{30,1,1,14,1,1,30}},{'4',new[]{2,6,10,18,31,2,2}},{'5',new[]{31,16,16,30,1,1,30}},
            {'6',new[]{14,16,16,30,17,17,14}},{'7',new[]{31,1,2,4,8,8,8}},{'8',new[]{14,17,17,14,17,17,14}},
            {'9',new[]{14,17,17,15,1,1,14}},{' ',new[]{0,0,0,0,0,0,0}},{'!',new[]{4,4,4,4,4,0,4}},
            {'"',new[]{10,10,10,0,0,0,0}},{'#',new[]{10,10,31,10,31,10,10}},{'$',new[]{4,15,20,14,5,30,4}},
            {'%',new[]{24,25,2,4,8,19,3}},{'&',new[]{12,18,20,8,21,18,13}},{'\'',new[]{4,4,8,0,0,0,0}},
            {'(',new[]{2,4,8,8,8,4,2}},{')',new[]{8,4,2,2,2,4,8}},{'*',new[]{0,21,14,31,14,21,0}},
            {'+',new[]{0,4,4,31,4,4,0}},{',',new[]{0,0,0,0,0,4,8}},{'-',new[]{0,0,0,31,0,0,0}},
            {'.',new[]{0,0,0,0,0,0,4}},{'/',new[]{1,2,2,4,8,8,16}},{':',new[]{0,4,0,0,4,0,0}},
            {';',new[]{0,4,0,0,0,4,8}},{'<',new[]{2,4,8,16,8,4,2}},{'=',new[]{0,0,31,0,31,0,0}},
            {'>',new[]{8,4,2,1,2,4,8}},{'?',new[]{14,17,1,2,4,0,4}},{'@',new[]{14,17,23,21,23,16,14}},
            {'[',new[]{14,8,8,8,8,8,14}},{'\\',new[]{16,8,8,4,2,2,1}},{']',new[]{14,2,2,2,2,2,14}},
            {'^',new[]{4,10,17,0,0,0,0}},{'_',new[]{0,0,0,0,0,0,31}},{'\u0060',new[]{8,4,0,0,0,0,0}},
            {'{',new[]{3,4,4,8,4,4,3}},{'|',new[]{4,4,4,4,4,4,4}},{'}',new[]{24,4,4,2,4,4,24}},
            {'~',new[]{0,0,9,22,0,0,0}}
        };
        public override void OnImportAsset(AssetImportContext ctx){
            var s=JsonUtility.FromJson<Style>(File.ReadAllText(ctx.assetPath));int sx=Mathf.Clamp(s.sx,2,5),sy=Mathf.Clamp(s.sy,2,5);
            int width=5*sx+Mathf.Max(0,s.bold-1)+6*s.slant,height=7*sy,cellW=width+4,cellH=height+4;
            int aw=Mathf.NextPowerOfTwo(cellW*16),ah=Mathf.NextPowerOfTwo(cellH*6);
            var atlas=new Texture2D(aw,ah,TextureFormat.RGBA32,false,true);atlas.name=s.name+" Atlas";atlas.filterMode=FilterMode.Point;atlas.wrapMode=TextureWrapMode.Clamp;
            var pixels=new Color32[aw*ah];for(int i=0;i<pixels.Length;i++)pixels[i]=new Color32(255,255,255,0);
            var infos=new CharacterInfo[95];
            for(int code=32;code<=126;code++){
                int index=code-32,x0=(index%16)*cellW+2,y0=(index/16)*cellH+2;
                char c=(char)code;if(!Glyphs.TryGetValue(char.ToUpperInvariant(c),out int[] rows))rows=Glyphs['?'];
                bool[,] mask=new bool[width,height];
                for(int gy=0;gy<7;gy++)for(int gx=0;gx<5;gx++){
                    if((rows[gy]&(16>>gx))==0)continue;
                    for(int y=0;y<sy;y++)for(int x=0;x<sx+Mathf.Max(0,s.bold-1);x++){
                        if(s.stencil==1&&gy==3&&y==sy/2)continue;
                        if(s.mode==1&&(x==0||y==0))continue;
                        if(s.mode==3&&(x==0||x==sx-1)&&(y==0||y==sy-1))continue;
                        int px=gx*sx+x+(6-gy)*s.slant,py=(6-gy)*sy+y;
                        if(px<width&&py<height)mask[px,py]=true;
                    }
                }
                for(int y=0;y<height;y++)for(int x=0;x<width;x++){
                    if(!mask[x,y])continue;
                    if(s.mode==2&&x>0&&y>0&&x<width-1&&y<height-1&&mask[x-1,y]&&mask[x+1,y]&&mask[x,y-1]&&mask[x,y+1])continue;
                    pixels[(y0+y)*aw+x0+x]=new Color32(255,255,255,255);
                }
                float u0=x0/(float)aw,v0=y0/(float)ah,u1=(x0+width)/(float)aw,v1=(y0+height)/(float)ah;
                infos[index]=new CharacterInfo{index=code,advance=width+Mathf.Max(2,sx),minX=0,maxX=width,minY=0,maxY=height,uvBottomLeft=new Vector2(u0,v0),uvBottomRight=new Vector2(u1,v0),uvTopLeft=new Vector2(u0,v1),uvTopRight=new Vector2(u1,v1)};
            }
            atlas.SetPixels32(pixels);atlas.Apply(false,false);
            var shader=Shader.Find("GUI/Text Shader");if(!shader)shader=Shader.Find("Unlit/Transparent");
            var material=new Material(shader){name=s.name+" Material",mainTexture=atlas};
            var font=new Font(){name=s.name,material=material,characterInfo=infos};
            ctx.AddObjectToAsset("Atlas",atlas);ctx.AddObjectToAsset("Material",material);ctx.AddObjectToAsset("Font",font);ctx.SetMainObject(font);
        }
    }
}
