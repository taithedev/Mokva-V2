using System;
using UnityEngine;
using Item = Mokra.MokraCosmeticCatalog.Item;
using Slot = Mokra.MokraCosmeticCatalog.Slot;

namespace Mokra {
    [DisallowMultipleComponent]
    public sealed class MokraLoadout : MonoBehaviour {
        public MokraCosmeticCatalog catalog;
        public MokraPlayFab account;
        public MokraPlayer player;
        public event Action Changed;
        public const int SlotCount = 5;

        readonly string[] equipped = new string[SlotCount];
        string profile;
        GameObject left, right;
        string shownHands;

        void OnEnable() {
            if (account) account.onChanged.AddListener(Reload);
            Reload();
        }

        void OnDisable() {
            if (account) account.onChanged.RemoveListener(Reload);
            ClearHands();
        }

        public bool Owns(Item item) => item != null && item.model &&
            (item.standardIssue || (account && account.Owns(item.id)));

        public bool IsEquipped(Item item) => item != null && equipped[(int)item.slot] == item.id && Owns(item);

        public bool Toggle(Item item) {
            if (!Owns(item) || string.IsNullOrEmpty(profile)) return false;
            int index = (int)item.slot;
            equipped[index] = equipped[index] == item.id ? "" : item.id;
            PlayerPrefs.SetString(Key(item.slot), equipped[index]);
            PlayerPrefs.Save();
            Apply();
            return true;
        }

        public string[] Snapshot() {
            var ids = new string[SlotCount];
            if (!catalog) return ids;
            for (int i = 0; i < ids.Length; i++)
                ids[i] = Owns(catalog.Find(equipped[i])) ? equipped[i] : "";
            return ids;
        }

        string Key(Slot slot) => "Mokra.Wardrobe." + profile + "." + slot;

        void Reload() {
            string next = account && !string.IsNullOrEmpty(account.PlayFabId)
                ? account.titleId + "." + account.PlayFabId : "Local";
            if (profile != next && catalog) {
                profile = next;
                for (int i = 0; i < equipped.Length; i++) {
                    var stored = PlayerPrefs.GetString(Key((Slot)i), "");
                    var item = catalog.Find(stored);
                    equipped[i] = item != null && (int)item.slot == i ? item.id : "";
                }
            }
            Apply();
        }

        void Apply() {
            var cuffs = catalog ? catalog.Find(equipped[(int)Slot.Hands]) : null;
            string id = Owns(cuffs) ? cuffs.id : null;
            if (id != shownHands) {
                ClearHands();
                shownHands = id;
                if (id != null && player && player.leftHand && player.rightHand) {
                    left = Instantiate(cuffs.model, player.leftHand, false);
                    right = Instantiate(cuffs.model, player.rightHand, false);
                }
            }
            Changed?.Invoke();
        }

        void ClearHands() {
            if (left) Destroy(left);
            if (right) Destroy(right);
            shownHands = null;
        }
    }
}
