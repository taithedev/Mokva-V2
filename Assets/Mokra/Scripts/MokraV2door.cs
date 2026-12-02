using System;
using System.Reflection;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Serialization;
using Hashtable = ExitGames.Client.Photon.Hashtable;

#if UNITY_EDITOR
using UnityEditor;
#endif

[DisallowMultipleComponent]
public class MokraDoor : MonoBehaviourPunCallbacks
{
    #region Modes

    public enum ComponentMode { Door, Keycard }
    public enum MovementMode { OpenPoint, CustomTransform }
    public enum AccessMode { Disabled, MinimumLevel, ExactLevel }

    [SerializeField] private ComponentMode componentMode;
    [Min(1)] public int KeycardLevel = 1;

    #endregion

    #region Door Settings

    [SerializeField] private Transform door;
    [SerializeField] private MovementMode movementMode;
    [SerializeField] private Transform openPoint;
    [SerializeField] private Vector3 openPosition;
    [SerializeField] private Vector3 openRotation;
    [FormerlySerializedAs("openDuration")]
    [SerializeField, Min(0.01f)] private float moveDuration = 1.5f;
    [FormerlySerializedAs("closeDuration")]
    [SerializeField, Min(0f)] private float closeMoveDuration;
    [SerializeField, Min(0f)] private float cooldown = 2f;
    [SerializeField] private AnimationCurve movementCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);
    [SerializeField] private bool autoClose;
    [SerializeField, Min(0f)] private float autoCloseDelay = 5f;
    [SerializeField] private bool openOnly;
    [SerializeField] private bool startsOpen;

    #endregion

    #region Access

    [SerializeField] private AccessMode accessMode;
    [SerializeField, Min(1)] private int requiredKeycardLevel = 1;
    [SerializeField] private bool locked;
    [SerializeField] private string handTag = "HandTag";
    [SerializeField] private bool allowButtonUseWhenKeycardEnabled;
    [SerializeField] private bool requireOwnershipToTrigger;
    [SerializeField] private bool synchronizeWithPhoton = true;

    #endregion

    #region Feedback

    [SerializeField] private Renderer buttonRenderer;
    [SerializeField] private Material greenMaterial;
    [SerializeField] private Material redMaterial;
    [SerializeField, Min(0)] private int materialIndex;
    [SerializeField, Min(0f)] private float deniedFlashDuration = 0.5f;
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip openSound;
    [SerializeField] private AudioClip closeSound;
    [SerializeField] private AudioClip deniedSound;
    [SerializeField, Range(0f, 1f)] private float openVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float closeVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float deniedVolume = 1f;
    [SerializeField] private UnityEvent onOpened = new UnityEvent();
    [SerializeField] private UnityEvent onClosed = new UnityEvent();
    [FormerlySerializedAs("onDenied")]
    [SerializeField] private UnityEvent onAccessDenied = new UnityEvent();
    [SerializeField] private UnityEvent onLocked = new UnityEvent();
    [SerializeField] private UnityEvent onUnlocked = new UnityEvent();

    #endregion

    #region Runtime State

    private struct DoorState
    {
        public bool Open, Locked;
        public int Start;
        public float Duration, Cooldown, AutoDelay;
    }

    private DoorState state;
    private Vector3 closedPosition, openedPosition;
    private Quaternion closedRotation, openedRotation;
    private bool initialized, roomReady, pending, completionPending;
    private float pendingUntil, deniedUntil, nextRoomCheck;
    private Material displayedMaterial;
    private PhotonView view;

    [SerializeField, HideInInspector] private bool editorPreviewOpen;
    [SerializeField, HideInInspector] private Vector3 previewClosedPosition;
    [SerializeField, HideInInspector] private Quaternion previewClosedRotation;

    public bool IsOpen => initialized && state.Open && Elapsed >= state.Duration;
    public bool IsBusy => initialized && (pending || Elapsed < state.Duration + state.Cooldown);
    public bool IsLocked => initialized ? state.Locked : locked;
    public bool CanInteract => initialized && isActiveAndEnabled && door && !IsBusy && !IsLocked && (!Networked || roomReady);
    private bool Networked => synchronizeWithPhoton && PhotonNetwork.InRoom;
    private int Clock => Networked ? PhotonNetwork.ServerTimestamp : unchecked((int)(Time.unscaledTime * 1000f));
    private float Elapsed => Mathf.Max(0f, unchecked(Clock - state.Start) / 1000f);
    private string RoomKey => view ? "mokra.door." + view.ViewID : string.Empty;
    private bool HasSceneView => view && view.ViewID > 0 && view.IsSceneView;

    #endregion

    #region Lifecycle

    private void Awake()
    {
        if (componentMode != ComponentMode.Door) return;
        if (!ValidSetup())
        {
            Debug.LogWarning("Mokra Door: missing or invalid door/open point.", this);
            ShowMaterial(false);
            return;
        }
        if (editorPreviewOpen)
        {
            door.localPosition = previewClosedPosition;
            door.localRotation = previewClosedRotation;
            editorPreviewOpen = false;
        }
        closedPosition = door.localPosition;
        closedRotation = door.localRotation;
        GetOpenPose(out openedPosition, out openedRotation);
        view = GetComponent<PhotonView>();
        initialized = true;
        ResetState();
    }

    public override void OnEnable()
    {
        base.OnEnable();
        if (initialized && Networked) { roomReady = false; JoinState(); }
    }

    public override void OnDisable()
    {
        base.OnDisable();
        pending = false;
        if (initialized) ShowMaterial(false);
    }

    private void Update()
    {
        if (!initialized || !door) return;
        if (Networked && !roomReady && Time.unscaledTime >= nextRoomCheck)
        {
            nextRoomCheck = Time.unscaledTime + 1f;
            JoinState();
        }
        if (pending && Time.unscaledTime >= pendingUntil) pending = false;
        ApplyPose();
        if (completionPending && Elapsed >= state.Duration)
        {
            completionPending = false;
            if (state.Open) onOpened?.Invoke(); else onClosed?.Invoke();
        }
        if ((!Networked || (roomReady && PhotonNetwork.IsMasterClient)) && !IsBusy && state.Open && state.AutoDelay >= 0f && Elapsed >= state.Duration + state.AutoDelay)
            AcceptRequest(0, 0, true);
        ShowMaterial(CanInteract && Time.unscaledTime >= deniedUntil);
    }

    private void ResetState()
    {
        roomReady = pending = completionPending = false;
        state = new DoorState { Open = startsOpen, Locked = locked, Start = Clock, AutoDelay = autoClose ? Mathf.Max(0, autoCloseDelay) : -1f };
        ApplyPose();
    }

    #endregion

    #region Interaction

    private void OnTriggerEnter(Collider other)
    {
        if (!initialized || !isActiveAndEnabled || IsBusy || !other || (Networked && !roomReady)) return;
        if (Networked && requireOwnershipToTrigger)
        {
            PhotonView owner = other.GetComponentInParent<PhotonView>();
            if (owner && !owner.IsMine) return;
        }
        int level = ReadCardLevel(other);
        if (level > 0) Request(2, level);
        else if (IsHand(other)) Request(2, 0);
    }

    private bool IsHand(Collider other)
    {
        if (string.IsNullOrEmpty(handTag)) return false;
        for (Transform t = other.transform; t; t = t.parent)
            if (t.gameObject.tag == handTag) return true;
        return false;
    }

    private static int ReadCardLevel(Component item)
    {
        if (!item) return 0;
        foreach (MokraDoor card in item.GetComponentsInParent<MokraDoor>(true))
            if (card.componentMode == ComponentMode.Keycard) return Mathf.Max(1, card.KeycardLevel);
        foreach (MonoBehaviour legacy in item.GetComponentsInParent<MonoBehaviour>(true))
        {
            if (!legacy || legacy.GetType().Name != "MokraKeycard") continue;
            FieldInfo field = legacy.GetType().GetField("KeycardLevel", BindingFlags.Instance | BindingFlags.Public);
            if (field != null && field.FieldType == typeof(int)) return Mathf.Max(1, (int)field.GetValue(legacy));
        }
        return 0;
    }

    private bool AccessGranted(int level)
    {
        if (accessMode == AccessMode.Disabled) return true;
        if (level == 0) return allowButtonUseWhenKeycardEnabled;
        int required = Mathf.Max(1, requiredKeycardLevel);
        return accessMode == AccessMode.MinimumLevel ? level >= required : level == required;
    }

    public bool HasAccess(Component keycard) => AccessGranted(ReadCardLevel(keycard));
    public void ToggleDoor() => Request(2, 0);
    public void OpenDoor() => Request(1, 0);
    public void CloseDoor() => Request(0, 0);
    public bool TryToggleDoor(Component keycard) => Request(2, ReadCardLevel(keycard));
    public bool TryInteract(Component keycard) => TryToggleDoor(keycard);
    public bool TrySetDoor(bool open, Component keycard) => Request(open ? 1 : 0, ReadCardLevel(keycard));
    public void LockDoor() => SetLocked(true);
    public void UnlockDoor() => SetLocked(false);

    public void SetLocked(bool value)
    {
        if (!initialized || (Networked && (!roomReady || !PhotonNetwork.IsMasterClient))) return;
        if (state.Locked == value || pending) return;
        DoorState next = state;
        next.Locked = value;
        Commit(next);
    }

    private bool Request(int action, int level)
    {
        if (!initialized || IsBusy || !isActiveAndEnabled || (Networked && !roomReady)) return false;
        if (IsLocked || !AccessGranted(level)) { Deny(); return false; }
        if (!Networked || PhotonNetwork.IsMasterClient) return AcceptRequest(action, level, false);
        pending = true;
        pendingUntil = Time.unscaledTime + 2f;
        view.RPC(nameof(RPC_RequestDoor), RpcTarget.MasterClient, action, level);
        return true;
    }

    [PunRPC]
    private void RPC_RequestDoor(int action, int level, PhotonMessageInfo info)
    {
        if (!Networked || !PhotonNetwork.IsMasterClient || !roomReady || action < 0 || action > 2 || level < 0) return;
        if (!AcceptRequest(action, level, false) && info.Sender != null)
            view.RPC(nameof(RPC_RequestRejected), info.Sender);
    }

    [PunRPC]
    private void RPC_RequestRejected(PhotonMessageInfo info)
    {
        if (!Networked || info.Sender == null || !info.Sender.IsMasterClient) return;
        pending = false;
        Deny();
    }

    private bool AcceptRequest(int action, int level, bool system)
    {
        if (!initialized || !door || !isActiveAndEnabled || IsBusy) return false;
        if (!system && (state.Locked || !AccessGranted(level))) return false;
        bool open = action == 2 ? !state.Open : action == 1;
        if (open == state.Open || (!system && openOnly && !open)) return false;
        DoorState next = new DoorState
        {
            Open = open,
            Locked = state.Locked,
            Start = Clock,
            Duration = Mathf.Max(0.01f, !open && closeMoveDuration > 0 ? closeMoveDuration : moveDuration),
            Cooldown = Mathf.Max(0, cooldown),
            AutoDelay = autoClose ? Mathf.Max(0, autoCloseDelay) : -1f
        };
        return Commit(next);
    }

    #endregion

    #region Photon State

    public override void OnJoinedRoom() { if (initialized && Networked) JoinState(); }
    public override void OnLeftRoom() { if (initialized) ResetState(); }
    public override void OnDisconnected(DisconnectCause cause) { if (initialized) ResetState(); }
    public override void OnMasterClientSwitched(Player newMasterClient)
    {
        if (!initialized || !Networked) return;
        pending = false;
        JoinState();
    }

    private void JoinState()
    {
        if (!HasSceneView || PhotonNetwork.CurrentRoom == null) return;
        if (PhotonNetwork.CurrentRoom.CustomProperties.TryGetValue(RoomKey, out object raw) && TryDecode(raw, out DoorState next))
        {
            bool first = !roomReady;
            roomReady = true;
            pending = false;
            ApplyState(next, first);
        }
        else if (PhotonNetwork.IsMasterClient && !pending)
        {
            DoorState initial = new DoorState { Open = startsOpen, Locked = locked, Start = Clock, AutoDelay = autoClose ? Mathf.Max(0, autoCloseDelay) : -1f };
            Commit(initial);
        }
    }

    public override void OnRoomPropertiesUpdate(Hashtable changed)
    {
        if (!initialized || !Networked || !HasSceneView || !changed.ContainsKey(RoomKey)) return;
        if (!TryDecode(changed[RoomKey], out DoorState next)) return;
        bool first = !roomReady;
        roomReady = true;
        pending = false;
        ApplyState(next, first);
    }

    private bool Commit(DoorState next)
    {
        if (!Networked) { ApplyState(next, false); return true; }
        if (!HasSceneView || !PhotonNetwork.IsMasterClient || PhotonNetwork.CurrentRoom == null) return false;
        object[] packed = { next.Open, next.Locked, next.Start, next.Duration, next.Cooldown, next.AutoDelay };
        if (!PhotonNetwork.CurrentRoom.SetCustomProperties(new Hashtable { { RoomKey, packed } })) return false;
        pending = true;
        pendingUntil = Time.unscaledTime + 2f;
        return true;
    }

    private static bool TryDecode(object raw, out DoorState result)
    {
        result = default(DoorState);
        if (!(raw is object[] p) || p.Length != 6 || !(p[0] is bool open) || !(p[1] is bool lockedValue) || !(p[2] is int start) || !(p[3] is float duration) || !(p[4] is float wait) || !(p[5] is float delay)) return false;
        if (float.IsNaN(duration) || float.IsInfinity(duration) || duration < 0 || float.IsNaN(wait) || float.IsInfinity(wait) || wait < 0 || float.IsNaN(delay) || float.IsInfinity(delay)) return false;
        result = new DoorState { Open = open, Locked = lockedValue, Start = start, Duration = duration, Cooldown = wait, AutoDelay = delay };
        return true;
    }

    private void ApplyState(DoorState next, bool initial)
    {
        bool changed = state.Open != next.Open || state.Start != next.Start || state.Duration != next.Duration;
        bool lockChanged = state.Locked != next.Locked;
        state = next;
        if (initial) completionPending = false;
        else if (changed)
        {
            completionPending = true;
            if (Elapsed < state.Duration) Play(state.Open ? openSound : closeSound, state.Open ? openVolume : closeVolume);
        }
        ApplyPose();
        if (!initial && lockChanged) { if (state.Locked) onLocked?.Invoke(); else onUnlocked?.Invoke(); }
    }

    #endregion

    #region Movement And Feedback

    private bool ValidSetup() => door && door != transform && !transform.IsChildOf(door) && (movementMode == MovementMode.CustomTransform || (openPoint && openPoint != door && !openPoint.IsChildOf(door)));

    private void GetOpenPose(out Vector3 position, out Quaternion rotation)
    {
        position = openPosition;
        rotation = Quaternion.Euler(openRotation);
        if (movementMode != MovementMode.OpenPoint || !openPoint || !door) return;
        Transform parent = door.parent;
        position = parent ? parent.InverseTransformPoint(openPoint.position) : openPoint.position;
        rotation = parent ? Quaternion.Inverse(parent.rotation) * openPoint.rotation : openPoint.rotation;
    }

    private void ApplyPose()
    {
        if (!door) return;
        float t = state.Duration > 0 ? Mathf.Clamp01(Elapsed / state.Duration) : 1f;
        float eased = t >= 1 ? 1 : t <= 0 ? 0 : movementCurve != null ? Mathf.Clamp01(movementCurve.Evaluate(t)) : Mathf.SmoothStep(0, 1, t);
        float blend = state.Open ? eased : 1f - eased;
        door.localPosition = Vector3.Lerp(closedPosition, openedPosition, blend);
        door.localRotation = Quaternion.Slerp(closedRotation, openedRotation, blend);
    }

    private void ShowMaterial(bool ready)
    {
        Material next = ready ? greenMaterial : redMaterial;
        if (!buttonRenderer || !next || next == displayedMaterial) return;
        Material[] slots = buttonRenderer.sharedMaterials;
        if (materialIndex < 0 || materialIndex >= slots.Length) return;
        slots[materialIndex] = next;
        buttonRenderer.sharedMaterials = slots;
        displayedMaterial = next;
    }

    private void Deny()
    {
        if (Time.unscaledTime < deniedUntil) return;
        deniedUntil = Time.unscaledTime + Mathf.Max(0, deniedFlashDuration);
        Play(deniedSound, deniedVolume);
        onAccessDenied?.Invoke();
    }

    private void Play(AudioClip clip, float volume)
    {
        if (audioSource && clip) audioSource.PlayOneShot(clip, volume);
    }

    #endregion

