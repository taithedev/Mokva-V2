using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR;
using InputAction = UnityEngine.InputSystem.InputAction;
using InputActionType = UnityEngine.InputSystem.InputActionType;

namespace Mokra {
    [DefaultExecutionOrder(90)]
    public sealed class MokraOSMenu : MonoBehaviour {
        public MokraPlayer player;
        public MokraWardrobe template;
        public MokraWardrobe portableScreen;
        public MokraServices services;
        MokraWardrobe panel;
        Camera view;
        bool held,escapeRequested;float nextToggle;
        InputAction escapeAction;
        #region Input
        void OnEnable(){if(!Application.isEditor)return;escapeAction=new InputAction("Mokra OS",InputActionType.Button,"<Keyboard>/escape");escapeAction.performed+=EscapePressed;escapeAction.Enable();}
        void OnDisable(){escapeAction?.Dispose();escapeAction=null;escapeRequested=false;}
        void EscapePressed(InputAction.CallbackContext context){escapeRequested=true;}
        #endregion
        internal bool IsVr => player && player.VRActive && player.TrackingReady;
        static MokraOSMenu active;
        public static bool IsOpen => active && active.panel && active.panel.gameObject.activeSelf;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install() {
            SceneManager.sceneLoaded -= SceneReady;
            SceneManager.sceneLoaded += SceneReady;
            SceneReady(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        static void SceneReady(Scene scene, LoadSceneMode mode) {
            if (FindObjectOfType<MokraOSMenu>()) return;
            var source = System.Array.Find(FindObjectsOfType<MokraWardrobe>(),s=>!s.portable&&!s.WardrobeOnly);
            var player = FindObjectOfType<MokraPlayer>();
            var account = FindObjectOfType<MokraPlayFab>();
            var rooms = FindObjectOfType<MokraRooms>();
            if (!player || !source) return;
            var services = FindObjectOfType<MokraServices>();
            if (!services) {
                var serviceObject = new GameObject("Mokra online services");
                SceneManager.MoveGameObjectToScene(serviceObject, scene);
                services = serviceObject.AddComponent<MokraServices>();
                services.account = account;
                services.rooms = rooms;
            }
            var menu = player.gameObject.AddComponent<MokraOSMenu>();
            menu.player = player;
            menu.services = services;
            menu.template = source;
        }

        void Start() {
            if (!player) player = GetComponent<MokraPlayer>();
            if (!services) services = FindObjectOfType<MokraServices>();
            if (!template) template = System.Array.Find(FindObjectsOfType<MokraWardrobe>(),s=>!s.portable&&!s.WardrobeOnly);
            if (!player || !player.head || !template) { enabled = false; return; }
            view = player.head.GetComponent<Camera>();
            if (!view) { enabled = false; return; }
            view.cullingMask &= ~(1 << MokraPreviewStage.Layer);
            if(active&&active!=this){if(player.externalTracking&&!active.player.externalTracking)active.enabled=false;else{enabled=false;return;}}
            active = this;
        }

        void Update() {
            if (!view||active!=this) return;
            bool menuHeld = Menu(XRNode.LeftHand) || Menu(XRNode.RightHand);
            bool pcPressed = Application.isEditor && !player.VRActive && escapeRequested;escapeRequested=false;
            if (((menuHeld && !held) || pcPressed)&&Time.unscaledTime>=nextToggle) {
                nextToggle=Time.unscaledTime+.2f;
                if (IsOpen) Close();
                else Open();
            }
            held = menuHeld;
        }

        void OnGUI(){var e=Event.current;if(Application.isEditor&&active==this&&e.type==EventType.KeyDown&&e.keyCode==KeyCode.Escape){escapeRequested=true;e.Use();}}
        static bool Menu(XRNode node) =>
            InputDevices.GetDeviceAtXRNode(node).TryGetFeatureValue(CommonUsages.menuButton, out var pressed) && pressed;

        public void Close() {
            if (panel) panel.gameObject.SetActive(false);
        }

        public void OpenPage(MokraOS.Screen page){Open();if(panel)panel.OpenScreen(page);}
        public void Open() {
            if (!view || !template || (player.VRActive && !IsVr) || (!Application.isEditor && !IsVr)) return;
            if (!panel && portableScreen) {
                panel = Instantiate(portableScreen);
                panel.player = player; panel.rooms = template.rooms; panel.round = template.round;
                panel.loadout = template.loadout; panel.services = services; panel.viewCamera = view;
                panel.obstruction = 0; panel.reach = 3f;
            }
            if (!panel) {
                var root = new GameObject("Mokra OS portable display");
                root.SetActive(false);
                panel = root.AddComponent<MokraWardrobe>();
                panel.portable = true;
                panel.player = player;
                panel.rooms = template.rooms;
                panel.round = template.round;
                panel.loadout = template.loadout;
                panel.services = services;
                panel.viewCamera = view;
                // The portable panel owns its preview; never share the desk's scene display.
                panel.obstruction = 0;
                panel.reach = 3f;
                var canvas = new GameObject("Screen", typeof(RectTransform), typeof(Canvas));
                var rect = (RectTransform)canvas.transform;
                rect.SetParent(root.transform, false);
                rect.sizeDelta = MokraWardrobe.ScreenPixels;
                panel.canvas = canvas.GetComponent<Canvas>();
                panel.canvas.renderMode = RenderMode.WorldSpace;
                panel.canvas.sortingOrder = 20;
            }
            bool vr = IsVr;
            panel.desktopOverlay = !vr;
            panel.canvas.renderMode = vr ? RenderMode.WorldSpace : RenderMode.ScreenSpaceOverlay;
            var forward = vr ? Vector3.ProjectOnPlane(view.transform.forward, Vector3.up).normalized : view.transform.forward;
            if (forward.sqrMagnitude < .01f) forward = player.transform.forward;
            panel.transform.SetParent(player.transform, false);
            panel.transform.SetPositionAndRotation(view.transform.position + forward * (vr ? .65f : 1.15f) - Vector3.up * .045f,
                Quaternion.LookRotation(forward, Vector3.up));
            panel.canvas.transform.localScale = Vector3.one * (vr ? .00050f : .0011f);
            panel.gameObject.SetActive(true);
            panel.OpenScreen(MokraOS.Screen.Home);
        }

        public static void Dismiss() { if (active) active.Close(); }
        void OnDestroy() { if (active == this) active = null; if (panel) Destroy(panel.gameObject); }
    }
}
