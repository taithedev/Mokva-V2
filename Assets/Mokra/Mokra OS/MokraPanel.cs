using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Mokra {
    internal sealed class MokraPanel {
        public const int W = 1200, H = 680;
        public static readonly Color Ink = Color.black, Paper = Color.white;
        readonly RectTransform root;
        readonly Font font;
        readonly List<(Rect rect, UnityEngine.UI.Button button)> targets = new List<(Rect, UnityEngine.UI.Button)>();
        public MokraPanel(RectTransform root) {
            this.root = root;
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }
        public void Clear() {
            targets.Clear();
            for (int i = root.childCount - 1; i >= 0; i--) {
                var child = root.GetChild(i).gameObject;
                child.SetActive(false);
                UnityEngine.Object.Destroy(child);
            }
        }
        RectTransform Element(string name, Rect r, Transform parent = null) {
            var go = new GameObject(name, typeof(RectTransform));
            var t = (RectTransform)go.transform;
            t.SetParent(parent ? parent : root, false);
            t.anchorMin = t.anchorMax = new Vector2(0, 1);
            t.pivot = new Vector2(0, 1);
            t.anchoredPosition = new Vector2(r.x, -r.y);
            t.sizeDelta = r.size;
            return t;
        }
        public void Fill(Rect r, Color color) {
            var image = Element("Panel",r).gameObject.AddComponent<Image>();
            image.color = color; image.raycastTarget = false;
        }
        public void Label(Rect r,string value,int size = 22,TextAnchor align = TextAnchor.MiddleLeft,bool bold = false,Color? color = null) {
            var t = Element("Label",r).gameObject.AddComponent<Text>();
            t.font = font; t.fontSize = size; t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            t.text = value ?? ""; t.color = color ?? Paper; t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            t.raycastTarget = false; t.supportRichText = false;
        }
        public void Picture(Rect r,Texture texture) {
            if (!texture) return;
            var t = Element("Thumbnail",r).gameObject.AddComponent<RawImage>();
            t.texture = texture; t.raycastTarget = false;
            float scale = Mathf.Min(r.width / texture.width,r.height / texture.height);
            var size = new Vector2(texture.width,texture.height)*scale;
            t.rectTransform.sizeDelta = size;
            t.rectTransform.anchoredPosition += new Vector2((r.width-size.x)/2,-(r.height-size.y)/2);
        }
        public void Button(Rect r,string label,Action action,bool selected = false,bool enabled = true) {
            var t = Element("Button "+label,r);
            var img = t.gameObject.AddComponent<Image>();
            img.color = selected ? Paper : Ink;
            var outline = t.gameObject.AddComponent<Outline>();
            outline.effectColor = enabled ? Paper : new Color(.5f,.5f,.5f);
            outline.effectDistance = new Vector2(2,-2);
            var b = t.gameObject.AddComponent<UnityEngine.UI.Button>();
            b.targetGraphic = img; b.transition = Selectable.Transition.None; b.interactable = enabled;
            b.onClick.AddListener(()=>action?.Invoke());
            targets.Add((r,b));
            Label(new Rect(r.x+8,r.y+4,r.width-16,r.height-8),label,22,TextAnchor.MiddleCenter,true,selected?Ink:enabled?Paper:new Color(.5f,.5f,.5f));
        }
        public bool Click(Ray ray,float reach) {
            var plane = new Plane(root.forward,root.position);
            if (Vector3.Dot(ray.direction,root.forward)<=0 || !plane.Raycast(ray,out float distance) || distance>reach) return false;
            Vector3 p = root.InverseTransformPoint(ray.GetPoint(distance));
            var pos = new Vector2(p.x+W/2f,H/2f-p.y);
            for(int i=targets.Count-1;i>=0;i--) {
                var item = targets[i];
                if(item.rect.Contains(pos) && item.button && item.button.interactable) {
                    item.button.onClick.Invoke(); return true;
                }
            }
            return false;
        }
    }
}