#if UNITY_EDITOR
    #region Editor Tools

    internal bool EditorValid => ValidSetup();
    internal bool EditorPreview => editorPreviewOpen;
    internal bool EditorRoomReady => roomReady;
    internal Transform EditorDoor => door;

    [ContextMenu("Capture Open Transform")]
    internal void EditorCaptureOpen()
    {
        if (!door || Application.isPlaying) return;
        Undo.RecordObject(this, "Capture Mokra Open Pose");
        openPosition = door.localPosition;
        openRotation = door.localEulerAngles;
        movementMode = MovementMode.CustomTransform;
        SaveEditorObject(this);
    }

    internal void EditorTestDoor(bool open)
    {
        if (Application.isPlaying)
        {
            if (!Networked || (roomReady && PhotonNetwork.IsMasterClient)) AcceptRequest(open ? 1 : 0, 0, true);
            return;
        }
        if (!door || EditorUtility.IsPersistent(door) || (open && !ValidSetup())) return;
        Undo.RecordObjects(new UnityEngine.Object[] { this, door }, "Preview Mokra Door");
        if (open)
        {
            if (!editorPreviewOpen) { previewClosedPosition = door.localPosition; previewClosedRotation = door.localRotation; }
            editorPreviewOpen = true;
            GetOpenPose(out Vector3 p, out Quaternion r);
            door.localPosition = p; door.localRotation = r;
        }
        else if (editorPreviewOpen)
        {
            door.localPosition = previewClosedPosition; door.localRotation = previewClosedRotation;
            editorPreviewOpen = false;
        }
        SaveEditorObject(this); SaveEditorObject(door); SceneView.RepaintAll();
    }

    internal void EditorAutoSetup()
    {
        if (Application.isPlaying || EditorUtility.IsPersistent(this) || componentMode != ComponentMode.Door) return;
        Undo.RecordObject(this, "Auto Setup Mokra Door");
        if (!door)
        {
            Transform candidate = transform.parent ? transform.parent.Find("Door") : transform.Find("Door");
            if (candidate && candidate != transform && !transform.IsChildOf(candidate)) door = candidate;
        }
        if (!buttonRenderer) buttonRenderer = GetComponent<Renderer>();
        if (!buttonRenderer) buttonRenderer = GetComponentInChildren<Renderer>(true);
        bool hasTrigger = false;
        foreach (Collider existing in GetComponents<Collider>())
            if (existing.isTrigger) hasTrigger = true;
        if (!hasTrigger)
        {
            BoxCollider c = Undo.AddComponent<BoxCollider>(gameObject);
            c.isTrigger = true;
        }
        if (!GetComponentInParent<Rigidbody>())
        {
            Rigidbody rb = Undo.AddComponent<Rigidbody>(gameObject);
            rb.isKinematic = true; rb.useGravity = false;
        }
        if (!audioSource)
        {
            audioSource = GetComponent<AudioSource>();
            if (!audioSource) audioSource = Undo.AddComponent<AudioSource>(gameObject);
            Undo.RecordObject(audioSource, "Configure Mokra Audio");
            audioSource.playOnAwake = false; audioSource.spatialBlend = 1;
            SaveEditorObject(audioSource);
        }
        if (synchronizeWithPhoton)
        {
            PhotonView pv = GetComponent<PhotonView>();
            if (!pv) pv = Undo.AddComponent<PhotonView>(gameObject);
            if (pv.ObservedComponents != null && pv.ObservedComponents.Contains(this))
            {
                Undo.RecordObject(pv, "Remove Legacy Door Observation");
                pv.ObservedComponents.Remove(this);
                SaveEditorObject(pv);
            }
        }
        SaveEditorObject(this);
    }

    internal void EditorCreateOpenPoint()
    {
        if (!door || openPoint || Application.isPlaying || EditorUtility.IsPersistent(this)) return;
        Undo.RecordObject(this, "Create Mokra Open Point");
        GameObject point = new GameObject(door.name + " Open Point");
        Undo.RegisterCreatedObjectUndo(point, "Create Mokra Open Point");
        Undo.SetTransformParent(point.transform, door.parent, "Parent Open Point");
        point.transform.localPosition = door.localPosition + Vector3.up * 1.5f;
        point.transform.localRotation = door.localRotation;
        openPoint = point.transform;
        movementMode = MovementMode.OpenPoint;
        SaveEditorObject(this);
    }

    private static void SaveEditorObject(UnityEngine.Object obj)
    {
        if (!obj) return;
        EditorUtility.SetDirty(obj);
        PrefabUtility.RecordPrefabInstancePropertyModifications(obj);
    }

    #endregion
