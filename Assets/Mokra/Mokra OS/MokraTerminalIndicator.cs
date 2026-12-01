using UnityEngine;
namespace Mokra {
    public sealed class MokraTerminalIndicator : MonoBehaviour {
        public MokraServices services;public MokraRooms rooms;public Renderer indicator;
        MaterialPropertyBlock block;float next;
        #region Connection Light
        void Update(){if(Time.unscaledTime<next||!indicator)return;next=Time.unscaledTime+.4f;if(block==null)block=new MaterialPropertyBlock();Color color=services&&services.Verified?(rooms&&rooms.InRoom?new Color(.2f,1,.35f):new Color(1,.55f,.08f)):new Color(.12f,.035f,.02f);block.SetColor("_BaseColor",color);indicator.SetPropertyBlock(block);}
        #endregion
    }
}
