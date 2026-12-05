using UnityEngine;
using Item = Mokra.MokraCosmeticCatalog.Item;

namespace Mokra {
    public sealed class MokraCosmeticDisplay : MonoBehaviour {
        public MokraCosmeticCatalog catalog;
        public Transform hat, body, leftHand, rightHand, back, face;
        readonly string[] shown = new string[MokraLoadout.SlotCount];
        readonly GameObject[] visuals = new GameObject[MokraLoadout.SlotCount];
        GameObject right;

        internal bool IsEquippedVisual(Transform target) {
            if (right && target.IsChildOf(right.transform)) return true;
            foreach (var visual in visuals)
                if (visual && target.IsChildOf(visual.transform)) return true;
            return false;
        }

        public void Apply(string[] ids, Item preview = null) {
            if (!catalog) return;
            for (int slot = 0; slot < shown.Length; slot++) {
                string id = preview != null && (int)preview.slot == slot ? preview.id :
                    ids != null && slot < ids.Length ? ids[slot] : "";
                var item = catalog.Find(id);
                if (item == null || (int)item.slot != slot || !item.model) id = null;
                if (shown[slot] == id) continue;
                if (visuals[slot]) {
                    visuals[slot].SetActive(false);
                    Destroy(visuals[slot]);
                }
                shown[slot] = id;
                Transform mount = slot == 0 ? hat : slot == 1 ? body : slot == 2 ? leftHand : slot == 3 ? back : face;
                visuals[slot] = id != null && mount ? Instantiate(item.model, mount, false) : null;
                if (slot != 2) continue;
                if (right) {
                    right.SetActive(false);
                    Destroy(right);
                }
                right = id != null && rightHand ? Instantiate(item.model, rightHand, false) : null;
            }
        }
    }
}