#endif
}

#if UNITY_EDITOR
[CustomEditor(typeof(MokraDoor))]
public class MokraDoorEditor : Editor
{
    #region Inspector

    private bool movement = true, access = true, visuals = true, audio, events, tools = true;
    private static readonly Color Accent = new Color(0.27f, 0.82f, 0.63f);

    public override void OnInspectorGUI()
    {
        MokraDoor d = (MokraDoor)target;
        serializedObject.Update();
        Banner();
        using (new EditorGUI.DisabledScope(Application.isPlaying)) Field("componentMode");
        if (serializedObject.FindProperty("componentMode").enumValueIndex == 1)
        {
            Field("KeycardLevel");
            EditorGUILayout.HelpBox("Attach to a keycard model with a collider. Higher levels can open minimum-level doors.", MessageType.Info);
            serializedObject.ApplyModifiedProperties();
            return;
        }
        if (Application.isPlaying)
        {
            EditorGUILayout.LabelField("Status", d.IsLocked ? "LOCKED" : d.IsBusy ? "BUSY" : d.IsOpen ? "OPEN" : "CLOSED", EditorStyles.boldLabel);
            if (PhotonNetwork.InRoom && serializedObject.FindProperty("synchronizeWithPhoton").boolValue)
                EditorGUILayout.LabelField("Photon", d.EditorRoomReady ? "Synchronized" : "Waiting for scene view / state");
        }
        using (new EditorGUI.DisabledScope(Application.isPlaying))
        {
            movement = Section("01  Movement", movement);
            if (movement)
            {
                Fields("door", "movementMode");
                if (serializedObject.FindProperty("movementMode").enumValueIndex == 0) Field("openPoint");
                else Fields("openPosition", "openRotation");
                Fields("moveDuration", "closeMoveDuration", "movementCurve", "cooldown", "startsOpen", "openOnly", "autoClose");
                if (serializedObject.FindProperty("autoClose").boolValue) Field("autoCloseDelay");
            }
            access = Section("02  Access & networking", access);
            if (access)
            {
                Fields("accessMode", "locked", "handTag", "synchronizeWithPhoton", "requireOwnershipToTrigger");
                if (serializedObject.FindProperty("accessMode").enumValueIndex != 0) Fields("requiredKeycardLevel", "allowButtonUseWhenKeycardEnabled");
            }
            visuals = Section("03  Scanner visuals", visuals);
            if (visuals) Fields("buttonRenderer", "materialIndex", "greenMaterial", "redMaterial", "deniedFlashDuration");
            audio = Section("04  Audio", audio);
            if (audio) Fields("audioSource", "openSound", "openVolume", "closeSound", "closeVolume", "deniedSound", "deniedVolume");
            events = Section("05  Events", events);
            if (events) Fields("onOpened", "onClosed", "onAccessDenied", "onLocked", "onUnlocked");
        }
        serializedObject.ApplyModifiedProperties();
        tools = Section("06  Setup & testing", tools);
        if (tools) Tools(d);
        if (!d.EditorValid) EditorGUILayout.HelpBox("Assign a moving door separate from the scanner and a valid open pose.", MessageType.Warning);
        PhotonView pv = d.GetComponent<PhotonView>();
        if (serializedObject.FindProperty("synchronizeWithPhoton").boolValue && (!pv || !pv.IsSceneView || pv.ViewID == 0))
            EditorGUILayout.HelpBox("Photon requires a scene PhotonView with a valid scene ViewID. Run Auto Setup, then save the scene and verify the ID.", MessageType.Warning);
        if (Application.isPlaying) Repaint();
    }

