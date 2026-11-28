using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace Mokra {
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
        public Transform leftHand, rightHand;
        public Camera viewCamera;
        public float reach = 4f;
        public float width = 1.8f;
        const int W = 1200, H = 650, PageSize = 6;
        RenderTexture surface;
        Texture2D pixels;
        Material material;
        GameObject board;
        readonly Dictionary<Slot,string> equipped = new Dictionary<Slot,string>();
        Cosmetic selected;
        Slot category;
        int page;
        bool onlyEquipped, leftDown, rightDown, dirty = true;
        string loadedAccount;
        Font font;
        readonly List<(Rect rect, Action action)> buttons = new List<(Rect, Action)>();
        Color black = Color.black, white = Color.white;
        void Start() {
            if (!account) account = FindObjectOfType<MokraPlayFab>();
            if (!viewCamera) viewCamera = Camera.main;
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            board = GameObject.CreatePrimitive(PrimitiveType.Quad);
            board.name = "Wardrobe Display";
            board.transform.SetParent(transform, false);
            board.transform.localScale = new Vector3(width, width * H / W, 1);
            surface = new RenderTexture(W,H,0,RenderTextureFormat.ARGB32);
            surface.Create();
            material = new Material(Shader.Find("Unlit/Texture"));
            material.mainTexture = surface;
            board.GetComponent<Renderer>().sharedMaterial = material;
            if (account) account.onChanged.AddListener(Changed);
            Changed();
        }
        void OnDestroy() {
            if (account) account.onChanged.RemoveListener(Changed);
            if (surface) { surface.Release(); Destroy(surface); }
            if (material) Destroy(material);
            if (board) Destroy(board);
        }
        string Key(Slot s) => "Mokra.Wardrobe." + account.titleId + "." + loadedAccount + "." + s;
        bool Owned(Cosmetic c) => c != null && account && account.Owns(c.itemId);
        bool Equipped(Cosmetic c) => c != null && equipped.TryGetValue(c.slot,out var id) && id == c.itemId;
        void Changed() {
            if (!account || !account.IsReady) {
                equipped.Clear(); loadedAccount = null; selected = null;
            } else {
                if (loadedAccount != account.PlayFabId) {
                    equipped.Clear(); loadedAccount = account.PlayFabId;
                    foreach (Slot slot in Enum.GetValues(typeof(Slot))) {
                        var id = PlayerPrefs.GetString(Key(slot),"");
                        if (cosmetics.Any(c => c != null && c.slot == slot && c.itemId == id && Owned(c))) equipped[slot] = id;
                    }
                }
                foreach (var slot in equipped.Keys.ToArray())
                    if (!account.Owns(equipped[slot])) equipped.Remove(slot);
                if (!Owned(selected)) selected = null;
            }
            Apply(); dirty = true;
        }
        void Apply() {
            foreach (var c in cosmetics)
                if (c != null && c.wornObject) c.wornObject.SetActive(Owned(c) && Equipped(c));
        }
        void Toggle() {
            if (!Owned(selected) || string.IsNullOrEmpty(loadedAccount)) return;
            var slot = selected.slot;
            if (Equipped(selected)) equipped.Remove(slot); else equipped[slot] = selected.itemId;
            PlayerPrefs.SetString(Key(slot), equipped.TryGetValue(slot,out var id) ? id : "");
            PlayerPrefs.Save(); Apply(); dirty = true;
        }
        void Update() {
            if (!board) return;
            if (Input.GetMouseButtonDown(0) && viewCamera) Click(viewCamera.ScreenPointToRay(Input.mousePosition));
            Hand(XRNode.LeftHand,leftHand,ref leftDown);
            Hand(XRNode.RightHand,rightHand,ref rightDown);
        }
        void Hand(XRNode node, Transform hand, ref bool previous) {
            var device = InputDevices.GetDeviceAtXRNode(node);
            bool down = device.TryGetFeatureValue(CommonUsages.triggerButton,out var value) && value;
            if (down && !previous && hand && device.TryGetFeatureValue(CommonUsages.isTracked,out var tracked) && tracked)
                Click(new Ray(hand.position,hand.forward));
            previous = down;
        }
        void Click(Ray ray) {
            if (!board.GetComponent<Collider>().Raycast(ray,out var hit,reach)) return;
            var p = new Vector2(hit.textureCoord.x * W,(1-hit.textureCoord.y)*H);
            foreach (var b in buttons.ToArray()) if (b.rect.Contains(p)) { b.action(); dirty=true; break; }
        }
        void LateUpdate() {
            if (!dirty || !surface || !font) return;
            dirty=false; buttons.Clear();
            var old = RenderTexture.active;
            RenderTexture.active=surface;
            GL.PushMatrix(); GL.LoadPixelMatrix(0,W,H,0);
            GL.Clear(true,true,black);
            Box(new Rect(12,12,W-24,H-24),white);
            Box(new Rect(15,15,W-30,H-30),black);
            Label(new Rect(34,28,500,56),"WARDROBE",38);
            Label(new Rect(790,35,375,44),account && account.IsReady ? "OWNED COSMETICS" : account ? account.Status ?? "Connecting" : "Account not assigned",20);
            int i=0;
            foreach(Slot slot in Enum.GetValues(typeof(Slot))) {
                var s=slot;
                Button(new Rect(34,105+i++*88,212,72),s.ToString().ToUpperInvariant(),category==s,()=>{category=s;page=0;selected=null;});
            }
            Button(new Rect(34,565,212,45),"REFRESH",false,()=>{if(account)account.Refresh();});
            Button(new Rect(270,100,205,48),"ALL OWNED",!onlyEquipped,()=>{onlyEquipped=false;page=0;});
            Button(new Rect(485,100,205,48),"EQUIPPED",onlyEquipped,()=>{onlyEquipped=true;page=0;});
            var list=cosmetics.Where(c=>Owned(c)&&c.slot==category&&(!onlyEquipped||Equipped(c))).OrderBy(c=>c.displayName).ToArray();
            int pages=Mathf.Max(1,Mathf.CeilToInt(list.Length/(float)PageSize));page=Mathf.Clamp(page,0,pages-1);
            if(list.Length==0) Label(new Rect(270,180,540,90),"No owned cosmetics in this category",23);
            for(int n=0;n<PageSize && page*PageSize+n<list.Length;n++){
                var c=list[page*PageSize+n];var r=new Rect(270+n%3*178,165+n/3*190,168,180);
                Button(r,"",selected==c,()=>selected=c);
                if(c.thumbnail) Graphics.DrawTexture(new Rect(r.x+35,r.y+8,98,98),c.thumbnail);
                Label(new Rect(r.x+8,r.y+110,152,46),c.displayName,18,selected==c?black:white);
                if(Equipped(c)) Label(new Rect(r.x+8,r.y+151,152,24),"EQUIPPED",14,selected==c?black:white);
            }
            Button(new Rect(270,565,85,45),"<",false,()=>page--);
            Label(new Rect(370,565,330,45),$"PAGE {page+1} / {pages}",22);
            Button(new Rect(720,565,80,45),">",false,()=>page++);
            Box(new Rect(820,100,3,510),white);
            if(selected!=null && Owned(selected)){
                Label(new Rect(845,105,320,70),selected.displayName,28);
                Label(new Rect(845,180,320,100),selected.description,19);
                var rec=account.CosmeticRecord(selected.itemId);
                var price=rec?["UnitPrice"];var currency=rec?["UnitCurrency"];
                Label(new Rect(845,285,320,50),"Paid: "+(price==null||currency==null?"Not recorded":price+" "+currency),19);
                Label(new Rect(845,335,320,50),"Acquired: "+(DateTimeOffset.TryParse((string)rec?["PurchaseDate"],out var date)?date.ToString("yyyy-MM-dd"):"Not recorded"),19);
                if(selected.thumbnail) Graphics.DrawTexture(new Rect(945,390,120,120),selected.thumbnail);
                Button(new Rect(845,550,320,60),Equipped(selected)?"UNEQUIP":"EQUIP",Equipped(selected),Toggle);
            }else Label(new Rect(845,130,320,100),"Select a cosmetic",25);
            GL.PopMatrix(); RenderTexture.active=old;
        }
        void Box(Rect r,Color color) {
            Graphics.DrawTexture(r,Texture2D.whiteTexture,new Rect(0,0,1,1),0,0,0,0,color);
        }
        void Button(Rect r,string title,bool active,Action action) {
            Box(r,white);if(!active)Box(new Rect(r.x+3,r.y+3,r.width-6,r.height-6),black);
            Label(r,title,22,active?black:white);buttons.Add((r,action));
        }
        void Label(Rect r,string value,int size,Color? tint=null) {
            if(string.IsNullOrEmpty(value))return;
            font.RequestCharactersInTexture(value,size,FontStyle.Normal);
            var texture=font.material.mainTexture;
            float x=r.x+8,y=r.y+size+5;
            foreach(char c in value){
                if(c=='\n'){x=r.x+8;y+=size+5;continue;}
                if(!font.GetCharacterInfo(c,out var g,size,FontStyle.Normal))continue;
                if(x+g.advance>r.xMax-6){x=r.x+8;y+=size+5;}
                if(y>r.yMax)break;
                if(g.glyphWidth>0 && g.glyphHeight>0){
                    var uv=g.uvBottomLeft;var ur=g.uvTopRight;
                    Graphics.DrawTexture(new Rect(x+g.minX,y-g.maxY,g.glyphWidth,g.glyphHeight),texture,new Rect(uv.x,uv.y,ur.x-uv.x,ur.y-uv.y),0,0,0,0,tint??white);
                }
                x+=g.advance;
            }
        }
    }
}
