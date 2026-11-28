using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;

namespace Mokra {
    [DisallowMultipleComponent]
    public sealed class MokraWardrobe : MonoBehaviour {
        public enum Slot { Hat, Body, Hands, Back, Face }
        [Serializable] public sealed class Cosmetic {
            public string itemId, displayName;
            [TextArea] public string description;
            public Slot slot;
            public GameObject wornObject;
            public Texture2D thumbnail;
        }
        public MokraPlayFab account;
        public Cosmetic[] cosmetics = Array.Empty<Cosmetic>();
        public Transform leftHand,rightHand;
        public Camera viewCamera;
        [Min(.25f)] public float reach=4f;
        [Min(.25f)] public float width=1.8f;
        public MokraOS.Screen startScreen=MokraOS.Screen.Home;
        public int InputMode { get; private set; }
        const int PageSize=6;
        readonly Dictionary<Slot,string> equipped=new Dictionary<Slot,string>();
        Cosmetic selected,preview;
        Slot category;
        int page;
        bool onlyEquipped,newest,leftDown,rightDown,dirty=true;
        string loadedAccount;
        MokraOS.Screen screen;
        RectTransform canvasRoot;
        MokraPanel ui;
        IEnumerable<Cosmetic> Catalog => (cosmetics ?? Array.Empty<Cosmetic>()).Where(c=>c!=null && !string.IsNullOrWhiteSpace(c.itemId)).GroupBy(c=>c.itemId,StringComparer.Ordinal).Select(g=>g.First());
        void Awake() {
            if(!account)account=FindObjectOfType<MokraPlayFab>();
            if(!viewCamera)viewCamera=Camera.main;
            InputMode=Mathf.Clamp(PlayerPrefs.GetInt("Mokra.OS.Input",0),0,2);
            screen=startScreen;
            var go=new GameObject("Mokra OS Canvas",typeof(RectTransform),typeof(Canvas));
            canvasRoot=(RectTransform)go.transform;
            canvasRoot.SetParent(transform,false);
            canvasRoot.sizeDelta=new Vector2(MokraPanel.W,MokraPanel.H);
            canvasRoot.localScale=Vector3.one*(width/MokraPanel.W);
            var canvas=go.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;
            canvas.worldCamera=viewCamera;
            ui=new MokraPanel(canvasRoot);
        }
        void OnEnable() {
            if(account)account.onChanged.AddListener(Changed);
            if(canvasRoot)canvasRoot.gameObject.SetActive(true);
            Changed();
        }
        void OnDisable() {
            if(account)account.onChanged.RemoveListener(Changed);
            preview=null;Apply();
            if(canvasRoot)canvasRoot.gameObject.SetActive(false);
        }
        void OnDestroy(){if(canvasRoot)Destroy(canvasRoot.gameObject);}
        string Key(Slot s)=>"Mokra.Wardrobe."+account.titleId+"."+loadedAccount+"."+s;
        bool Owned(Cosmetic c)=>c!=null && account && account.Owns(c.itemId);
        bool Equipped(Cosmetic c)=>c!=null && equipped.TryGetValue(c.slot,out var id) && id==c.itemId;
        static string NameOf(Cosmetic c)=>string.IsNullOrWhiteSpace(c.displayName)?c.itemId:c.displayName;
        void Changed() {
            if(!account || !account.IsReady) {
                equipped.Clear();loadedAccount=null;selected=null;preview=null;
            } else {
                if(loadedAccount!=account.PlayFabId) {
                    equipped.Clear();preview=null;selected=null;loadedAccount=account.PlayFabId;
                    foreach(Slot s in Enum.GetValues(typeof(Slot))) {
                        var id=PlayerPrefs.GetString(Key(s),"");
                        if(Catalog.Any(c=>c.slot==s && c.itemId==id && Owned(c)))equipped[s]=id;
                    }
                }
                foreach(var s in equipped.Keys.ToArray()) {
                    if(!Catalog.Any(c=>c.slot==s && c.itemId==equipped[s] && Owned(c))) {
                        equipped.Remove(s);PlayerPrefs.DeleteKey(Key(s));
                    }
                }
                if(!Owned(selected))selected=null;
                if(!Owned(preview))preview=null;
            }
            Apply();dirty=true;
        }
        void Apply() {
            var all=Catalog.ToArray();
            foreach(var group in all.Where(c=>c.wornObject && !transform.IsChildOf(c.wornObject.transform)).GroupBy(c=>c.wornObject)) {
                bool visible=group.Any(c=>Owned(c) && (preview!=null && preview.slot==c.slot ? c==preview : Equipped(c)));
                if(group.Key.activeSelf!=visible)group.Key.SetActive(visible);
            }
        }
        void CancelPreview(){preview=null;Apply();dirty=true;}
        void Select(Cosmetic c){CancelPreview();selected=c;dirty=true;}
        void Toggle() {
            if(!Owned(selected)||string.IsNullOrEmpty(loadedAccount))return;
            preview=null;
            if(Equipped(selected))equipped.Remove(selected.slot);else equipped[selected.slot]=selected.itemId;
            PlayerPrefs.SetString(Key(selected.slot),equipped.TryGetValue(selected.slot,out var id)?id:"");
            PlayerPrefs.Save();Apply();dirty=true;
        }
        void TryOn(){
            if(!Owned(selected)||!selected.wornObject)return;
            preview=preview==selected?null:selected;Apply();dirty=true;
        }
        public void OpenScreen(MokraOS.Screen value){CancelPreview();screen=value;dirty=true;}
        public void SetInputMode(int value){InputMode=Mathf.Clamp(value,0,2);PlayerPrefs.SetInt("Mokra.OS.Input",InputMode);PlayerPrefs.Save();dirty=true;}
        void Update(){
            if(ui==null)return;
            if(dirty){Draw();dirty=false;}
            if(!viewCamera)viewCamera=Camera.main;
            if(viewCamera && Input.GetMouseButtonDown(0) && ui.Click(viewCamera.ScreenPointToRay(Input.mousePosition),reach)){dirty=true;return;}
            bool left=Hand(XRNode.LeftHand,leftHand,InputMode!=2,ref leftDown);
            if(!left)Hand(XRNode.RightHand,rightHand,InputMode!=1,ref rightDown);
        }
        bool Hand(XRNode node,Transform hand,bool enabled,ref bool previous){
            var device=InputDevices.GetDeviceAtXRNode(node);
            bool down=device.TryGetFeatureValue(CommonUsages.triggerButton,out var pressed)&&pressed;
            bool click=down&&!previous;previous=down;
            if(!enabled||!click||!device.TryGetFeatureValue(CommonUsages.isTracked,out var tracked)||!tracked)return false;
            Ray ray;
            if(hand)ray=new Ray(hand.position,hand.forward);
            else if(viewCamera && device.TryGetFeatureValue(CommonUsages.devicePosition,out var pos)&&device.TryGetFeatureValue(CommonUsages.deviceRotation,out var rot)) {
                var origin=viewCamera.transform.parent;
                if(!origin)return false;
                ray=new Ray(origin.TransformPoint(pos),origin.TransformDirection(rot*Vector3.forward));
            }else return false;
            return ui.Click(ray,reach);
        }
        DateTimeOffset Acquired(Cosmetic c) {
            var r=account?account.CosmeticRecord(c.itemId):null;
            return DateTimeOffset.TryParse((string)r?["PurchaseDate"],out var d)?d:DateTimeOffset.MinValue;
        }
        void Draw(){
            ui.Clear();
            ui.Fill(new Rect(0,0,1200,680),Color.black);
            ui.Fill(new Rect(18,18,1164,2),Color.white);
            ui.Fill(new Rect(18,660,1164,2),Color.white);
            ui.Label(new Rect(42,35,260,50),"MOKRA OS",32,TextAnchor.MiddleLeft,true);
            int i=0;
            foreach(MokraOS.Screen s in Enum.GetValues(typeof(MokraOS.Screen))) {
                var next=s;
                ui.Button(new Rect(310+i++*212,35,196,50),s.ToString().ToUpperInvariant(),()=>OpenScreen(next),screen==s);
            }
            ui.Fill(new Rect(32,99,1136,2),Color.white);
            if(screen==MokraOS.Screen.Wardrobe)DrawWardrobe();else MokraOS.Draw(ui,this,screen);
        }
        void DrawWardrobe(){
            bool ready=account && account.IsReady;
            int i=0;
            foreach(Slot s in Enum.GetValues(typeof(Slot))) {
                var slot=s;
                int count=Catalog.Count(c=>c.slot==slot&&Owned(c));
                ui.Button(new Rect(38,126+i++*81,188,65),s.ToString().ToUpperInvariant()+"  "+count,()=>{Select(null);category=slot;page=0;},category==slot);
            }
            ui.Button(new Rect(38,553,188,55),"REFRESH",()=>{if(account)account.Refresh();},false,account && !account.IsRefreshing);
            ui.Button(new Rect(250,126,176,46),"OWNED",()=>{onlyEquipped=false;page=0;},!onlyEquipped);
            ui.Button(new Rect(440,126,176,46),"EQUIPPED",()=>{onlyEquipped=true;page=0;},onlyEquipped);
            ui.Button(new Rect(630,126,166,46),newest?"NEWEST":"A-Z",()=>{newest=!newest;page=0;});
            var filtered=Catalog.Where(c=>Owned(c)&&c.slot==category&&(!onlyEquipped||Equipped(c)));
            var list=(newest?filtered.OrderByDescending(Acquired).ThenBy(NameOf,StringComparer.OrdinalIgnoreCase):filtered.OrderBy(NameOf,StringComparer.OrdinalIgnoreCase)).ToArray();
            int pages=Mathf.Max(1,(list.Length+PageSize-1)/PageSize);page=Mathf.Clamp(page,0,pages-1);
            if(list.Length==0)ui.Label(new Rect(260,215,520,150),ready?"No owned cosmetics in this category":account?account.Status??"Connecting":"Assign a PlayFab account.",26,TextAnchor.MiddleCenter);
            for(int n=0;n<PageSize && page*PageSize+n<list.Length;n++){
                var c=list[page*PageSize+n];var r=new Rect(250+n%3*185,190+n/3*171,176,158);
                ui.Button(r,"",()=>Select(c),selected==c);
                ui.Picture(new Rect(r.x+40,r.y+6,96,96),c.thumbnail);
                ui.Label(new Rect(r.x+8,r.y+102,160,32),NameOf(c),18,TextAnchor.MiddleCenter,true,selected==c?Color.black:Color.white);
                ui.Label(new Rect(r.x+8,r.y+133,160,18),Equipped(c)?"EQUIPPED":"OWNED",13,TextAnchor.MiddleCenter,false,selected==c?Color.black:Color.white);
            }
            ui.Button(new Rect(250,553,80,55),"PREV",()=>{CancelPreview();page--;},false,page>0);
            ui.Label(new Rect(340,553,350,55),"PAGE "+(page+1)+" / "+pages,22,TextAnchor.MiddleCenter);
            ui.Button(new Rect(716,553,80,55),"NEXT",()=>{CancelPreview();page++;},false,page+1<pages);
            ui.Fill(new Rect(820,115,2,510),Color.white);
            if(!Owned(selected)){ui.Label(new Rect(845,170,315,100),"Select an owned cosmetic.",24);return;}
            ui.Label(new Rect(845,120,315,65),NameOf(selected),30,TextAnchor.MiddleLeft,true);
            ui.Label(new Rect(845,190,315,88),selected.description,20,TextAnchor.UpperLeft);
            var record=account.CosmeticRecord(selected.itemId);
            var price=record?["UnitPrice"];var currency=record?["UnitCurrency"];
            ui.Label(new Rect(845,285,315,45),"Paid: "+(price==null||currency==null?"Not recorded":price+" "+currency),19);
            var date=Acquired(selected);
            ui.Label(new Rect(845,330,315,45),"Acquired: "+(date==DateTimeOffset.MinValue?"Not recorded":date.ToString("yyyy-MM-dd")),19);
            ui.Picture(new Rect(900,382,200,106),selected.thumbnail);
            ui.Button(new Rect(845,500,315,48),preview==selected?"END PREVIEW":"TRY ON",TryOn,preview==selected,selected.wornObject!=null);
            ui.Button(new Rect(845,560,315,48),Equipped(selected)?"UNEQUIP":"EQUIP",Toggle,Equipped(selected),selected.wornObject!=null);
        }
    }
}