    private void Tools(MokraDoor d)
    {
        if (d.EditorPreview) EditorGUILayout.HelpBox("Open preview active. Test Close restores the saved closed pose. Play Mode also restores it.", MessageType.Info);
        using (new EditorGUI.DisabledScope(Application.isPlaying))
        {
            if (GUILayout.Button("Auto Setup Missing Components", GUILayout.Height(28))) d.EditorAutoSetup();
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Capture Open Pose")) d.EditorCaptureOpen();
            if (GUILayout.Button("Create Open Point")) d.EditorCreateOpenPoint();
            EditorGUILayout.EndHorizontal();
        }
        bool network = Application.isPlaying && PhotonNetwork.InRoom && serializedObject.FindProperty("synchronizeWithPhoton").boolValue;
        using (new EditorGUI.DisabledScope(!d.EditorDoor || (Application.isPlaying && (d.IsBusy || (network && (!PhotonNetwork.IsMasterClient || !d.EditorRoomReady))))))
        {
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Test Open", GUILayout.Height(27))) d.EditorTestDoor(true);
            if (GUILayout.Button("Test Close", GUILayout.Height(27))) d.EditorTestDoor(false);
            EditorGUILayout.EndHorizontal();
            if (Application.isPlaying && GUILayout.Button(d.IsLocked ? "Unlock" : "Lock")) d.SetLocked(!d.IsLocked);
        }
    }

