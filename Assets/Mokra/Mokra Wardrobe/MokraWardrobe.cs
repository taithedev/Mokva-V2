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
    public sealed partial class MokraWardrobe : MonoBehaviour {
        public MokraLoadout loadout;
        public MokraPlayer player;
        public MokraRooms rooms;
        public MokraRound round;
        public MokraServices services;
        public bool portable;
        [SerializeField] bool standalone;
        public bool WardrobeOnly => standalone;
        [SerializeField] MokraCosmeticCatalog standaloneCatalog;
        public Canvas canvas;
        [Tooltip("Keep this world screen visible while the local player is inside this room.")]
        public BoxCollider visibilityZone;
        public MokraCosmeticDisplay display;
        public Transform displayTurntable;
        public Transform homeKey, backKey;
        public Camera viewCamera;
        public LayerMask obstruction = 1;
        [Min(.25f)] public float reach = 4f;
        public MokraOS.Screen startScreen = MokraOS.Screen.Rooms;

        public static Vector2 ScreenPixels => new Vector2(MokraPanel.W, MokraPanel.H);
        const int PageSize = 5;
        static readonly Slot[] Slots = (Slot[])Enum.GetValues(typeof(Slot));
        static readonly MokraOS.Screen[] Tabs = {
            MokraOS.Screen.Home, MokraOS.Screen.Rooms, MokraOS.Screen.Wardrobe, MokraOS.Screen.Account, MokraOS.Screen.Party, MokraOS.Screen.Applications, MokraOS.Screen.Settings
        };

        MokraPanel ui;
        MokraOS.Screen screen;
        Slot category;
        Item selected;
        MokraPreviewStage portrait;
        MokraCosmeticDisplay portraitSource;
        bool waitingForLocalAvatar;
        float nextAvatarCheck;
        string entryTitle;
        int entryLimit;
        MokraOS.Screen entryBack;
        Action<string> entryDone;
        int page;bool wardrobeColors;
        bool dirty = true, ownedOnly, previewing;
        bool leftDown, rightDown, leftTouch, rightTouch;
        string draft = "";
        Keyboard keyboard;
        static MokraWardrobe editingTerminal;
        internal static bool HasDesktopEntry => editingTerminal && editingTerminal.canvas && editingTerminal.canvas.enabled;
        public MokraPlayFab Account => loadout ? loadout.account : services ? services.account : null;
        public MokraComfort Comfort { get; private set; }
        public int InputMode => Mathf.Clamp(PlayerPrefs.GetInt("Mokra.OS.Input", 0), 0, 2);
        public string RoomCode { get; private set; } = "";
        public string RewardText { get; private set; } = "";

        CanvasGroup transition;float transitionAlpha=1;
        public void PhysicalKey(char key){if(EditingColor&&key>='0'&&key<='9'){ColorDigit(key-'0');return;}if(screen==MokraOS.Screen.TextEntry||screen==MokraOS.Screen.NameEntry||screen==MokraOS.Screen.CodeEntry)AddCharacter(key);}
        public void PhysicalEnter(){if(EditingColor){colorChannel=(colorChannel+1)%3;Invalidate();return;}if(screen!=MokraOS.Screen.TextEntry&&screen!=MokraOS.Screen.NameEntry&&screen!=MokraOS.Screen.CodeEntry){ui?.ActivateFocus();return;}if(screen==MokraOS.Screen.TextEntry||screen==MokraOS.Screen.NameEntry||screen==MokraOS.Screen.CodeEntry){if(ReadyToSave())SaveDraft();}}
        public void PhysicalBackspace()=>Backspace();
        public void PhysicalEscape(){if(portable)MokraOSMenu.Dismiss();else GoBack();}
        public void PhysicalTab()=>ui?.MoveFocus(1);
        RectTransform screenContent;
        internal bool desktopOverlay;

        void Awake() {
            if (!loadout) loadout = FindObjectOfType<MokraLoadout>();
            if (!player) player = FindObjectOfType<MokraPlayer>();
            if (!rooms) rooms = FindObjectOfType<MokraRooms>();
            if (!round) round = FindObjectOfType<MokraRound>();
            if (!viewCamera && player && player.head) viewCamera = player.head.GetComponent<Camera>();
            if (!viewCamera) viewCamera = Camera.main;
            if (player) Comfort = player.GetComponent<MokraComfort>();
            if (!canvas) canvas = GetComponentInChildren<Canvas>(true);
            if (!canvas) { enabled = false; return; }
            canvas.gameObject.layer = MokraPanel.Layer;
            if (viewCamera) viewCamera.cullingMask |= 1 << MokraPanel.Layer;
            canvas.worldCamera = viewCamera;
            screenContent = (RectTransform)canvas.transform;
            if (portable) {
                var content = new GameObject("Panel content", typeof(RectTransform));
                content.layer = MokraPanel.Layer;
                screenContent = (RectTransform)content.transform;
                screenContent.SetParent(canvas.transform, false);
                screenContent.anchorMin = screenContent.anchorMax = new Vector2(.5f,.5f);
                screenContent.anchoredPosition = Vector2.zero;
                screenContent.sizeDelta = ScreenPixels;
            }
            transition=screenContent.GetComponent<CanvasGroup>()??screenContent.gameObject.AddComponent<CanvasGroup>();
            ui = new MokraPanel(screenContent);
            if (display && !portable) display.gameObject.SetActive(false);
            OpenScreen(startScreen);
        }

        void OnEnable() {
            if (bound) Subscribe();
            Invalidate();
        }

        bool bound;
        void Start() {
            if (!services) services = FindObjectOfType<MokraServices>();
            if (!loadout) loadout = FindObjectOfType<MokraLoadout>();
            if (standalone && !loadout) BindStandalone();
            bound = true;
            Subscribe();
            Invalidate();
        }

        void BindStandalone() {
            var catalog = standaloneCatalog ? standaloneCatalog : display ? display.catalog : null;
            if (!catalog) return;
            var scene = gameObject.scene;
            var sceneAccount = services && services.account ? services.account : FindObjectOfType<MokraPlayFab>();
            var shared = new GameObject("Mokra wardrobe services");
            shared.SetActive(false);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(shared, scene);
            if (!sceneAccount) sceneAccount = shared.AddComponent<MokraPlayFab>();
            if (!services) {
                services = shared.AddComponent<MokraServices>();
                services.account = sceneAccount;
                services.rooms = rooms;
            }
            loadout = shared.AddComponent<MokraLoadout>();
            loadout.catalog = catalog;
            loadout.player = player;
            loadout.account = sceneAccount;
            loadout.services = services;
            shared.SetActive(true);
        }

        void Subscribe() {
            if (loadout) loadout.Changed += Invalidate;
            if (rooms) rooms.Changed += Invalidate;
            if (services) services.Changed += ServiceChanged;
        }

        void ServiceChanged() {
            if(resetColorPending&&services&&!services.Busy){resetColorPending=false;ReadDraftColor();}
            if ((screen==MokraOS.Screen.Staff||screen==MokraOS.Screen.TextEntry&&entryBack==MokraOS.Screen.Staff) &&
                (!services||!services.IsStaff)){confirmation=null;entryDone=null;OpenScreen(MokraOS.Screen.Rooms);}
            Invalidate();
        }

        void OnDestroy() {
            portrait?.Dispose();propPreview?.Dispose();
            observation?.Dispose();
        }

        void OnDisable() {
            confirmation=null;
            if(entrySecret)draft="";entrySecret=false;
            portrait?.Tick(false,false);propPreview?.Tick(false);
            observation?.Show(null);
            if (loadout) loadout.Changed -= Invalidate;
            if (rooms) rooms.Changed -= Invalidate;
            if (services) services.Changed -= ServiceChanged;
            if (canvas) canvas.enabled = false;
            EndEntry();
        }

        void Invalidate() => dirty = true;

        public void OpenScreen(MokraOS.Screen next) {
            if(WardrobeOnly)next=MokraOS.Screen.Wardrobe;
            else if(next!=MokraOS.Screen.Home&&next!=MokraOS.Screen.Account&&next!=MokraOS.Screen.Rooms&&next!=MokraOS.Screen.NameEntry&&next!=MokraOS.Screen.Party&&
                next!=MokraOS.Screen.Customization&&next!=MokraOS.Screen.Settings&&next!=MokraOS.Screen.Staff&&
                next!=MokraOS.Screen.TextEntry&&next!=MokraOS.Screen.CodeEntry&&next!=MokraOS.Screen.Safety)next=MokraOS.Screen.Rooms;
            EndEntry();ui?.ResetFocus();
            if(next==MokraOS.Screen.Account)LoadProfileStatistics();
            if(next==MokraOS.Screen.Applications&&screen!=next)LoadApplication();
            if (next == MokraOS.Screen.Staff && (!services || !services.IsStaff)) next = MokraOS.Screen.Rooms;
            transitionAlpha=1;
            screen = next;
            if(next==MokraOS.Screen.Customization){int tint=services?services.ColorCodes:0x999;draftR=tint>>8;draftG=(tint>>4)&15;draftB=tint&15;}
            if (next == MokraOS.Screen.NameEntry || next == MokraOS.Screen.CodeEntry || next == MokraOS.Screen.TextEntry || next==MokraOS.Screen.Customization) editingTerminal = this;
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

        void BeginEntry(string title, string text, int limit, MokraOS.Screen back, Action<string> done) {
            entrySecret=false;
            entryTitle = title; entryLimit = limit; entryBack = back; entryDone = done;
            OpenScreen(MokraOS.Screen.TextEntry);
            draft = text ?? "";
        }

        void GoBack() => OpenScreen(screen == MokraOS.Screen.TextEntry ? entryBack : screen == MokraOS.Screen.NameEntry ? MokraOS.Screen.Rooms :
            screen == MokraOS.Screen.CodeEntry ? MokraOS.Screen.Rooms : MokraOS.Screen.Home);

        public bool IsInsideVisibilityZone(Vector3 position) {
            if (!visibilityZone || !visibilityZone.enabled || !visibilityZone.gameObject.activeInHierarchy) return false;
            var offset=visibilityZone.transform.InverseTransformPoint(position)-visibilityZone.center;
            var half=visibilityZone.size*.5f;
            return Mathf.Abs(offset.x)<=half.x && Mathf.Abs(offset.y)<=half.y && Mathf.Abs(offset.z)<=half.z;
        }

        bool ScreenVisible(Vector3 eyePosition) {
            if (desktopOverlay) return true;
            if (!portable && IsInsideVisibilityZone(player ? player.transform.position : eyePosition)) return true;
            var offset=eyePosition-canvas.transform.position;
            return (portable || !MokraOSMenu.IsOpen) && offset.sqrMagnitude < (reach+3f)*(reach+3f) &&
                Vector3.Dot(offset,canvas.transform.forward)<0;
        }

        void Update() {
            TickMosFriends();TickPlayerReport();
            if (ui == null) return;
            RecordRoomHistory();
            transitionAlpha=1;if(transition)transition.alpha=transitionAlpha*Mathf.Clamp(PlayerPrefs.GetFloat("Mokra.OS.Brightness",1),.4f,1);
            if (!viewCamera) {
                viewCamera = Camera.main;
                if (!viewCamera) return;
                viewCamera.cullingMask |= 1 << MokraPanel.Layer;
                canvas.worldCamera = viewCamera;
            }
            bool visible = ScreenVisible(viewCamera.transform.position);
            if (portable && screenContent) {
                float scale = desktopOverlay ? Mathf.Min(Screen.width / (float)MokraPanel.W, Screen.height / (float)MokraPanel.H) * .85f : 1;
                screenContent.localScale = Vector3.one * scale;
            }
            canvas.enabled = visible;
            if (!visible) { leftDown=rightDown=leftTouch=rightTouch=false; portrait?.Tick(false,false);propPreview?.Tick(false); return; }
            if((screen==MokraOS.Screen.TextEntry||screen==MokraOS.Screen.NameEntry||screen==MokraOS.Screen.CodeEntry)&&Time.unscaledTime>=nextCursor){nextCursor=Time.unscaledTime+.25f;dirty=true;}


            if(screen==MokraOS.Screen.Applications&&application=="Friends"&&Time.unscaledTime>=nextFriendPresence){nextFriendPresence=Time.unscaledTime+10;rooms?.RefreshFriendPresence((applicationData["Friends"] as Newtonsoft.Json.Linq.JArray??new Newtonsoft.Json.Linq.JArray()).Select(f=>(string)f["FriendPlayFabId"]).ToArray());dirty=true;}
            if((screen==MokraOS.Screen.Mods||screen==MokraOS.Screen.Staff&&controlTab=="mods")&&Time.unscaledTime>=nextModStatus){nextModStatus=Time.unscaledTime+1;dirty=true;}
            if(waitingForLocalAvatar&&Time.unscaledTime>=nextAvatarCheck){
                nextAvatarCheck=Time.unscaledTime+.5f;dirty=true;
            }
            if (dirty) { Draw(); dirty = false; }
            propPreview?.Tick(screen==MokraOS.Screen.Staff&&controlTab=="objects");
            portrait?.Tick(screen == MokraOS.Screen.Wardrobe || screen == MokraOS.Screen.Account || screen == MokraOS.Screen.Customization || screen==MokraOS.Screen.Staff&&controlTab=="testing"&&services&&services.Permission("DeveloperMenu"), screen == MokraOS.Screen.Wardrobe || screen == MokraOS.Screen.Customization);
            if (!portable && MokraOSMenu.IsOpen) { leftDown=rightDown=leftTouch=rightTouch=false; return; }
            bool editorInput=Application.isEditor&&(!player||!player.VRActive);
            if (editorInput&&(screen == MokraOS.Screen.NameEntry || screen == MokraOS.Screen.CodeEntry || screen == MokraOS.Screen.TextEntry || EditingColor))ReadKeyboard();
            RenewTesting();
            if(editorInput)ReadNavigation();
            if(Mathf.Abs(scrollOffset)>.01f){scrollOffset=0;ui.ScrollOffset(scrollOffset);dirty=true;}
            if(editorInput&&Mouse.current!=null&&Mathf.Abs(Mouse.current.scroll.ReadValue().y)>.1f&&(screen==MokraOS.Screen.Wardrobe&&!wardrobeColors||screen==MokraOS.Screen.Staff)){int direction=Mouse.current.scroll.ReadValue().y>0?-1:1;if(screen==MokraOS.Screen.Wardrobe)page=Mathf.Max(0,page+direction);else controlPage=Mathf.Max(0,controlPage+direction);scrollOffset=0;Invalidate();}
            if (!desktopOverlay && player && player.TrackingReady) {
                int left = Hand(XRNode.LeftHand, player.leftHand, InputMode != 2, ref leftDown, ref leftTouch);
                int right = Hand(XRNode.RightHand, player.rightHand, InputMode != 1, ref rightDown, ref rightTouch);
                ui.Hover(right >= 0 ? right : left);
            } else {
                leftDown = rightDown = leftTouch = rightTouch = false;
                var mouse = Mouse.current;
                if (!editorInput || mouse == null) { ui.Hover(-1); return; }
                int hit = desktopOverlay ? ui.ScreenPoint(mouse.position.ReadValue()) :
                    ui.Point(viewCamera.ScreenPointToRay(mouse.position.ReadValue()), reach, obstruction);
                ui.Hover(hit);
                if (!mouse.rightButton.isPressed && mouse.leftButton.wasPressedThisFrame) ui.Press(hit);
                else if(!mouse.rightButton.isPressed && mouse.leftButton.isPressed)ui.Drag(hit);
            }
        }

        MokraLocalFinger[] localFingers=Array.Empty<MokraLocalFinger>();
        float nextFingerScan;
        int lastActivationFrame=-1;

        int Hand(XRNode node, Transform hand, bool allowed, ref bool wasDown, ref bool wasTouching) {
            bool left=node==XRNode.LeftHand;
            if (!allowed || !hand || !player.IsHandTracked(left)) { wasDown = wasTouching = false; return -1; }
            var device = InputDevices.GetDeviceAtXRNode(node);
            bool down = device.TryGetFeatureValue(CommonUsages.triggerButton, out var pressed)
                ? pressed : device.TryGetFeatureValue(CommonUsages.trigger,out float trigger)&&trigger>.65f;
            int aim=ui.Point(new Ray(hand.position,hand.forward),reach,obstruction);
            if(Time.unscaledTime>=nextFingerScan){
                var binding=player.GetComponent<MokraTrackedAvatarBinding>();
                localFingers=binding&&binding.avatar?binding.avatar.GetComponentsInChildren<MokraLocalFinger>():Array.Empty<MokraLocalFinger>();
                nextFingerScan=Time.unscaledTime+1;
            }
            var tip=hand.TransformPoint(Vector3.forward*.075f);
            int touch = -1;
            foreach(var finger in localFingers){
                if(!finger||finger.left!=left||!MokraLocalFinger.Accept(finger.GetComponent<Collider>(),out _))continue;
                if(finger.name=="FC Index")tip=finger.GetComponent<Collider>().bounds.center;
                int hit=finger.Touch(ui);if(hit>=0&&touch<0)touch=hit;
            }
            bool home = NearKey(homeKey, tip), back = NearKey(backKey, tip);
            bool touching = touch >= 0 || home || back;
            bool activated = false;
            int hitTarget=touch>=0?touch:aim;
            if (lastActivationFrame!=Time.frameCount && (touching && !wasTouching || down && !wasDown && hitTarget>=0)) {
                if (home) OpenScreen(MokraOS.Screen.Home);
                else if (back) GoBack();
                else ui.Press(hitTarget);
                lastActivationFrame=Time.frameCount;
                activated = true;
            }
            if(!activated&&hitTarget>=0&&(touch>=0&&wasTouching||down&&wasDown))ui.Drag(hitTarget);
            if (activated) {MokraHaptics.Pulse(node == XRNode.LeftHand, .25f, .055f);if(MokraHitFeedback.Local)MokraHitFeedback.Local.Tap(node==XRNode.LeftHand,tip);}
            wasTouching = touching;
            wasDown = down;
            return hitTarget;
        }

        bool NearKey(Transform key, Vector3 tip) =>
            key && Vector3.Dot(tip - key.position, transform.forward) < .035f && (key.position - tip).sqrMagnitude < .011f;

        float nextCursor,scrollOffset;
        public void PhysicalCommand(string command){
            if(command=="OPTION1"||command=="OPTION2"||command=="OPTION3"){
                if(EditingColor){colorChannel=command[command.Length-1]-'1';Invalidate();return;}
                if(command=="OPTION1")PhysicalEnter();else if(command=="OPTION2")PhysicalEscape();else OpenScreen(MokraOS.Screen.Home);
                return;
            }
            if(command=="UP"||command=="DOWN"){ui?.MoveDirectional(command=="UP"?Vector2.down:Vector2.up);return;}
            if(command=="LEFT"||command=="RIGHT"){
                if(EditingColor){int n=colorChannel==0?draftR:colorChannel==1?draftG:draftB;ColorDigit((n+(command=="LEFT"?9:1))%10);}
                else ui?.MoveDirectional(command=="LEFT"?Vector2.left:Vector2.right);
            }
        }
        void ReadNavigation(){
            if(portable&&XRSettings.isDeviceActive)return;
            var keys=Keyboard.current;if(keys==null)return;
            if(keys.f1Key.wasPressedThisFrame)PhysicalCommand("OPTION1");if(keys.f2Key.wasPressedThisFrame)PhysicalCommand("OPTION2");if(keys.f3Key.wasPressedThisFrame)PhysicalCommand("OPTION3");
            if(screen==MokraOS.Screen.TextEntry||screen==MokraOS.Screen.NameEntry||screen==MokraOS.Screen.CodeEntry)return;
            if(keys.upArrowKey.wasPressedThisFrame)PhysicalCommand("UP");if(keys.downArrowKey.wasPressedThisFrame)PhysicalCommand("DOWN");
            if(keys.leftArrowKey.wasPressedThisFrame)PhysicalCommand("LEFT");if(keys.rightArrowKey.wasPressedThisFrame)PhysicalCommand("RIGHT");
            if(!EditingColor&&keys.enterKey.wasPressedThisFrame)PhysicalEnter();
        }
        void Draw() {
            if(!WardrobeOnly){DrawMos();return;}
            ui.Clear();ui.ContentLayout(false);
            ui.Fill(new Rect(0,0,1200,900),MokraPanel.Ink);
            ui.Label(new Rect(40,24,1120,64),"M.O.S / WARDROBE",42,bold:true);
            ui.Fill(new Rect(40,100,1120,2),MokraPanel.Muted);
            DrawWardrobe();
            ui.Finish();
        }

        void DrawWardrobe() {
            ui.Button(new Rect(805,125,162,50),"EQUIPMENT",()=>{wardrobeColors=false;Invalidate();},!wardrobeColors);
            ui.Button(new Rect(980,125,175,50),"COLORS",()=>{wardrobeColors=true;int tint=services?services.ColorCodes:0x999;draftR=tint>>8;draftG=(tint>>4)&15;draftB=tint&15;Invalidate();},wardrobeColors);
            if(wardrobeColors){CustomizationPage();return;}
            ui.Label(new Rect(40, 128, 205, 43), "Equipment", 26, bold: true);
            var catalog = loadout && loadout.catalog ? loadout.catalog.items ?? Array.Empty<Item>() : Array.Empty<Item>();
            for (int i = 0; i < Slots.Length; i++) {
                Slot slot = Slots[i];
                ui.Button(new Rect(40, 180 + i * 74, 185, 60), slot.ToString().ToUpperInvariant(), () => {
                    category = slot; page = 0; selected = null; previewing = false; Invalidate();
                }, category == slot);
            }
            ui.Button(new Rect(40, 575, 185, 54), Account && Account.IsReady ? "REFRESH" : "SIGN IN", () => { Account.Refresh(); Invalidate(); },
                enabled: Account && !Account.IsRefreshing && Account.State != MokraPlayFab.AccountState.Banned);
            ui.Fill(new Rect(246, 126, 1, 510), MokraPanel.Muted);
            ui.Fill(new Rect(776, 126, 1, 510), MokraPanel.Muted);
            ui.Button(new Rect(270, 132, 226, 48), "ALL ITEMS", () => Filter(false), !ownedOnly);
            ui.Button(new Rect(512, 132, 226, 48), "OWNED", () => Filter(true), ownedOnly);
            var list = catalog.Where(item => item != null && item.model && !string.IsNullOrWhiteSpace(item.id) && item.slot == category && (!ownedOnly || loadout.Owns(item)))
                .OrderBy(item => item.label, StringComparer.Ordinal).ToArray();
            int pages = Mathf.Max(1, (list.Length + PageSize - 1) / PageSize);
            page = Mathf.Clamp(page, 0, pages - 1);
            if (list.Length == 0) {
                string empty = catalog.Length == 0 ? "No wearable cosmetics in this map’s catalog." :
                    ownedOnly && Account && !Account.InventoryAvailable ? "Your inventory is unavailable." :
                    ownedOnly ? "You don’t own items in this category." : "This category has no cosmetics.";
                ui.Label(new Rect(272, 205, 466, 100), empty, color: MokraPanel.Muted);
            }
            string accountStatus = !Account ? "Local wardrobe" : !Account.IsReady ? Account.Status :
                Account.InventoryAvailable ? "Inventory ready" : Account.InventoryStatus;
            ui.Label(new Rect(270, 627, 500, 42), accountStatus, 17, color: MokraPanel.Muted);
            for (int i = 0; i < PageSize && page * PageSize + i < list.Length; i++) {
                var item = list[page * PageSize + i];
                string state = loadout.IsEquipped(item) ? "EQUIPPED" : loadout.Owns(item) ? "OWNED" : "LOCKED";
                ui.Button(new Rect(270, 202 + i * 72, 468, 60), item.label + "   /   " + state,
                    () => { selected = item; previewing = true; Invalidate(); }, item == selected);
            }
            ui.Button(new Rect(270, 575, 78, 54), "PREV", () => Step(-1), enabled: page > 0);
            ui.Label(new Rect(363, 575, 282, 54), (page + 1) + " / " + pages, 22, TextAnchor.MiddleCenter);
            ui.Button(new Rect(660, 575, 78, 54), "NEXT", () => Step(1), enabled: page + 1 < pages);
            DrawPortrait(new Rect(825,219,310,310), previewing ? selected : null);
            if (selected == null) {
                ui.Label(new Rect(805, 177, 350, 34), catalog.Length == 0 ? "YOUR AVATAR" : "Select an item to preview it.", color: MokraPanel.Muted);
                return;
            }
            bool owned = loadout.Owns(selected);
            ui.Label(new Rect(805, 177, 356, 34), selected.label, 25, bold: true);
            ui.Label(new Rect(805, 537, 348, 58), selected.description, 25, TextAnchor.UpperLeft);
            ui.Label(new Rect(805, 601, 348, 42), owned ? selected.standardIssue ? "Standard issue" : "Owned in your inventory" :
                Account && Account.InventoryAvailable ? "Requires the matching item in your inventory." : "Connect your account to check ownership.", 18, color: MokraPanel.Muted);
            ui.Button(new Rect(805, 655, 162, 67), previewing ? "SHOW EQUIPPED" : "PREVIEW",
                () => { previewing = !previewing; Invalidate(); }, previewing);
            ui.Button(new Rect(981, 655, 172, 67), loadout.IsEquipped(selected) ? "UNEQUIP" : "EQUIP",
                () => { if (loadout.Toggle(selected)) previewing = false; Invalidate(); }, enabled: owned && !loadout.IsSaving);
        }

        internal void DrawPortrait(Rect area, Item item = null) {
            var binding = WardrobeOnly && player ? player.GetComponent<MokraTrackedAvatarBinding>() : null;
            var localAvatar = binding ? binding.avatar : null;
            var source = WardrobeOnly ? (localAvatar ? binding.outfit : null) : display;
            waitingForLocalAvatar=WardrobeOnly && !source;
            if (!source) {
                if(WardrobeOnly){
                    portrait?.Dispose();
                    portrait=null;portraitSource=null;
                    ui.Label(area,"Waiting for your avatar",22,TextAnchor.MiddleCenter,color:MokraPanel.Muted);
                }
                return;
            }
            if (portraitSource != source || portrait == null) {
                portrait?.Dispose();
                portraitSource=source;
                portrait=new MokraPreviewStage(source,localAvatar);
            }
            portrait.Apply(loadout ? loadout.Snapshot() : null,item);if(screen!=MokraOS.Screen.Staff){portrait.Expression(-1,false);portrait.TestSurface(null);}
            portrait.Tint((screen==MokraOS.Screen.Customization||screen==MokraOS.Screen.Wardrobe&&wardrobeColors)?MokraServices.DecodeDigits((draftR<<8)|(draftG<<4)|draftB):services?services.PlayerColor:Color.white);
            ui.Picture(area,portrait.Source);
        }

        void Filter(bool value) { ownedOnly = value; page = 0; selected = null; previewing = false; Invalidate(); }
        void Step(int amount) { page += amount; selected = null; previewing = false; Invalidate(); }

        void DrawKeyboard() {
            bool room = screen == MokraOS.Screen.CodeEntry;
            ui.Label(new Rect(50, 128, 1095, 62), screen == MokraOS.Screen.TextEntry ? entryTitle : room ? "Room code" : "Change display name", 40, bold: true);
            ui.Fill(new Rect(50, 204, 1095, 70), new Color(.14f,.14f,.15f));
            string visibleDraft=entrySecret?new string('*',draft.Length):draft;if(screen==MokraOS.Screen.TextEntry&&visibleDraft.Length>72)visibleDraft="..."+visibleDraft.Substring(visibleDraft.Length-72);ui.Label(new Rect(72,208,1051,62),visibleDraft+(Time.unscaledTime%1<.55f?"_":" "),screen==MokraOS.Screen.TextEntry?26:32);
            if(!portable){ui.Label(new Rect(75,325,1045,140),"USE THE PHYSICAL KEYBOARD\n[BACK] ERASE   [ENTER] CONFIRM",28,TextAnchor.MiddleCenter,color:MokraPanel.Orange);ui.Button(new Rect(80,560,470,65),"CANCEL",GoBack);ui.Button(new Rect(650,560,470,65),"CONFIRM",SaveDraft,enabled:ReadyToSave());return;}
            string[] keys = entrySecret ? new[]{"1234567890",lowercase?"qwertyuiop":"QWERTYUIOP",lowercase?"asdfghjkl":"ASDFGHJKL",lowercase?"zxcvbnm!@#":"ZXCVBNM!@#"} : new[]{"1234567890", "QWERTYUIOP", "ASDFGHJKL", "ZXCVBNM@+"};
            for (int row = 0; row < keys.Length; row++)
                for (int col = 0; col < keys[row].Length; col++) {
                    char key = keys[row][col];
                    ui.Button(new Rect(50 + col * 110 + row * 21, 300 + row * 70, 93, 56),
                        key.ToString(), () => AddCharacter(key));
                }
            ui.Button(new Rect(930, 510, 215, 56), "BACKSPACE", Backspace);
            if(entrySecret)ui.Button(new Rect(50,510,190,56),lowercase?"SHIFT":"LOWERCASE",()=>{lowercase=!lowercase;Invalidate();});
            ui.Button(new Rect(50, 590, 225, 54), "CANCEL", GoBack);
            if (!room) {
                ui.Button(new Rect(306,590,290,54),"SPACE",() => AddCharacter(' '));
                ui.Button(new Rect(612,590,69,54),"-",() => AddCharacter('-'));
                ui.Button(new Rect(697,590,69,54),".",() => AddCharacter('.'));
                ui.Button(new Rect(781,590,69,54),"_",() => AddCharacter('_'));
            }
            ui.Button(new Rect(920, 590, 225, 54), "SAVE", SaveDraft, enabled: ReadyToSave());
        }

        void ReadKeyboard() {
            if (editingTerminal != this || !canvas || !canvas.enabled || (portable && XRSettings.isDeviceActive)) return;
            if (keyboard != Keyboard.current) {
                if (keyboard != null) keyboard.onTextInput -= Typed;
                keyboard = Keyboard.current;
                if (keyboard != null) keyboard.onTextInput += Typed;
            }
            if (keyboard == null) return;
            if (keyboard.backspaceKey.wasPressedThisFrame) Backspace();
            if(keyboard.enterKey.wasPressedThisFrame){if(EditingColor)PhysicalEnter();else if(ReadyToSave())SaveDraft();}
            if (!portable && keyboard.escapeKey.wasPressedThisFrame) GoBack();
        }

        void Typed(char ch) {if(editingTerminal!=this||!canvas||!canvas.enabled||(portable&&XRSettings.isDeviceActive))return;if(EditingColor){if(ch>='0'&&ch<='9')ColorDigit(ch-'0');return;}
            if (editingTerminal == this && canvas.enabled) AddCharacter(ch);
        }

        void EndEntry() {
            if (keyboard != null) keyboard.onTextInput -= Typed;
            keyboard = null;
            if (editingTerminal == this) editingTerminal = null;
        }

        void AddCharacter(char key) {
            bool room = screen == MokraOS.Screen.CodeEntry;
            if (draft.Length >= (screen == MokraOS.Screen.TextEntry ? entryLimit : room ? 12 : 25)) return;
            if ((key >= 'A' && key <= 'Z' || key >= 'a' && key <= 'z' || key >= '0' && key <= '9') || (entrySecret&&!char.IsControl(key)) || (!room && " _.-@+#:,!?()/".Contains(key))) {
                draft += room ? char.ToUpperInvariant(key) : key;
                Invalidate();
            }
        }

        void Backspace() {
            if (draft.Length != 0) { draft = draft.Substring(0, draft.Length - 1); Invalidate(); }
        }

        bool ReadyToSave() => screen == MokraOS.Screen.TextEntry ||
            (draft.Trim().Length >= 3 && (screen != MokraOS.Screen.NameEntry ||
                Account && Account.IsReady && !Account.IsRefreshing && MokraPlayFab.IsValidName(draft) && draft.Trim()!=Account.DisplayName));

        void SaveDraft() {
            if (screen == MokraOS.Screen.TextEntry) { entryDone?.Invoke(entrySecret?draft:draft.Trim()); draft="";entrySecret=false;GoBack(); return; }
            if (screen == MokraOS.Screen.CodeEntry) RoomCode = draft.Trim();
            else if (Account) { Account.Rename(draft); Invalidate(); return; }
            GoBack();
        }
    }
}
