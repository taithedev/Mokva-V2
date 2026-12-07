/* MOKRA DOOR V3.1 — SINGLE SCRIPT — Unity 2022.3 / Photon PUN 2 / PlayFab Legacy
 * Attach MokraDoor to each object and choose Door, Button, or Keycard.
 * Door: assign moving child, capture closed pose, use scene PhotonView and valid View ID.
 * Button: assign target Door; Auto Setup adds trigger and Rigidbody as needed. FC is the finger tag.
 * Keycard: set level; enable Keycard Scanner on the button. Use separate GameObjects for each role.
 * For protected doors, use Copy PlayFab CloudScript in the door Inspector and append/publish
 * to existing Legacy CloudScript. Create/grant ModeratorAccess in Legacy Economy.
 * Configure Photon custom authentication and PublishUserId; no client-supplied identities.
 * Sniglet-Regular.ttf should be imported into Assets; otherwise uses standard Unity font.
 * Replace existing MokraDoor.cs in place; keep .meta. Migrate old separate buttons/keycards
 * to the new component roles and rebind their events before removing old scripts.
 * PUN master is not a trusted server; shared open doors can be followed through. Keycard
 * levels are gameplay data, not secure credentials. Protect privileged operations separately.
 * Embedded server handler returns eligibility for a supplied ID and does not verify room membership.
 */
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using Photon.Pun;
using Photon.Realtime;
using PlayFab;
using PlayFab.ClientModels;
#if UNITY_EDITOR
using UnityEditor;
#endif

[DisallowMultipleComponent]
[AddComponentMenu("Mokra/Door")]
public class MokraDoor : MonoBehaviourPunCallbacks
{
    public enum ComponentRole { Door, Button, Keycard }
    [SerializeField] private ComponentRole componentRole = ComponentRole.Door;
    [SerializeField] private MokraDoor door;
    [SerializeField] private ActionMode action = ActionMode.OpenOnly;
    [SerializeField] private string fingerTag = "FC";
    [SerializeField] private bool requireLocalPhotonView = true;
    [SerializeField] private bool keycardScanner;
    [SerializeField, Min(.1f)] private float cooldown = .5f;
    [SerializeField, Min(0)] private int keycardLevel = 1;
    private float nextPress;
    public ComponentRole Role => componentRole;
    public int KeycardLevel => keycardLevel;
    public enum AccessMode { Everyone, Keycard, PlayFabItem, StaffRank, ItemOrStaff, ItemAndStaff, ItemAndKeycard }
    public enum KeycardMode { MinimumLevel, ExactLevel }
    public enum MotionMode { Slide, Rotate, SlideAndRotate }
    public enum ActionMode { Toggle, OpenOnly, CloseOnly }

