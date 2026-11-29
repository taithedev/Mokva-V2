using System;
using System.Linq;
using UnityEngine;
using UnityEngine.XR;
using Keyboard = UnityEngine.InputSystem.Keyboard;
using Mouse = UnityEngine.InputSystem.Mouse;
using Item = Mokra.MokraCosmeticCatalog.Item;
using Slot = Mokra.MokraCosmeticCatalog.Slot;

namespace Mokra {
    [DefaultExecutionOrder(100)]
    [DisallowMultipleComponent]
    public sealed class MokraWardrobe : MonoBehaviour {
        public MokraLoadout loadout;
        public MokraPlayer player;
        public MokraRooms rooms;
        public MokraRound round;
        public Canvas canvas;
        public MokraCosmeticDisplay display;
        public Transform displayTurntable;
        public Transform homeKey, backKey;
        public Camera viewCamera;
        public LayerMask obstruction = 1;
        [Min(.25f)] public float reach = 4f;
        public MokraOS.Screen startScreen = MokraOS.Screen.Home;

        public static Vector2 ScreenPixels => new Vector2(MokraPanel.W, MokraPanel.H);
        const int PageSize = 5;
        static readonly Slot[] Slots = (Slot[])Enum.GetValues(typeof(Slot));
        static readonly MokraOS.Screen[] Tabs = {
            MokraOS.Screen.Home, MokraOS.Screen.Rooms, MokraOS.Screen.Wardrobe, MokraOS.Screen.Account, MokraOS.Screen.Settings
        };

        MokraPanel ui;
        MokraOS.Screen screen;
        Slot category;
        Item selected;
        int page;
        bool dirty = true, ownedOnly, previewing;
        bool leftDown, rightDown, leftTouch, rightTouch;
        string draft = "";
        Keyboard keyboard;
        static MokraWardrobe editingTerminal;
        internal static bool HasDesktopEntry => editingTerminal && editingTerminal.canvas && editingTerminal.canvas.enabled;
        public MokraPlayFab Account => loadout ? loadout.account : null;
        public MokraComfort Comfort { get; private set; }
        public int InputMode => Mathf.Clamp(PlayerPrefs.GetInt("Mokra.OS.Input", 0), 0, 2);
        public string RoomCode { get; private set; } = "";
        public string RewardText { get; private set; } = "";

        void Awake() {
            if (!loadout) loadout = FindObjectOfType<MokraLoadout>();
            if (!player) player = FindObjectOfType<MokraPlayer>();
            if (!rooms) rooms = FindObjectOfType<MokraRooms>();
            if (!round) round = FindObjectOfType<MokraRound>();
            if (!viewCamera) viewCamera = Camera.main;
            if (player) Comfort = player.GetComponent<MokraComfort>();
            if (!canvas) canvas = GetComponentInChildren<Canvas>(true);
            if (!canvas) { enabled = false; return; }
            canvas.worldCamera = viewCamera;
            ui = new MokraPanel((RectTransform)canvas.transform);
            OpenScreen(startScreen);
        }

        void OnEnable() {
            if (loadout) loadout.Changed += Invalidate;
            if (rooms) rooms.Changed += Invalidate;
            Invalidate();
        }

        void OnDisable() {
            if (loadout) loadout.Changed -= Invalidate;
            if (rooms) rooms.Changed -= Invalidate;
            if (canvas) canvas.enabled = false;
            EndEntry();
        }

        void Invalidate() => dirty = true;

        public void OpenScreen(MokraOS.Screen next) {
            EndEntry();
            screen = next;
            if (next == MokraOS.Screen.NameEntry || next == MokraOS.Screen.CodeEntry) editingTerminal = this;
            previewing = next == MokraOS.Screen.Wardrobe && selected != null;
            if (next == MokraOS.Screen.NameEntry) draft = (Account ? Account.DisplayName : "") ?? "";
            if (next == MokraOS.Screen.CodeEntry) draft = RoomCode;
            Invalidate();
        }

        public void SetInputMode(int value) {
            PlayerPrefs.SetInt("Mokra.OS.Input", value);
            PlayerPrefs.Save();
            Invalidate();
        }

