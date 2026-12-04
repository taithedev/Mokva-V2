using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace Mokra {
    internal sealed class MokraMonsterPanel {
        public const int W = 1200, H = 680;
        public static readonly Color Ink = new Color(.013f,.014f,.015f);
        public static readonly Color Paper = new Color(.95f,.95f,.95f);
        public static readonly Color Muted = new Color(.66f,.66f,.68f);
        public static readonly Color Accent = Color.white;
        public static readonly Color Danger = new Color(.95f,.56f,.42f);
        public static readonly Color Surface = new Color(.10f,.10f,.11f);
        public static readonly Color Border = new Color(.29f,.29f,.30f);

        readonly RectTransform root;
        readonly TMP_FontAsset font;
        readonly List<(Rect area, Image image, Action action, bool selected, Action<float> slide, Color normal, Color highlight)> targets = new();
        readonly List<float> samples = new();
        readonly List<RawImage> textures = new();
        readonly List<Image> fills = new();
        readonly List<TextMeshProUGUI> labels = new();
        int usedFills, usedLabels, usedTextures;
        int hovered = -1;
        readonly Dictionary<Image,float> flashes = new();
        CanvasGroup group;
        float transitionStarted = -10;
        public void Transition(){transitionStarted=Time.unscaledTime;if(!group)group=root.GetComponent<CanvasGroup>();if(!group)group=root.gameObject.AddComponent<CanvasGroup>();group.alpha=.4f;}
        public void Animate(){
            float step=1-Mathf.Exp(-24*Time.unscaledDeltaTime);
            for(int i=0;i<targets.Count;i++){
                var target=targets[i];float flash=flashes.TryGetValue(target.image,out float time)?Mathf.Clamp01(1-(Time.unscaledTime-time)/.18f):0;
                Color color=Color.Lerp(i==hovered?target.highlight:target.normal,Paper,flash*.65f);
                target.image.color=Color.Lerp(target.image.color,color,step);
                target.image.rectTransform.localScale=Vector3.one*(1-flash*.018f);
            }
            if(group)group.alpha=Mathf.Lerp(.4f,1,Mathf.SmoothStep(0,1,(Time.unscaledTime-transitionStarted)/.18f));
        }

        public MokraMonsterPanel(RectTransform root, bool reuseElements = false) {
            this.root = root;
            font = Resources.Load<TMP_FontAsset>("MokraTerminalTMP") ?? TMP_Settings.defaultFontAsset;
            if (reuseElements) { fills.AddRange(root.GetComponentsInChildren<Image>(true)); labels.AddRange(root.GetComponentsInChildren<TextMeshProUGUI>(true)); textures.AddRange(root.GetComponentsInChildren<RawImage>(true)); }
        }

        public void Clear() {
            targets.Clear();
            samples.Clear();
            hovered = -1;
            usedFills = usedLabels = usedTextures = 0;
        }

        public void Finish() {
            for (int i = usedFills; i < fills.Count; i++) fills[i].gameObject.SetActive(false);
            for (int i = usedLabels; i < labels.Count; i++) labels[i].gameObject.SetActive(false);
            for (int i = usedTextures; i < textures.Count; i++) textures[i].gameObject.SetActive(false);
        }

        T Element<T>(List<T> pool, ref int index, string name, Rect rect) where T : Graphic {
            if (index == pool.Count) {
                var child = new GameObject(name, typeof(RectTransform));
                child.transform.SetParent(root, false);
                var graphic = child.AddComponent<T>();
                graphic.raycastTarget = false;
                pool.Add(graphic);
            }
            var item = pool[index++];
            item.gameObject.SetActive(true);
            var element = item.rectTransform;
            element.SetAsLastSibling();
            element.anchorMin = element.anchorMax = new Vector2(0, 1);
            element.pivot = new Vector2(0, 1);
            element.anchoredPosition = new Vector2(rect.x, -rect.y);
            element.sizeDelta = rect.size;
            element.localScale=Vector3.one;
            return item;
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
            label.font = font;
            label.fontSize = size;
            label.enableAutoSizing = true;
            label.fontSizeMin = Mathf.Min(18,size);
            label.fontSizeMax = size;
            label.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            label.text = value ?? "";
            label.color = color ?? Paper;
            label.alignment = align == TextAnchor.MiddleCenter ? TextAlignmentOptions.Center : align == TextAnchor.MiddleRight ? TextAlignmentOptions.MidlineRight : align == TextAnchor.UpperLeft ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.MidlineLeft;
            label.richText = false;
            label.enableWordWrapping = true;
            label.overflowMode = TextOverflowModes.Truncate;
            label.raycastTarget = false;
        }

        public void Card(Rect rect) {
            Fill(rect,Border);
            Fill(new Rect(rect.x+1,rect.y+1,rect.width-2,rect.height-2),Surface);
        }
        public void Meter(Rect rect,float value,Color? color=null) {
            Fill(rect,Border);
            float width=Mathf.Clamp01(value)*rect.width;
            if(width>0)Fill(new Rect(rect.x,rect.y,width,rect.height),color??Accent);
        }
        public void Button(Rect rect, string label, Action action, bool selected = false, bool enabled = true, bool primary=false, bool danger=false) {
            Color accent=danger?Danger:Accent;
            bool solid=enabled&&(selected||primary);
            Color normal=solid?accent:Surface;
            Color highlight=solid?Color.Lerp(accent,Paper,.35f):new Color(.14f,.22f,.17f);
            Fill(rect,enabled?solid?accent:Border:Border*.65f);
            var image=Image(new Rect(rect.x+2,rect.y+2,rect.width-4,rect.height-4),normal);
            Label(new Rect(rect.x+10,rect.y+5,rect.width-20,rect.height-10),label,
                rect.width<85?28:23,TextAnchor.MiddleCenter,true,!enabled?Muted*.78f:solid?Ink:danger?Danger:Paper);
            if(enabled){targets.Add((rect,image,action,selected,null,normal,highlight));samples.Add(0);}
        }

        public void Texture(Rect rect, Texture texture) {
            var image = Element(textures, ref usedTextures, "Player Preview", rect);
            image.texture = texture; image.color = Color.white;
        }

        public void Slider(Rect rect, string label, float value, float min, float max, bool wholeNumbers, Action<float> changed) {
            Label(new Rect(rect.x, rect.y, 210, rect.height), label, 25);
            Label(new Rect(rect.xMax - 72, rect.y, 72, rect.height), value.ToString(wholeNumbers ? "0" : "0.00"), 24, TextAnchor.MiddleRight);
            var area = new Rect(rect.x + 230, rect.y, rect.width - 320, rect.height);
            var image = Image(area, Surface);
            float fraction = Mathf.InverseLerp(min, max, value);
            Fill(new Rect(area.x, area.center.y - 2, area.width, 4), Muted);
            Fill(new Rect(area.x + fraction * (area.width - 14), area.y + 5, 14, area.height - 10), Paper);
            targets.Add((area, image, null, false, amount => changed(wholeNumbers ? Mathf.Round(Mathf.Lerp(min, max, amount)) : Mathf.Lerp(min, max, amount)),Surface,new Color(.14f,.22f,.17f)));
            samples.Add(fraction);
        }

        public bool Drag(int index) {
            if (index < 0 || index >= targets.Count || targets[index].slide == null) return false;
            targets[index].slide(samples[index]); return true;
        }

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
            if (local.z * root.lossyScale.z is < -.022f or > .012f) return -1;
            return Hit(point);
        }
        public int SweepTouch(Vector3 from,Vector3 to){
            if((to-from).sqrMagnitude>.25f)return -1;
            float a=root.InverseTransformPoint(from).z*root.lossyScale.z,b=root.InverseTransformPoint(to).z*root.lossyScale.z;
            if(a>=-.012f||b<-.012f||Mathf.Abs(b-a)<.00001f)return -1;
            return Hit(Vector3.Lerp(from,to,Mathf.Clamp01((-.012f-a)/(b-a))));
        }

        int Hit(Vector3 world) {
            Vector3 local = root.InverseTransformPoint(world);
            var pixel = new Vector2(local.x + W * .5f, H * .5f - local.y);
            for (int i = targets.Count - 1; i >= 0; i--)
                if (targets[i].area.Contains(pixel)) {
                    samples[i] = Mathf.InverseLerp(targets[i].area.x, targets[i].area.xMax, pixel.x);
                    return i;
                }
            return -1;
        }

        public void Hover(int index) {
            hovered = index;
        }

        public bool Press(int index) {
            if (index < 0 || index >= targets.Count) return false;
            flashes[targets[index].image]=Time.unscaledTime;
            if (!Drag(index)) targets[index].action?.Invoke();
            return true;
        }
    }
}
