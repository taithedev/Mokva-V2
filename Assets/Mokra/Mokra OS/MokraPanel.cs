using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Mokra {
    internal sealed class MokraPanel {
        public const int Layer = 5;
        public const int W = 1200, H = 680;
        public static readonly Color Ink = new Color(.013f,.014f,.015f);
        public static readonly Color Paper = new Color(.95f,.95f,.95f);
        public static readonly Color Muted = new Color(.66f,.66f,.68f);
        static readonly Color Surface = new Color(.10f,.10f,.11f);

        readonly RectTransform root;
        readonly Font font;
        readonly List<(Rect area, Image image, Action action, bool selected)> targets = new();
        readonly List<Image> fills = new();
        readonly List<Text> labels = new();
        readonly List<RawImage> pictures = new();
        int usedFills, usedLabels, usedPictures;
        int hovered = -1;

        public MokraPanel(RectTransform root) {
            this.root = root;
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        public void Clear() {
            targets.Clear();
            hovered = -1;
            usedFills = usedLabels = usedPictures = 0;
        }

        public void Finish() {
            for (int i = usedFills; i < fills.Count; i++) fills[i].gameObject.SetActive(false);
            for (int i = usedPictures; i < pictures.Count; i++) pictures[i].gameObject.SetActive(false);
            for (int i = usedLabels; i < labels.Count; i++) labels[i].gameObject.SetActive(false);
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
            var item = pool[index++];
            item.gameObject.SetActive(true);
            var element = item.rectTransform;
            element.SetAsLastSibling();
            element.anchorMin = element.anchorMax = new Vector2(0, 1);
            element.pivot = new Vector2(0, 1);
            element.anchoredPosition = new Vector2(rect.x, -rect.y);
            element.sizeDelta = rect.size;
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
            label.font = font;
            label.fontSize = size;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.text = value ?? "";
            label.color = color ?? Paper;
            label.alignment = align;
            label.supportRichText = false;
            label.raycastTarget = false;
        }

        public void Button(Rect rect, string label, Action action, bool selected = false, bool enabled = true) {
            Fill(rect, enabled ? new Color(.29f,.29f,.31f) : Surface);
            var image = Image(new Rect(rect.x + 2, rect.y + 2, rect.width - 4, rect.height - 4), selected ? Paper : Surface);
            Label(new Rect(rect.x + 5, rect.y + 3, rect.width - 10, rect.height - 6), label,
                rect.width < 85 ? 21 : 23, TextAnchor.MiddleCenter, true, !enabled ? Muted * .65f : selected ? Ink : Paper);
            if (enabled) targets.Add((rect, image, action, selected));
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
            if (local.z * root.lossyScale.z is < -.10f or > .035f) return -1;
            return Hit(point);
        }

        public int ScreenPoint(Vector2 point) {
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(root, point, null, out var local) ? HitLocal(local) : -1;
        }

        int Hit(Vector3 world) => HitLocal(root.InverseTransformPoint(world));

        int HitLocal(Vector2 local) {
            var pixel = new Vector2(local.x + W * .5f, H * .5f - local.y);
            for (int i = targets.Count - 1; i >= 0; i--)
                if (targets[i].area.Contains(pixel)) return i;
            return -1;
        }

        public void Hover(int index) {
            if (hovered == index) return;
            if (hovered >= 0) targets[hovered].image.color = targets[hovered].selected ? Paper : Surface;
            if (index >= 0) targets[index].image.color = targets[index].selected
                ? new Color(.77f,.77f,.8f) : new Color(.23f,.23f,.25f);
            hovered = index;
        }

        public bool Press(int index) {
            if (index < 0) return false;
            targets[index].action.Invoke();
            return true;
        }
    }
}