    #endregion

    #region Styling

    private void Banner()
    {
        Rect r = GUILayoutUtility.GetRect(0, 80, GUILayout.ExpandWidth(true));
        EditorGUI.DrawRect(r, new Color(0.075f, 0.095f, 0.105f));
        EditorGUI.DrawRect(new Rect(r.x, r.y, 4, r.height), Accent);
        Rect icon = new Rect(r.x + 15, r.y + 19, 29, 42);
        EditorGUI.DrawRect(icon, Accent);
        EditorGUI.DrawRect(new Rect(icon.x + 4, icon.y + 4, 21, 34), new Color(0.12f, 0.17f, 0.17f));
        EditorGUI.DrawRect(new Rect(icon.x + 18, icon.y + 20, 4, 4), Accent);
        GUIStyle title = new GUIStyle(EditorStyles.boldLabel) { fontSize = 25, alignment = TextAnchor.MiddleLeft };
        title.normal.textColor = Color.white;
        GUIStyle sub = new GUIStyle(EditorStyles.miniLabel) { fontSize = 10 };
        sub.normal.textColor = Accent;
        GUI.Label(new Rect(r.x + 55, r.y + 12, r.width - 60, 36), "Mokra Door", title);
        GUI.Label(new Rect(r.x + 56, r.y + 47, r.width - 60, 19), "V4  /  NETWORKED ACCESS SYSTEM", sub);
    }

    private bool Section(string label, bool expanded)
    {
        EditorGUILayout.Space(5);
        return EditorGUILayout.Foldout(expanded, label, true, EditorStyles.foldoutHeader);
    }

    private void Field(string name)
    {
        SerializedProperty p = serializedObject.FindProperty(name);
        if (p != null) EditorGUILayout.PropertyField(p, true);
    }

    private void Fields(params string[] names)
    {
        foreach (string name in names) Field(name);
    }

    #endregion
}
#endif