    [SerializeField] private Transform movingPart;
    [SerializeField] private MotionMode motionMode = MotionMode.Slide;
    [SerializeField] private Vector3 closedLocalPosition;
    [SerializeField] private Vector3 closedLocalEuler;
    [SerializeField] private Vector3 openOffset = new Vector3(0, 2, 0);
    [SerializeField] private Vector3 openRotation = new Vector3(0, 90, 0);
    [SerializeField, Min(.05f)] private float openDuration = .65f;
    [SerializeField, Min(.05f)] private float closeDuration = .65f;
    [SerializeField] private AnimationCurve motionCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);
    [SerializeField] private bool startOpen;
    [SerializeField] private bool autoClose = true;
    [SerializeField, Min(.2f)] private float autoCloseDelay = 4;
    [SerializeField] private bool locked;
    [SerializeField] private Collider obstructionSensor;
    [SerializeField] private LayerMask obstructionLayers;

    [SerializeField] private AccessMode accessMode = AccessMode.Everyone;
    [SerializeField] private string doorId = "mod_vent";
    [SerializeField] private string requiredItemId = "ModeratorAccess";
    [SerializeField] private string minimumStaffRank = "Moderator";
    [SerializeField] private string cloudFunction = "MokraDoor_CheckAccess";
    [SerializeField] private KeycardMode keycardMode = KeycardMode.MinimumLevel;
    [SerializeField, Min(0)] private int requiredKeycardLevel = 1;
    [SerializeField] private bool allowOfflinePublicDoors = true;
    [SerializeField, Min(.1f)] private float interactionCooldown = .5f;
    [SerializeField, Min(2)] private float verificationTimeout = 10;

    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip openingSound, closingSound, grantedSound, deniedSound;
    [SerializeField] private UnityEvent onOpened, onClosed, onAccessGranted, onAccessDenied;

    private bool initialized, targetOpen, ready, waiting, initialLocked, joined;
    private float fraction, transitionStart, transitionDuration;
    private double transitionTime, closeAt, requestExpires;
    private float nextLocalRequest, nextSyncRequest;
    private int requestCounter, pendingRequest, authorityEpoch;
    private readonly Dictionary<int, double> pendingActors = new Dictionary<int, double>();
    private readonly Dictionary<int, double> lastActorRequest = new Dictionary<int, double>();
    private bool Networked => PhotonNetwork.InRoom;
    private bool Authority => !Networked || PhotonNetwork.IsMasterClient;
    private double Now => Networked ? PhotonNetwork.Time : Time.realtimeSinceStartupAsDouble;
    public bool IsOpen => targetOpen;
    public bool IsMoving => Mathf.Abs(fraction - (targetOpen ? 1f : 0f)) > .001f;
    public bool IsVerifying => waiting;
    public string LastAccessResult { get; private set; } = "Ready";
    public bool IsLocked => locked;

    private void Awake() { if (Role == ComponentRole.Door) Initialize(); }
    private void Start() { if (Role == ComponentRole.Door && Networked) JoinState(); }

    private void OnTriggerEnter(Collider other)
    {
        if (Role != ComponentRole.Button || !other || Time.unscaledTime < nextPress || !door || door.Role != ComponentRole.Door) return;
        bool localFinger = Mokra.MokraLocalFinger.Accept(other, out var trackedFinger);
        if (!keycardScanner && trackedFinger && !localFinger) return;
        if (PhotonNetwork.InRoom)
        {
            PhotonView view = other.GetComponentInParent<PhotonView>();
            if ((view && !view.IsMine) || (!view && requireLocalPhotonView && (keycardScanner || !localFinger))) return;
        }
        int level = -1;
        if (keycardScanner)
        {
            MokraDoor card = null;
            foreach (var candidate in other.GetComponentsInParent<MokraDoor>())
                if (candidate.Role == ComponentRole.Keycard) { card = candidate; break; }
            if (!card) return;
            level = card.KeycardLevel;
        }
        else if (other.tag != fingerTag) return;
        nextPress = Time.unscaledTime + cooldown;
        door.Request(action, level);
    }

    public void Press()
    {
        if (Role == ComponentRole.Door) { Request(ActionMode.Toggle); return; }
        if (Role != ComponentRole.Button || keycardScanner || !door || door.Role != ComponentRole.Door || Time.unscaledTime < nextPress) return;
        nextPress = Time.unscaledTime + cooldown;
        door.Request(action);
    }
    private void Initialize()
    {
        if (initialized) return;
        initialized = true;
        initialLocked = locked;
        targetOpen = startOpen;
        fraction = transitionStart = startOpen ? 1 : 0;
        transitionTime = Now;
        ready = !Networked || PhotonNetwork.IsMasterClient;
        closeAt = startOpen && autoClose ? Now + autoCloseDelay : 0;
        ApplyPose(fraction);
    }

    private void Update()
    {
        if (Role != ComponentRole.Door || !initialized) return;
        float previous = fraction;
        fraction = Evaluate(Now);
        if (Mathf.Abs(previous - fraction) > .00001f) ApplyPose(fraction);
        if (Mathf.Abs(previous - fraction) > .00001f)
        {
            if (fraction >= 1f) onOpened?.Invoke();
            else if (fraction <= 0f) onClosed?.Invoke();
        }
        if (Networked && !joined) JoinState();
        if (Networked && !ready && !Authority && Time.unscaledTime >= nextSyncRequest && photonView && photonView.ViewID != 0)
        { nextSyncRequest = Time.unscaledTime + 2; photonView.RPC(nameof(RpcRequestState), RpcTarget.MasterClient); }
        if (waiting && Now >= requestExpires) FinishLocal(false, "Verification timed out");
        if (!ready || !Authority) return;
        if (targetOpen && autoClose && closeAt > 0 && Now >= closeAt)
        {
            if (IsObstructed()) closeAt = Now + .5;
            else SetAuthoritativeState(false);
        }
        else if (!targetOpen && IsMoving && IsObstructed()) SetAuthoritativeState(true);
    }

    private float Evaluate(double time)
    {
        if (transitionDuration <= 0) return targetOpen ? 1 : 0;
        float t = Mathf.Clamp01((float)((time - transitionTime) / transitionDuration));
        if (t >= 1) return targetOpen ? 1 : 0;
        float eased = motionCurve == null ? t : Mathf.Clamp01(motionCurve.Evaluate(t));
        return Mathf.Lerp(transitionStart, targetOpen ? 1 : 0, eased);
    }

    private void ApplyPose(float amount)
    {
        if (!movingPart) return;
        bool slide = motionMode != MotionMode.Rotate;
        bool rotate = motionMode != MotionMode.Slide;
        movingPart.localPosition = closedLocalPosition + (slide ? openOffset * amount : Vector3.zero);
        movingPart.localRotation = Quaternion.Euler(closedLocalEuler) *
            (rotate ? Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(openRotation), amount) : Quaternion.identity);
    }

    private bool IsObstructed()
    {
        if (!obstructionSensor || !obstructionSensor.enabled || obstructionLayers.value == 0) return false;
        Bounds b = obstructionSensor.bounds;
        return Physics.CheckBox(b.center, b.extents, Quaternion.identity, obstructionLayers, QueryTriggerInteraction.Ignore);
    }

    public void PressButton() => Press();
    public void Interact() => PressButton();
    public void ToggleDoor() => PressButton();
    public void OpenDoor() => Request(ActionMode.OpenOnly, -1);
    public void CloseDoor() => Request(ActionMode.CloseOnly, -1);
    public void ScanKeycard(int level) => Request(ActionMode.Toggle, level);
    public void RequestWithKeycard(int level) => ScanKeycard(level);

    public void Request(ActionMode action, int keycardLevel = -1)
    {
        if (Role != ComponentRole.Door) return;
        Initialize();
        if (waiting || Time.unscaledTime < nextLocalRequest) return;
        nextLocalRequest = Time.unscaledTime + interactionCooldown;
        if (locked || !ready) { FinishLocal(false, locked ? "Door locked" : "Synchronizing"); return; }
        waiting = true;
        pendingRequest = ++requestCounter;
        requestExpires = Now + verificationTimeout + 2;
        LastAccessResult = "Checking access...";
        if (Networked)
        {
            if (!photonView || photonView.ViewID == 0) { FinishLocal(false, "Missing network View ID"); return; }
            photonView.RPC(nameof(RpcRequest), RpcTarget.MasterClient, (int)action, keycardLevel, pendingRequest);
        }
        else if (allowOfflinePublicDoors && !UsesPlayFab())
            CheckRequest(null, action, keycardLevel, pendingRequest);
        else FinishLocal(false, "Join a room to use this door");
    }

    private bool UsesPlayFab() => accessMode != AccessMode.Everyone && accessMode != AccessMode.Keycard;
    private bool RequiresKeycard() => accessMode == AccessMode.Keycard || accessMode == AccessMode.ItemAndKeycard;
    private bool ValidCard(int level) => level >= 0 && (keycardMode == KeycardMode.ExactLevel ? level == requiredKeycardLevel : level >= requiredKeycardLevel);

    [PunRPC]
    private void RpcRequest(int action, int card, int requestId, PhotonMessageInfo info)
    {
        if (Role != ComponentRole.Door || !Networked || !PhotonNetwork.IsMasterClient || info.Sender == null || action < 0 || action > 2) return;
        int actor = info.Sender.ActorNumber;
        double now = Now;
        if (pendingActors.TryGetValue(actor, out double expires) && now < expires) { Reply(info.Sender, requestId, false, "Request already pending"); return; }
        if (lastActorRequest.TryGetValue(actor, out double last) && now - last < interactionCooldown) { Reply(info.Sender, requestId, false, "Please retry"); return; }
        lastActorRequest[actor] = now;
        CheckRequest(info.Sender, (ActionMode)action, card, requestId);
    }

    private void CheckRequest(Player player, ActionMode action, int card, int requestId)
    {
        if (!Authority || !ready || locked) { Reply(player, requestId, false, "Door unavailable"); return; }
        if (RequiresKeycard() && !ValidCard(card)) { Reply(player, requestId, false, "Keycard rejected"); return; }
        if (!UsesPlayFab()) { CompleteRequest(player, action, requestId, true, "Access granted"); return; }
        if (player == null || string.IsNullOrEmpty(player.UserId) || string.IsNullOrWhiteSpace(doorId) || !PlayFabClientAPI.IsClientLoggedIn())
        { Reply(player, requestId, false, "PlayFab identity or login unavailable"); return; }
        if (string.IsNullOrWhiteSpace(cloudFunction)) { Reply(player, requestId, false, "Missing CloudScript function"); return; }
        int actor = player.ActorNumber;
        double deadline = Now + verificationTimeout;
        int epoch = authorityEpoch;
        pendingActors[actor] = deadline;
        var parameters = new Dictionary<string, object> { { "doorId", doorId }, { "targetPlayerId", player.UserId }, { "mode", accessMode.ToString() }, { "itemId", requiredItemId }, { "minimumRank", minimumStaffRank } };
        PlayFabClientAPI.ExecuteCloudScript(new ExecuteCloudScriptRequest
        {
            FunctionName = cloudFunction,
            FunctionParameter = parameters,
            GeneratePlayStreamEvent = false
        }, result =>
        {
            if (!AcceptCallback(actor, deadline, epoch)) return;
            bool allowed = false;
            if (result.Error == null && result.FunctionResult is IDictionary<string, object> data &&
                data.TryGetValue("allowed", out object value) && value is bool flag) allowed = flag;
            CompleteRequest(player, action, requestId, allowed, allowed ? "Access granted" : "PlayFab access denied");
        }, error =>
        {
            if (!AcceptCallback(actor, deadline, epoch)) return;
            Reply(player, requestId, false, "PlayFab verification failed");
        });
    }

    private bool AcceptCallback(int actor, double deadline, int epoch)
    {
        if (!this || !Networked || !Authority || epoch != authorityEpoch || !pendingActors.TryGetValue(actor, out double current) || current != deadline) return false;
        pendingActors.Remove(actor);
        return Now <= deadline && PhotonNetwork.CurrentRoom.GetPlayer(actor) != null;
    }

    private void CompleteRequest(Player player, ActionMode action, int requestId, bool allowed, string reason)
    {
        if (!Authority || locked || !ready) allowed = false;
        if (!allowed) { Reply(player, requestId, false, locked ? "Door locked" : reason); return; }
        bool next = action == ActionMode.Toggle ? !targetOpen : action == ActionMode.OpenOnly;
        if (!next && IsObstructed()) { Reply(player, requestId, false, "Door obstructed"); return; }
        SetAuthoritativeState(next);
        Reply(player, requestId, true, reason);
    }

    private void Reply(Player player, int requestId, bool allowed, string reason)
    {
        if (player == null || player.IsLocal) { if (waiting && requestId == pendingRequest) FinishLocal(allowed, reason); return; }
        if (Networked && Authority) photonView.RPC(nameof(RpcReply), player, requestId, allowed, reason);
    }

    [PunRPC]
    private void RpcReply(int requestId, bool allowed, string reason, PhotonMessageInfo info)
    {
        if (!FromMaster(info) || !waiting || requestId != pendingRequest) return;
        FinishLocal(allowed, reason);
    }

    private void FinishLocal(bool allowed, string reason)
    {
        waiting = false;
        LastAccessResult = reason;
        PlaySound(allowed ? grantedSound : deniedSound);
        if (allowed) onAccessGranted?.Invoke(); else onAccessDenied?.Invoke();
    }

    private void SetAuthoritativeState(bool open)
    {
        if (!Authority) return;
        if (targetOpen != open)
        {
            float from = Evaluate(Now);
            float duration = Mathf.Max(.05f, (open ? openDuration : closeDuration) * Mathf.Abs((open ? 1 : 0) - from));
            SetState(open, from, Now, duration, open && autoClose ? Now + duration + autoCloseDelay : 0, locked, true);
        }
        else if (open && autoClose) closeAt = Now + (IsMoving ? Math.Max(0, transitionDuration - (Now - transitionTime)) : 0) + autoCloseDelay;
        SendState(null);
    }

    private void SetState(bool open, float from, double started, float duration, double closes, bool isLocked, bool sound)
    {
        bool changed = targetOpen != open;
        ready = true;
        targetOpen = open;
        transitionStart = Mathf.Clamp01(from);
        transitionTime = started;
        transitionDuration = Mathf.Max(0, duration);
        closeAt = closes;
        locked = isLocked;
        fraction = Evaluate(Now);
        ApplyPose(fraction);
        if (sound && changed) PlaySound(open ? openingSound : closingSound);
    }

    private void SendState(Player recipient)
    {
        if (!Networked || !Authority || !photonView || photonView.ViewID == 0) return;
        object[] args = { targetOpen, transitionStart, transitionTime, transitionDuration, closeAt, locked, recipient == null };
        if (recipient == null) photonView.RPC(nameof(RpcState), RpcTarget.Others, args);
        else photonView.RPC(nameof(RpcState), recipient, args);
    }

    private bool FromMaster(PhotonMessageInfo info) => Role == ComponentRole.Door && Networked && info.Sender != null && PhotonNetwork.MasterClient != null && info.Sender.ActorNumber == PhotonNetwork.MasterClient.ActorNumber;
    [PunRPC]
    private void RpcState(bool open, float from, double started, float duration, double closes, bool isLocked, bool sound, PhotonMessageInfo info)
    {
        if (!FromMaster(info)) return;
        SetState(open, from, started, duration, closes, isLocked, sound);
    }
    [PunRPC]
    private void RpcRequestState(PhotonMessageInfo info)
    {
        if (Role == ComponentRole.Door && Networked && Authority && info.Sender != null) SendState(info.Sender);
    }

    private void JoinState()
    {
        if (Role != ComponentRole.Door || !Networked || joined) return;
        joined = true;
        authorityEpoch++;
        pendingActors.Clear(); lastActorRequest.Clear(); waiting = false;
        ready = Authority;
        if (Authority) { SetState(startOpen, startOpen ? 1 : 0, Now, 0, startOpen && autoClose ? Now + autoCloseDelay : 0, initialLocked, false); }
        else if (photonView && photonView.ViewID != 0) photonView.RPC(nameof(RpcRequestState), RpcTarget.MasterClient);
    }
    public override void OnJoinedRoom() { JoinState(); }
    public override void OnPlayerEnteredRoom(Player newPlayer) { if (Role == ComponentRole.Door && Authority) SendState(newPlayer); }
    public override void OnPlayerLeftRoom(Player otherPlayer) { if (Role != ComponentRole.Door) return; pendingActors.Remove(otherPlayer.ActorNumber); lastActorRequest.Remove(otherPlayer.ActorNumber); }
    public override void OnMasterClientSwitched(Player newMasterClient)
    {
        if (Role != ComponentRole.Door) return;
        authorityEpoch++; pendingActors.Clear(); lastActorRequest.Clear();
        if (waiting) FinishLocal(false, "Host changed; retry");
        if (Authority) { ready = true; SendState(null); }
        else if (photonView && photonView.ViewID != 0) photonView.RPC(nameof(RpcRequestState), RpcTarget.MasterClient);
    }
    public override void OnLeftRoom()
    {
        if (Role != ComponentRole.Door) return;
        joined = false;
        authorityEpoch++; pendingActors.Clear(); lastActorRequest.Clear(); waiting = false; ready = true;
        SetState(startOpen, startOpen ? 1 : 0, Now, 0, startOpen && autoClose ? Now + autoCloseDelay : 0, initialLocked, false);
    }

    private void PlaySound(AudioClip clip) { if (audioSource && clip) audioSource.PlayOneShot(clip); }

