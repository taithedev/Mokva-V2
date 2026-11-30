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
        public MokraServices services;
        bool saving;
        public bool IsSaving => saving || (services && services.Gateway && services.Busy);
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

        void Start() {
            if (!services) services = FindObjectOfType<MokraServices>();
            if (services) services.OutfitLoaded += LoadFromCloud;
        }

        void OnDestroy() { if (services) services.OutfitLoaded -= LoadFromCloud; }

        void OnDisable() {
            if (account) account.onChanged.RemoveListener(Reload);
            ClearHands();
        }

        public bool Owns(Item item) => item != null && item.model &&
            (item.standardIssue || (account && account.Owns(item.id)));

        public bool IsEquipped(Item item) => item != null && equipped[(int)item.slot] == item.id && Owns(item);

        public bool Toggle(Item item) {
            if (!Owns(item) || string.IsNullOrEmpty(profile) || IsSaving) return false;
            int index = (int)item.slot;
            var next = Snapshot();
            next[index] = next[index] == item.id ? "" : item.id;
            if (services && services.Gateway && account && account.IsReady) {
                string current = profile;
                saving = true;
                services.SaveOutfit(next, result => {
                    saving = false;
                    if (result != null && current == profile) LoadFromCloud(result);
                    else Changed?.Invoke();
                });
            } else LoadFromCloud(next);
            return true;
        }

        void LoadFromCloud(string[] items) {
            if (items.Length != SlotCount || string.IsNullOrEmpty(profile) || !catalog) return;
            for (int i = 0; i < SlotCount; i++) {
                var item = catalog.Find(items[i]);
                equipped[i] = item != null && (int)item.slot == i && Owns(item) ? item.id : "";
                PlayerPrefs.SetString(Key((Slot)i),equipped[i]);
            }
            PlayerPrefs.Save();
            Apply();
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
            var tracking=player?player.GetComponent<MokraTrackedAvatarBinding>():null;
            string id = Owns(cuffs)&&(!tracking||!tracking.outfit) ? cuffs.id : null;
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