        public void ReturnToHub() {
            if (!player || !round || round.mode != MokraRound.Mode.Explore || (rooms && rooms.InRoom)) return;
            var recovery = player.GetComponent<MokraRecovery>();
            if (recovery) recovery.ResetCheckpoint();
            player.Teleport(player.SpawnPosition, Quaternion.identity);
            OpenScreen(MokraOS.Screen.Home);
        }

        public void ClaimDaily() {
            if (!round) return;
            int earned = round.ClaimDaily();
            RewardText = earned > 0 ? "+" + earned + " local credits" : "No reward ready";
            Invalidate();
        }

        void GoBack() => OpenScreen(screen == MokraOS.Screen.NameEntry ? MokraOS.Screen.Account :
            screen == MokraOS.Screen.CodeEntry ? MokraOS.Screen.Rooms : MokraOS.Screen.Home);

        void Update() {
            if (ui == null || !viewCamera) return;
            var cameraTransform = viewCamera.transform;
            bool visible = (cameraTransform.position - canvas.transform.position).sqrMagnitude < (reach + 3f) * (reach + 3f)
                && Vector3.Dot(cameraTransform.position - canvas.transform.position, canvas.transform.forward) < 0;
            canvas.enabled = visible;
            if (display && display.gameObject.activeSelf != (visible && screen == MokraOS.Screen.Wardrobe))
                display.gameObject.SetActive(visible && screen == MokraOS.Screen.Wardrobe);
            if (!visible) { leftTouch = rightTouch = false; return; }
            if (dirty) { Draw(); dirty = false; }
            if (displayTurntable && screen == MokraOS.Screen.Wardrobe)
                displayTurntable.Rotate(Vector3.up, 17 * Time.unscaledDeltaTime);
            if (screen == MokraOS.Screen.NameEntry || screen == MokraOS.Screen.CodeEntry)
                ReadKeyboard();
            if (player && player.TrackingReady) {
                int left = Hand(XRNode.LeftHand, player.leftHand, InputMode != 2, ref leftDown, ref leftTouch);
                int right = Hand(XRNode.RightHand, player.rightHand, InputMode != 1, ref rightDown, ref rightTouch);
                ui.Hover(right >= 0 ? right : left);
            } else {
                leftDown = rightDown = leftTouch = rightTouch = false;
                var mouse = Mouse.current;
                if (mouse == null) return;
                int hit = ui.Point(viewCamera.ScreenPointToRay(mouse.position.ReadValue()), reach, obstruction);
                ui.Hover(hit);
                if (!mouse.rightButton.isPressed && mouse.leftButton.wasPressedThisFrame) ui.Press(hit);
            }
        }

        Vector3 Tip(Transform hand) => hand.position + hand.forward * .075f;

        int Hand(XRNode node, Transform hand, bool allowed, ref bool wasDown, ref bool wasTouching) {
            if (!allowed || !hand) { wasDown = wasTouching = false; return -1; }
            var device = InputDevices.GetDeviceAtXRNode(node);
            if (!device.TryGetFeatureValue(CommonUsages.isTracked, out var tracked) || !tracked) {
                wasDown = wasTouching = false;
                return -1;
            }
            bool down = device.TryGetFeatureValue(CommonUsages.triggerButton, out var pressed) && pressed;
            var ray = new Ray(hand.position, hand.forward);
            int aim = ui.Point(ray, reach, obstruction);
            var tip = Tip(hand);
            int touch = ui.Touch(tip);
            bool home = NearKey(homeKey, tip), back = NearKey(backKey, tip);
            bool touching = touch >= 0 || home || back;
            bool activated = false;
            if (touching && !wasTouching) {
                if (home) OpenScreen(MokraOS.Screen.Home);
                else if (back) GoBack();
                else ui.Press(touch);
                activated = true;
            }
            if (!activated && down && !wasDown) activated = ui.Press(aim);
            if (activated) MokraHaptics.Pulse(node == XRNode.LeftHand, .25f, .055f);
            wasTouching = touching;
            wasDown = down;
            return touch >= 0 ? touch : aim;
        }

        bool NearKey(Transform key, Vector3 tip) =>
            key && Vector3.Dot(tip - key.position, transform.forward) < .035f && (key.position - tip).sqrMagnitude < .011f;

