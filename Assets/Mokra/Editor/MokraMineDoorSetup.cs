using System;
using System.IO;
using System.Linq;
using Photon.Pun;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class MokraMineDoorSetup
{
    const string ScenePath = "Assets/Mokra/Maps/MainUPDATED.unity";
    const string Request = "Temp/MokraMineDoorRequest";
    const string Report = "Logs/MokraMineDoorSetup.txt";
    const string FingerTag = "FC";

    static MokraMineDoorSetup() => EditorApplication.update += Tick;

    static void Tick()
    {
        if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        File.Delete(Request);
        try { Setup(); }
        catch (Exception error) { File.WriteAllText(Report, error.ToString()); Debug.LogException(error); }
    }

    [MenuItem("Mokra/Tools/Set Up Mine Door Button")]
    public static void Setup()
    {
        var scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath || EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Open MainUPDATED in Edit mode before setting up its mine door.");

        var objects = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<Transform>(true)).ToArray();
        var root = objects.Single(t => t.name == "Minecavesdoor");
        var panel = root.Find("Door");
        var renderer = panel ? panel.GetComponent<Renderer>() : null;
        var panelCollider = panel ? panel.GetComponent<MeshCollider>() : null;
        if (!renderer || !panelCollider || !panelCollider.sharedMesh)
            throw new InvalidOperationException("The mine door must have its moving panel, renderer, and mesh collider.");

        var door = root.GetComponent<MokraDoor>();
        var view = root.GetComponent<PhotonView>();
        if (!door || !view || view.sceneViewId <= 0 ||
            objects.Select(t => t.GetComponent<PhotonView>()).Count(candidate => candidate && candidate.sceneViewId == view.sceneViewId) != 1)
            throw new InvalidOperationException("The mine door must have its Mokra Door component and a unique scene PhotonView ID.");

        var button = objects.Where(t => Vector3.Distance(t.position, renderer.bounds.center) < 3f)
            .Where(t => string.Equals(t.name, "button", StringComparison.OrdinalIgnoreCase))
            .Single(t => t.GetComponent<BoxCollider>());
        var control = button.GetComponent<MokraDoor>();
        var playerLayer = LayerMask.NameToLayer("Mokra Player");
        if (!control || playerLayer < 0 || Physics.GetIgnoreLayerCollision(button.gameObject.layer, playerLayer) ||
            !objects.Any(t => t.CompareTag(FingerTag) && t.gameObject.layer == playerLayer && t.GetComponent<Collider>()))
            throw new InvalidOperationException("The mine door button must have its Mokra Door component and a colliding FC fingertip layer.");

        // The imported panel is rotated and scaled. Convert a world-space lift to its parent space.
        var bounds = renderer.bounds;
        var lift = Vector3.up * (bounds.size.y + .15f);
        var offset = panel.parent.InverseTransformVector(lift);
        var undoGroup = StartUndoGroup();
        try
        {
            var sensor = root.GetComponent<BoxCollider>();
            if (!sensor) sensor = Undo.AddComponent<BoxCollider>(root.gameObject);
            Undo.RecordObject(sensor, "Set mine doorway sensor");
            sensor.isTrigger = true;
            sensor.enabled = true;
            sensor.center = root.InverseTransformPoint(bounds.center);
            sensor.size = Abs(root.InverseTransformVector(Vector3.right * (bounds.size.x + .35f))) +
                Abs(root.InverseTransformVector(Vector3.up * bounds.size.y)) +
                Abs(root.InverseTransformVector(Vector3.forward * bounds.size.z));

            var source = root.GetComponent<AudioSource>();
            if (!source) source = Undo.AddComponent<AudioSource>(root.gameObject);
            Undo.RecordObject(source, "Set mine door audio");
            source.playOnAwake = false;
            source.spatialBlend = 1;
            source.maxDistance = 12;

            var data = new SerializedObject(door);
            data.FindProperty("componentRole").enumValueIndex = (int)MokraDoor.ComponentRole.Door;
            data.FindProperty("movingPart").objectReferenceValue = panel;
            data.FindProperty("motionMode").enumValueIndex = (int)MokraDoor.MotionMode.Slide;
            data.FindProperty("closedLocalPosition").vector3Value = panel.localPosition;
            data.FindProperty("closedLocalEuler").vector3Value = panel.localEulerAngles;
            data.FindProperty("openOffset").vector3Value = offset;
            data.FindProperty("startOpen").boolValue = false;
            data.FindProperty("autoClose").boolValue = true;
            data.FindProperty("locked").boolValue = false;
            data.FindProperty("obstructionSensor").objectReferenceValue = sensor;
            data.FindProperty("obstructionLayers").intValue = 1 << playerLayer;
            data.FindProperty("accessMode").enumValueIndex = (int)MokraDoor.AccessMode.Everyone;
            data.FindProperty("doorId").stringValue = "mine_caves";
            data.FindProperty("allowOfflinePublicDoors").boolValue = true;
            data.FindProperty("audioSource").objectReferenceValue = source;
            SetDefaultClip(data, "openingSound", "Mechanical 2");
            SetDefaultClip(data, "closingSound", "Mechanical 1");
            data.ApplyModifiedProperties();

            var buttonData = new SerializedObject(control);
            buttonData.FindProperty("componentRole").enumValueIndex = (int)MokraDoor.ComponentRole.Button;
            buttonData.FindProperty("door").objectReferenceValue = door;
            buttonData.FindProperty("action").enumValueIndex = (int)MokraDoor.ActionMode.OpenOnly;
            buttonData.FindProperty("fingerTag").stringValue = FingerTag;
            buttonData.FindProperty("keycardScanner").boolValue = false;
            buttonData.FindProperty("requireLocalPhotonView").boolValue = true;
            buttonData.ApplyModifiedProperties();

            var trigger = button.GetComponent<BoxCollider>();
            Undo.RecordObject(trigger, "Enable mine door button trigger");
            trigger.enabled = true;
            trigger.isTrigger = true;

            var body = button.GetComponent<Rigidbody>();
            if (!body) body = Undo.AddComponent<Rigidbody>(button.gameObject);
            Undo.RecordObject(body, "Set mine door button physics");
            body.isKinematic = true;
            body.useGravity = false;

            Undo.RecordObject(view, "Use mine door RPC state");
            view.Synchronization = ViewSynchronization.Off;
            view.observableSearch = PhotonView.ObservableSearch.Manual;
            view.ObservedComponents?.Clear();

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new IOException("Unity could not save the mine door setup.");

            Undo.CollapseUndoOperations(undoGroup);
            Selection.activeGameObject = button.gameObject;
            File.WriteAllText(Report, $"PASS {scene.path}\nButton: {button.name} ({FingerTag})\nPhoton scene View ID: {view.sceneViewId}\nClosed: {panel.position:F3}\nOpen: {(panel.position + lift):F3}\nWorld travel: {lift.y:F3} m\n");
            Debug.Log("Mine door and button configured.", control);
        }
        catch
        {
            Undo.RevertAllDownToGroup(undoGroup);
            throw;
        }
    }

    static int StartUndoGroup()
    {
        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Set up mine door");
        return Undo.GetCurrentGroup();
    }

    static Vector3 Abs(Vector3 value) => new Vector3(Mathf.Abs(value.x), Mathf.Abs(value.y), Mathf.Abs(value.z));

    static void SetDefaultClip(SerializedObject data, string field, string clip)
    {
        var property = data.FindProperty(field);
        if (!property.objectReferenceValue)
            property.objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/Mokra/Mokra OS/Audio/{clip}.wav");
    }
}