#if UNITY_EDITOR
    public void EditorCaptureClosed() { if (!movingPart) return; closedLocalPosition = movingPart.localPosition; closedLocalEuler = movingPart.localEulerAngles; }
    public void EditorPreview(bool open) { if (Application.isPlaying) { if (!Networked) SetAuthoritativeState(open); return; } ApplyPose(open ? 1 : 0); }
    public Transform EditorMovingPart => movingPart;
    public void EditorAutoSetup()
    {
        if (Role == ComponentRole.Keycard) return;
        if (Role == ComponentRole.Button)
        {
            if (!door)
                foreach (var candidate in GetComponentsInParent<MokraDoor>())
                    if (candidate.Role == ComponentRole.Door) { door = candidate; break; }
            var trigger = GetComponent<Collider>();
            if (!trigger) trigger = Undo.AddComponent<BoxCollider>(gameObject);
            Undo.RecordObject(trigger, "Set up button trigger");
            trigger.isTrigger = true;
            if (!GetComponentInParent<Rigidbody>())
            {
                var body = Undo.AddComponent<Rigidbody>(gameObject);
                body.isKinematic = true;
                body.useGravity = false;
            }
            return;
        }
        if (!GetComponent<PhotonView>()) Undo.AddComponent<PhotonView>(gameObject);
        if (!movingPart)
        {
            movingPart = transform.Find("DoorPanel");
            if (!movingPart) movingPart = transform.Find("Door");
        }
        if (!audioSource) audioSource = GetComponent<AudioSource>();
        if (!audioSource) { audioSource = Undo.AddComponent<AudioSource>(gameObject); audioSource.playOnAwake = false; audioSource.spatialBlend = 1; }
    }