        void Draw() {
            ui.Clear();
            ui.Fill(new Rect(0, 0, 1200, 680), MokraPanel.Ink);
            ui.Fill(new Rect(24, 106, 1152, 2), MokraPanel.Muted);
            ui.Label(new Rect(36, 28, 230, 58), "MOKRA OS", 36, bold: true);
            for (int i = 0; i < Tabs.Length; i++) {
                var tab = Tabs[i];
                string label = tab == MokraOS.Screen.Account ? "PROFILE" : tab.ToString().ToUpperInvariant();
                ui.Button(new Rect(284 + i * 176, 38, 164, 47), label, () => OpenScreen(tab),
                    screen == tab || (tab == MokraOS.Screen.Rooms && screen == MokraOS.Screen.CodeEntry) ||
                    (tab == MokraOS.Screen.Account && screen == MokraOS.Screen.NameEntry));
            }
            if (screen == MokraOS.Screen.Wardrobe) DrawWardrobe();
            else if (screen == MokraOS.Screen.NameEntry || screen == MokraOS.Screen.CodeEntry) DrawKeyboard();
            else MokraOS.Draw(ui, this, screen);
            ui.Finish();
        }

        void DrawWardrobe() {
            ui.Label(new Rect(40, 128, 205, 43), "Equipment", 26, bold: true);
            var catalog = loadout && loadout.catalog ? loadout.catalog.items ?? Array.Empty<Item>() : Array.Empty<Item>();
            for (int i = 0; i < Slots.Length; i++) {
                Slot slot = Slots[i];
                ui.Button(new Rect(40, 180 + i * 74, 185, 60), slot.ToString().ToUpperInvariant(), () => {
                    category = slot; page = 0; selected = null; previewing = false; Invalidate();
                }, category == slot);
            }
            ui.Button(new Rect(40, 575, 185, 54), "REFRESH", () => { Account.Refresh(); Invalidate(); },
                enabled: Account && !Account.IsRefreshing && Account.State != MokraPlayFab.AccountState.Banned);
            ui.Fill(new Rect(246, 126, 1, 510), MokraPanel.Muted);
            ui.Fill(new Rect(776, 126, 1, 510), MokraPanel.Muted);
            ui.Button(new Rect(270, 132, 226, 48), "ALL ITEMS", () => Filter(false), !ownedOnly);
            ui.Button(new Rect(512, 132, 226, 48), "OWNED", () => Filter(true), ownedOnly);
            var list = catalog.Where(item => item != null && item.model && !string.IsNullOrWhiteSpace(item.id) && item.slot == category && (!ownedOnly || loadout.Owns(item)))
                .OrderBy(item => item.label, StringComparer.Ordinal).ToArray();
            int pages = Mathf.Max(1, (list.Length + PageSize - 1) / PageSize);
            page = Mathf.Clamp(page, 0, pages - 1);
            if (list.Length == 0) ui.Label(new Rect(272, 204, 466, 90), catalog.Length == 0 ? "No cosmetics configured yet." : "No items match this category.", color: MokraPanel.Muted);
            for (int i = 0; i < PageSize && page * PageSize + i < list.Length; i++) {
                var item = list[page * PageSize + i];
                string state = loadout.IsEquipped(item) ? "EQUIPPED" : loadout.Owns(item) ? "OWNED" : "LOCKED";
                ui.Button(new Rect(270, 202 + i * 72, 468, 60), item.label + "   /   " + state,
                    () => { selected = item; previewing = true; Invalidate(); }, item == selected);
            }
            ui.Button(new Rect(270, 575, 78, 54), "PREV", () => Step(-1), enabled: page > 0);
            ui.Label(new Rect(363, 575, 282, 54), (page + 1) + " / " + pages, 22, TextAnchor.MiddleCenter);
            ui.Button(new Rect(660, 575, 78, 54), "NEXT", () => Step(1), enabled: page + 1 < pages);
            if (display) display.Apply(loadout ? loadout.Snapshot() : null, previewing ? selected : null);
            if (selected == null) {
                ui.Label(new Rect(805, 158, 350, 128), catalog.Length == 0 ? "New cosmetics will appear here when added by developers." : "Select an item to preview it on the display.", color: MokraPanel.Muted);
                return;
            }
            bool owned = loadout.Owns(selected);
            ui.Label(new Rect(805, 135, 356, 67), selected.label, 34, bold: true);
            ui.Label(new Rect(805, 215, 350, 106), selected.description, 25, TextAnchor.UpperLeft);
            ui.Label(new Rect(805, 335, 350, 82), owned ? selected.standardIssue ? "Standard issue" : "Verified in your PlayFab inventory" :
                "Requires the matching PlayFab inventory item.", 23, color: MokraPanel.Muted);
            ui.Button(new Rect(805, 478, 348, 62), previewing ? "SHOW EQUIPPED" : "PREVIEW",
                () => { previewing = !previewing; Invalidate(); }, previewing);
            ui.Button(new Rect(805, 559, 348, 70), loadout.IsEquipped(selected) ? "UNEQUIP" : "EQUIP",
                () => { if (loadout.Toggle(selected)) previewing = false; Invalidate(); }, enabled: owned);
        }

