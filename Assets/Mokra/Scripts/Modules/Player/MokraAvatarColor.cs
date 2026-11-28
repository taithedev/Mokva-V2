using UnityEngine;

namespace Mokra {
    public class MokraAvatarColor : MonoBehaviour {
        public Renderer[] fur;
        public Color[] colors={Color.gray,new Color(.45f,.25f,.15f),new Color(.2f,.4f,.65f),new Color(.2f,.65f,.45f)};
        public int selected {get;private set;}
        MaterialPropertyBlock block;
        void Start(){block=new MaterialPropertyBlock();Select(PlayerPrefs.GetInt("Mokra.FurColor"));}
        public void Select(int index){
            if(colors==null||colors.Length==0)return;
            selected=Mathf.Clamp(index,0,colors.Length-1);
            if(block==null)block=new MaterialPropertyBlock();
            if(fur!=null)foreach(var r in fur){
                if(!r)continue;
                var mats=r.sharedMaterials;
                for(int i=0;i<mats.Length;i++){
                    // Multi-material models (Mokra player): tint only the Fur slot, keep face/skin colours.
                    if(mats.Length>1&&(!mats[i]||!mats[i].name.Contains("Fur")))continue;
                    r.GetPropertyBlock(block,i);block.SetColor("_Color",colors[selected]);block.SetColor("_BaseColor",colors[selected]);r.SetPropertyBlock(block,i);
                }
            }
            PlayerPrefs.SetInt("Mokra.FurColor",selected);PlayerPrefs.Save();
        }
    }
}