using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace Mokra {
    internal sealed class MokraPanel {
        public const int Layer = 5;
        public const int W = 1200, H = 900;
        public static readonly Color Ink = new Color(.013f,.014f,.015f);
        public static readonly Color Paper = new Color(.95f,.95f,.95f);
        public static readonly Color Muted = new Color(.66f,.66f,.68f);
        public static readonly Color Green=new Color(.35f,1,.4f);public static Color Orange=>PlayerPrefs.GetInt("Mokra.OS.Accent",0) switch{1=>new Color(.35f,1,.4f),2=>Color.white,3=>new Color(.5f,.8f,1),_=>new Color(1,.66f,.18f)};
        bool contentLayout;int focused=-1;
        public void ContentLayout(bool enabled)=>contentLayout=enabled;
        Rect Layout(Rect r)=>contentLayout?new Rect(300+r.x*.71f,140+(r.y-100)*.86f+scrollOffset,r.width*.71f,r.height*.86f):r;
        public void ModalBarrier(){targets.Clear();samples.Clear();hovered=-1;focused=-1;}
        float scrollOffset;public void ScrollOffset(float value)=>scrollOffset=value;
        public void ResetFocus(){focused=-1;}
        public void MoveFocus(int delta){if(targets.Count==0)return;focused=(focused+delta+targets.Count)%targets.Count;Hover(focused);}
        public void MoveDirectional(Vector2 direction){
            if(targets.Count==0)return;
            if(focused<0||focused>=targets.Count){focused=0;Hover(focused);return;}
            var current=targets[focused];
            if(Mathf.Abs(direction.x)>.5f&&current.slide!=null){samples[focused]=Mathf.Clamp01(samples[focused]+Mathf.Sign(direction.x)/15f);current.slide(samples[focused]);Hover(focused);return;}
            int best=-1;float score=float.MaxValue;
            for(int i=0;i<targets.Count;i++){if(i==focused)continue;Vector2 delta=targets[i].area.center-current.area.center;float along=Vector2.Dot(delta,direction);if(along<=1)continue;float across=Mathf.Abs(delta.x*direction.y-delta.y*direction.x);float cost=along+across*3+across*across/Mathf.Max(1,along);if(cost<score){score=cost;best=i;}}
            if(best>=0)focused=best;Hover(focused);
        }
        public void ActivateFocus(){if(focused<0&&targets.Count>0)focused=0;Press(focused);}
        static readonly Color Surface = new Color(.10f,.10f,.11f);

        readonly RectTransform root;
        readonly TMP_FontAsset font;
        readonly List<(Rect area, Image image, Action action, bool selected, Action<float> slide)> targets = new();
        readonly List<float> samples = new();
        readonly List<Image> fills = new();
        readonly List<TextMeshProUGUI> labels = new();
        readonly List<RawImage> pictures = new();
        int usedFills, usedLabels, usedPictures;
        int hovered = -1;
        readonly Dictionary<Image,float> flashes=new();
        public void Animate(){float t=1-Mathf.Exp(-24*Time.unscaledDeltaTime);for(int i=0;i<targets.Count;i++){var v=targets[i];float f=flashes.TryGetValue(v.image,out float at)?Mathf.Clamp01(1-(Time.unscaledTime-at)/.18f):0;var c=i==hovered?new Color(.23f,.23f,.25f):v.selected?new Color(.19f,.19f,.19f):Surface;v.image.color=Color.Lerp(v.image.color,Color.Lerp(c,Paper,f*.65f),t);v.image.rectTransform.localScale=Vector3.one*(1-f*.018f);}}

        public MokraPanel(RectTransform root, bool reuseElements = false) {
            this.root = root;
            font=Resources.Load<TMP_FontAsset>("MokraTerminalTMP")??TMP_Settings.defaultFontAsset;
            if(reuseElements) {
                fills.AddRange(root.GetComponentsInChildren<Image>(true));
                labels.AddRange(root.GetComponentsInChildren<TextMeshProUGUI>(true));
                pictures.AddRange(root.GetComponentsInChildren<RawImage>(true));
            }
        }

        public void Clear() {
            targets.Clear(); samples.Clear();
            hovered = -1;
            usedFills = usedLabels = usedPictures = 0;
        }

        public void Finish() {
            for (int i = usedFills; i < fills.Count; i++) fills[i].gameObject.SetActive(false);
            for (int i = usedPictures; i < pictures.Count; i++) pictures[i].gameObject.SetActive(false);
            for (int i = usedLabels; i < labels.Count; i++) labels[i].gameObject.SetActive(false);
            if(focused>=targets.Count)focused=-1;
            for(int i=0;i<usedLabels;i++)labels[i].SetAllDirty();
        }

        T Element<T>(List<T> pool, ref int index, string name, Rect rect) where T : Graphic {
            if (index == pool.Count) {
                var child = new GameObject(name, typeof(RectTransform));
                child.layer = Layer;
                child.transform.SetParent(root, false);
                var graphic = child.AddComponent<T>();
                graphic.raycastTarget = false;
                pool.Add(graphic);
            }
            rect=Layout(rect);
            var item = pool[index++];
            item.gameObject.SetActive(true);
            var element = item.rectTransform;
            element.SetAsLastSibling();
            element.anchorMin = element.anchorMax = new Vector2(0, 1);
            element.pivot = new Vector2(0, 1);
            element.anchoredPosition = new Vector2(rect.x, -rect.y);
            element.sizeDelta = rect.size;element.localScale=Vector3.one;
            return item;
        }

        public void Picture(Rect rect, Texture source) {
            Element(pictures, ref usedPictures, "Portrait", rect).texture = source;
        }

        public void Fill(Rect rect, Color color) => Image(rect, color);

        Image Image(Rect rect, Color color) {
            var image = Element(fills, ref usedFills, "Panel", rect);
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        public void Label(Rect rect, string value, int size = 24, TextAnchor align = TextAnchor.MiddleLeft,
            bool bold = false, Color? color = null) {
            var label = Element(labels, ref usedLabels, "Label", rect);
            label.font = font;label.enableAutoSizing=false;
            label.fontSize = contentLayout?Mathf.RoundToInt(size*.88f):size;
            label.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            label.text=MokraPlayerMessages.Display(value)?.Replace("â€¦","...").Replace("â€“","-").Replace("â€™","'").Replace("Â°","").Replace("Â·","/").Replace("â†’",">");

            label.color = color ?? Paper;
            label.alignment = align switch{TextAnchor.UpperLeft=>TextAlignmentOptions.TopLeft,TextAnchor.UpperCenter=>TextAlignmentOptions.Top,TextAnchor.UpperRight=>TextAlignmentOptions.TopRight,TextAnchor.MiddleCenter=>TextAlignmentOptions.Center,TextAnchor.MiddleRight=>TextAlignmentOptions.MidlineRight,TextAnchor.LowerLeft=>TextAlignmentOptions.BottomLeft,TextAnchor.LowerCenter=>TextAlignmentOptions.Bottom,TextAnchor.LowerRight=>TextAlignmentOptions.BottomRight,_=>TextAlignmentOptions.MidlineLeft};
            label.richText = false;label.enableWordWrapping=true;label.overflowMode=TextOverflowModes.Ellipsis;
            label.raycastTarget = false;label.SetAllDirty();
        }

        public void Button(Rect rect, string label, Action action, bool selected = false, bool enabled = true) {
            Fill(rect, enabled ? new Color(.82f,.82f,.84f) : Surface);
            var image = Image(new Rect(rect.x + 2, rect.y + 2, rect.width - 4, rect.height - 4), selected ? new Color(.19f,.19f,.19f) : Surface);
            Label(new Rect(rect.x + 5, rect.y + 3, rect.width - 10, rect.height - 6), label,
                rect.width < 85 ? 21 : 23, TextAnchor.MiddleCenter, true, !enabled ? Muted * .65f : selected ? Orange : Paper);
            var text=labels[usedLabels-1];text.enableAutoSizing=true;text.fontSizeMin=12;text.fontSizeMax=text.fontSize;text.SetAllDirty();
            if (enabled){ targets.Add((Layout(rect), image, action, selected, null)); samples.Add(0); }
        }

        public void Slider(Rect rect,string label,int value,Action<int> change){
            Label(new Rect(rect.x,rect.y,130,rect.height),label,24);
            var area=new Rect(rect.x+145,rect.y,rect.width-220,rect.height);var image=Image(area,Surface);
            Fill(new Rect(area.x,area.center.y-2,area.width,4),Muted);
            Fill(new Rect(area.x+Mathf.Clamp(value,0,15)/15f*(area.width-14),area.y+5,14,area.height-10),Paper);
            Label(new Rect(rect.xMax-65,rect.y,65,rect.height),value.ToString(),24,TextAnchor.MiddleRight);
            targets.Add((Layout(area),image,null,false,f=>change(Mathf.RoundToInt(f*15))));samples.Add(value/15f);
        }
        public bool Drag(int index){if(index<0||index>=targets.Count||targets[index].slide==null)return false;targets[index].slide(samples[index]);return true;}

        public int Point(Ray ray, float reach, LayerMask obstruction) {
            if (Vector3.Dot(ray.direction, root.forward) <= .02f) return -1;
            var plane = new Plane(root.forward, root.position);
            if (!plane.Raycast(ray, out float distance) || distance > reach) return -1;
            int index = Hit(ray.GetPoint(distance));
            if (index < 0 || Physics.Raycast(ray, Mathf.Max(0, distance - .015f), obstruction, QueryTriggerInteraction.Ignore)) return -1;
            return index;
        }

        public int Touch(Vector3 point) {
            var local = root.InverseTransformPoint(point);
            if (local.z * root.lossyScale.z is < -.025f or > .015f) return -1;
            return Hit(point);
        }

        public int SweepTouch(Vector3 from,Vector3 to){
            if((to-from).sqrMagnitude>.16f)return -1;
            float a=root.InverseTransformPoint(from).z*root.lossyScale.z,b=root.InverseTransformPoint(to).z*root.lossyScale.z;
            return a<-.012f&&b>=-.012f&&b-a>.00001f?Hit(Vector3.Lerp(from,to,(-.012f-a)/(b-a))):-1;
        }
        public int ScreenPoint(Vector2 point) {
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(root, point, null, out var local) ? HitLocal(local) : -1;
        }

        int Hit(Vector3 world) => HitLocal(root.InverseTransformPoint(world));

        int HitLocal(Vector2 local) {
            var pixel = new Vector2(local.x + W * .5f, H * .5f - local.y);
            for (int i = targets.Count - 1; i >= 0; i--)
                if (targets[i].area.Contains(pixel)){samples[i]=Mathf.InverseLerp(targets[i].area.x,targets[i].area.xMax,pixel.x);return i;}
            return -1;
        }

        public void Hover(int index) {
            hovered = index>=0?index:focused;Animate();
        }

        public bool Press(int index) {
            if (index < 0 || index>=targets.Count) return false;
            flashes[targets[index].image]=Time.unscaledTime;
            if(!Drag(index))targets[index].action?.Invoke();
            return true;
        }
    }
}