        void Filter(bool value) { ownedOnly = value; page = 0; selected = null; previewing = false; Invalidate(); }
        void Step(int amount) { page += amount; selected = null; previewing = false; Invalidate(); }

        void DrawKeyboard() {
            bool room = screen == MokraOS.Screen.CodeEntry;
            ui.Label(new Rect(50, 128, 1095, 62), room ? "Private room code" : "Change display name", 40, bold: true);
            ui.Fill(new Rect(50, 204, 1095, 70), new Color(.14f,.14f,.15f));
            ui.Label(new Rect(72, 208, 1051, 62), draft.Length == 0 ? (room ? "3–12 characters" : "3–25 characters") : draft, 32);
            string[] keys = { "1234567890", "QWERTYUIOP", "ASDFGHJKL", "ZXCVBNM" };
            for (int row = 0; row < keys.Length; row++)
                for (int col = 0; col < keys[row].Length; col++) {
                    char key = keys[row][col];
                    ui.Button(new Rect(50 + col * 110 + row * 21, 300 + row * 70, 93, 56),
                        key.ToString(), () => AddCharacter(key));
                }
            ui.Button(new Rect(930, 510, 215, 56), "BACKSPACE", Backspace);
            ui.Button(new Rect(50, 590, 225, 54), "CANCEL", GoBack);
            if (!room) ui.Button(new Rect(306, 590, 525, 54), "SPACE", () => AddCharacter(' '));
            ui.Button(new Rect(920, 590, 225, 54), "SAVE", SaveDraft, enabled: draft.Trim().Length >= 3);
        }

        void ReadKeyboard() {
            if (editingTerminal != this || (player && player.TrackingReady)) return;
            if (keyboard != Keyboard.current) {
                if (keyboard != null) keyboard.onTextInput -= Typed;
                keyboard = Keyboard.current;
                if (keyboard != null) keyboard.onTextInput += Typed;
            }
            if (keyboard == null) return;
            if (keyboard.backspaceKey.wasPressedThisFrame) Backspace();
            if (keyboard.enterKey.wasPressedThisFrame && draft.Trim().Length >= 3) SaveDraft();
            if (keyboard.escapeKey.wasPressedThisFrame) GoBack();
        }

        void Typed(char ch) {
            if (editingTerminal == this && canvas.enabled) AddCharacter(ch);
        }

        void EndEntry() {
            if (keyboard != null) keyboard.onTextInput -= Typed;
            keyboard = null;
            if (editingTerminal == this) editingTerminal = null;
        }

        void AddCharacter(char key) {
            bool room = screen == MokraOS.Screen.CodeEntry;
            if (draft.Length >= (room ? 12 : 25)) return;
            if ((key >= 'A' && key <= 'Z' || key >= 'a' && key <= 'z' || key >= '0' && key <= '9') || (!room && " _.-".Contains(key))) {
                draft += room ? char.ToUpperInvariant(key) : key;
                Invalidate();
            }
        }

        void Backspace() {
            if (draft.Length != 0) { draft = draft.Substring(0, draft.Length - 1); Invalidate(); }
        }

        void SaveDraft() {
            if (screen == MokraOS.Screen.CodeEntry) RoomCode = draft.Trim();
            else if (Account) Account.Rename(draft);
            GoBack();
        }
    }
}