#endif
}

#if UNITY_EDITOR
[CustomEditor(typeof(MokraDoor))]
public class MokraDoorInspector : Editor
{
    private bool motion = true, access = true, safety = false, audio = false, events = false;
    private Font sniglet;
    private const string CloudScript = @"// Append this to your existing PlayFab Legacy CloudScript revision. Do not replace other handlers.
// Server configuration is the authority; client arguments never choose the permission rule.
var mokraDoorRules = {
    mod_vent: { mode: ""PlayFabItem"", itemId: ""ModeratorAccess"" },
    staff_vent: { mode: ""StaffRank"", minimumRank: ""Moderator"" },
    staff_or_item: { mode: ""ItemOrStaff"", itemId: ""ModeratorAccess"", minimumRank: ""Moderator"" },
    staff_and_item: { mode: ""ItemAndStaff"", itemId: ""ModeratorAccess"", minimumRank: ""Moderator"" },
    card_and_item: { mode: ""ItemAndKeycard"", itemId: ""ModeratorAccess"" }
};
var mokraDoorRanks = { Moderator: 1, Admin: 2, Developer: 3, Owner: 4 };
function mokraDoorHasOwn(obj, key) { return Object.prototype.hasOwnProperty.call(obj, key); }
handlers.MokraDoor_CheckAccess = function(args, context) {
    var deny = { allowed: false };
    if (!args || typeof args.doorId !== ""string"" || !mokraDoorHasOwn(mokraDoorRules, args.doorId)) return deny;
    var rule = mokraDoorRules[args.doorId];
    var player = args.targetPlayerId;
    if (typeof player !== ""string"" || !/^[A-Fa-f0-9]{1,64}$/.test(player)) return deny;
    if (args.mode !== rule.mode || (rule.itemId && args.itemId !== rule.itemId) ||
        (rule.minimumRank && args.minimumRank !== rule.minimumRank)) return deny;
    try {
        var hasItem = false, hasRank = false;
        if (rule.itemId) {
            var inv = server.GetUserInventory({ PlayFabId: player }).Inventory || [];
            for (var i = 0; i < inv.length; i++) {
                var item = inv[i];
                if (item.ItemId === rule.itemId &&
                    (!item.Expiration || Date.parse(item.Expiration) > Date.now()) &&
                    (item.RemainingUses === undefined || item.RemainingUses === null || item.RemainingUses > 0)) {
                    hasItem = true; break;
                }
            }
        }
        if (rule.minimumRank) {
            // Replace this lookup with your existing authoritative staff-role resolver if needed.
            var data = server.GetUserReadOnlyData({ PlayFabId: player, Keys: [""StaffRank""] }).Data || {};
            var rank = data.StaffRank ? data.StaffRank.Value : """";
            hasRank = mokraDoorHasOwn(mokraDoorRanks, rank) && mokraDoorHasOwn(mokraDoorRanks, rule.minimumRank) &&
                      mokraDoorRanks[rank] >= mokraDoorRanks[rule.minimumRank];
        }
        switch (rule.mode) {
            case ""PlayFabItem"": case ""ItemAndKeycard"": return { allowed: hasItem };
            case ""StaffRank"": return { allowed: hasRank };
            case ""ItemOrStaff"": return { allowed: hasItem || hasRank };
            case ""ItemAndStaff"": return { allowed: hasItem && hasRank };
            default: return deny;
        }
    } catch (e) { return deny; }
};
";
    private void OnEnable()
    {
        foreach (string guid in AssetDatabase.FindAssets("Sniglet t:Font"))
        {
            var font = AssetDatabase.LoadAssetAtPath<Font>(AssetDatabase.GUIDToAssetPath(guid));
            if (font != null) { sniglet = font; break; }
        }
    }
    private void Field(string name) { var p = serializedObject.FindProperty(name); if (p != null) EditorGUILayout.PropertyField(p, true); }
    private void Fields(params string[] names) { foreach (string name in names) Field(name); }
    private bool Section(string title, bool state) { EditorGUILayout.Space(5); return EditorGUILayout.BeginFoldoutHeaderGroup(state, title); }
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        var door = (MokraDoor)target;
        var title = new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleCenter, fontSize = 30, fixedHeight = 48 };
        title.normal.textColor = Color.white;
        if (sniglet) title.font = sniglet;
        Rect rect = GUILayoutUtility.GetRect(0, 48, GUILayout.ExpandWidth(true));
        if (!EditorGUIUtility.isProSkin) EditorGUI.DrawRect(rect, new Color(.15f,.15f,.15f));
        GUI.Label(rect, "Mokra Door", title);
        if (!sniglet) EditorGUILayout.HelpBox("Import Sniglet-Regular.ttf anywhere under Assets to enable the title font.", MessageType.Info);
        using (new EditorGUI.DisabledScope(Application.isPlaying)) Field("componentRole");
        var role = (MokraDoor.ComponentRole)serializedObject.FindProperty("componentRole").enumValueIndex;
        if (role != MokraDoor.ComponentRole.Door)
        {
            if (role == MokraDoor.ComponentRole.Button)
            {
                Fields("door", "action", "keycardScanner", "requireLocalPhotonView", "cooldown");
                if (!serializedObject.FindProperty("keycardScanner").boolValue) Field("fingerTag");
                EditorGUILayout.HelpBox("Assign the target Door component. Access is checked by that door for every press.", MessageType.Info);
            }
            else Field("keycardLevel");
            serializedObject.ApplyModifiedProperties();
            if (role == MokraDoor.ComponentRole.Button)
            {
                using (new EditorGUI.DisabledScope(Application.isPlaying))
                    if (GUILayout.Button("Auto Setup Button")) { Undo.RecordObject(door, "Setup button"); door.EditorAutoSetup(); EditorUtility.SetDirty(door); }
                if (Application.isPlaying && GUILayout.Button("Test Press")) door.Press();
            }
            return;
        }
        motion = Section("Door & Motion", motion);
        if (motion) Fields("movingPart", "motionMode", "closedLocalPosition", "closedLocalEuler", "openOffset", "openRotation", "openDuration", "closeDuration", "motionCurve", "startOpen");
        EditorGUILayout.EndFoldoutHeaderGroup();
        access = Section("Access Control", access);
        if (access)
        {
            Field("accessMode");
            var mode = (MokraDoor.AccessMode)serializedObject.FindProperty("accessMode").enumValueIndex;
            if (mode != MokraDoor.AccessMode.Everyone && mode != MokraDoor.AccessMode.Keycard)
            {
                Fields("doorId", "cloudFunction");
                if (mode != MokraDoor.AccessMode.StaffRank) Field("requiredItemId");
                if (mode == MokraDoor.AccessMode.StaffRank || mode == MokraDoor.AccessMode.ItemOrStaff || mode == MokraDoor.AccessMode.ItemAndStaff) Field("minimumStaffRank");
                if (GUILayout.Button("Copy PlayFab CloudScript")) EditorGUIUtility.systemCopyBuffer = CloudScript;
                EditorGUILayout.HelpBox("Match the door ID, mode, item ID and rank to the server-side CloudScript rule. Mismatched settings are denied.", MessageType.Info);
            }
            if (mode == MokraDoor.AccessMode.Keycard || mode == MokraDoor.AccessMode.ItemAndKeycard) Fields("keycardMode", "requiredKeycardLevel");
            Fields("locked", "allowOfflinePublicDoors", "interactionCooldown", "verificationTimeout");
        }
        EditorGUILayout.EndFoldoutHeaderGroup();
        safety = Section("Auto Close & Obstruction", safety);
        if (safety) Fields("autoClose", "autoCloseDelay", "obstructionSensor", "obstructionLayers");
        EditorGUILayout.EndFoldoutHeaderGroup();
        audio = Section("Audio", audio);
        if (audio) Fields("audioSource", "openingSound", "closingSound", "grantedSound", "deniedSound");
        EditorGUILayout.EndFoldoutHeaderGroup();
        events = Section("Unity Events", events);
        if (events) Fields("onOpened", "onClosed", "onAccessGranted", "onAccessDenied");
        EditorGUILayout.EndFoldoutHeaderGroup();
        serializedObject.ApplyModifiedProperties();
        EditorGUILayout.Space(6);
        if (!door.GetComponent<PhotonView>()) EditorGUILayout.HelpBox("Add a scene PhotonView for multiplayer (Auto Setup can add it).", MessageType.Warning);
        if (!door.EditorMovingPart) EditorGUILayout.HelpBox("Assign a moving child panel. Keep the PhotonView and button on the stationary frame.", MessageType.Warning);
        using (new EditorGUI.DisabledScope(Application.isPlaying))
        {
            if (GUILayout.Button("Auto Setup")) { Undo.RecordObject(door, "Setup Mokra Door"); door.EditorAutoSetup(); EditorUtility.SetDirty(door); }
            if (GUILayout.Button("Capture Current Pose as Closed")) { Undo.RecordObject(door, "Capture closed pose"); door.EditorCaptureClosed(); EditorUtility.SetDirty(door); }
        }
        using (new EditorGUI.DisabledScope(Application.isPlaying && PhotonNetwork.InRoom))
        {
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Test Open")) Preview(door, true);
            if (GUILayout.Button("Test Close")) Preview(door, false);
            EditorGUILayout.EndHorizontal();
        }
        if (Application.isPlaying)
        {
            EditorGUILayout.LabelField("Status", door.LastAccessResult);
            if (GUILayout.Button("Test Access / Interact")) door.PressButton();
        }
        EditorGUILayout.HelpBox("Photon: use a scene PhotonView with a valid View ID and no observed transform. Protected doors need PlayFab-authenticated Photon User IDs and PublishUserId enabled.", MessageType.None);
    }
    private static void Preview(MokraDoor door, bool open)
    {
        if (!Application.isPlaying && door.EditorMovingPart) Undo.RecordObject(door.EditorMovingPart, "Preview Mokra Door");
        door.EditorPreview(open);
        if (!Application.isPlaying && door.EditorMovingPart) { PrefabUtility.RecordPrefabInstancePropertyModifications(door.EditorMovingPart); EditorUtility.SetDirty(door.EditorMovingPart); }
    }
}
#endif
