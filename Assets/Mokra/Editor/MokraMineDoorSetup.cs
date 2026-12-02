using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class MokraMineDoorSetup
{
    const string Request = "Temp/MokraMineDoorRequest";
    static MokraMineDoorSetup() { EditorApplication.update += Tick; }
    static void Tick()
    {
        if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        File.Delete(Request);
        try { Setup(); }
        catch (Exception e) { File.WriteAllText("Logs/MokraMineDoorSetup.txt", e.ToString()); Debug.LogException(e); }
    }
    [MenuItem("Mokra/Tools/Set Up Mine Door Button")]
    public static void Setup()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play mode first.");
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();
        var root = all.Single(t => t.name == "Minecavesdoor");
        var panel = root.Find("Door");
        var button = all.Single(t => t.name == "bUTTON");
        var script = AssetDatabase.LoadAssetAtPath<MonoScript>("Assets/Mokra/Scripts/MokraV2door.cs");
        var type = script.GetClass();
        if (type == null) throw new InvalidOperationException("Door script class cannot be loaded.");
        var controller = button.GetComponent(type); if (!controller) controller = Undo.AddComponent(button.gameObject, type);
        var renderer = panel.GetComponent<Renderer>();
        var bounds = renderer.bounds;
        var destination = panel.position + Vector3.up * (bounds.size.y + .15f);
        Undo.RecordObject(controller, "Wire Mine Door Button");
        var data = new SerializedObject(controller);
        data.FindProperty("door").objectReferenceValue = panel;
        data.FindProperty("movementMode").enumValueIndex = 1;
        data.FindProperty("openPosition").vector3Value = panel.parent.InverseTransformPoint(destination);
        data.FindProperty("openRotation").vector3Value = panel.localEulerAngles;
        data.FindProperty("accessMode").enumValueIndex = 0;
        data.FindProperty("locked").boolValue = false;
        data.FindProperty("handTag").stringValue = "HandTag";
        data.FindProperty("moveDuration").floatValue = 1.5f;
        data.FindProperty("cooldown").floatValue = .35f;
        data.FindProperty("autoClose").boolValue = false;
        data.ApplyModifiedProperties();
        var trigger = button.GetComponent<BoxCollider>(); if (!trigger) trigger = Undo.AddComponent<BoxCollider>(button.gameObject);
        Undo.RecordObject(trigger, "Set Button Trigger"); trigger.isTrigger = true;
        var body = button.GetComponent<Rigidbody>(); if (!body) body = Undo.AddComponent<Rigidbody>(button.gameObject);
        Undo.RecordObject(body, "Set Button Physics"); body.isKinematic = true; body.useGravity = false;
        foreach (var child in panel.GetComponentsInChildren<Transform>(true))
        {
            Undo.RecordObject(child.gameObject, "Make Door Movable");
            GameObjectUtility.SetStaticEditorFlags(child.gameObject, 0);
        }
        var mesh = panel.GetComponent<MeshFilter>();
        if (!panel.GetComponent<Collider>() && mesh && mesh.sharedMesh)
        {
            var collider = Undo.AddComponent<MeshCollider>(panel.gameObject);
            collider.sharedMesh = mesh.sharedMesh;
        }
        PrefabUtility.RecordPrefabInstancePropertyModifications(controller);
        PrefabUtility.RecordPrefabInstancePropertyModifications(trigger);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        File.WriteAllText("Logs/MokraMineDoorSetup.txt", "PASS\nScene: " + scene.path + "\nController: " + type.FullName + "\nButton: " + button.position + "\nClosed: " + panel.position + "\nOpen: " + destination + "\nPanel bounds: " + bounds + "\nTrigger with kinematic Rigidbody; hand tag HandTag; toggle open/close.\n");
        Selection.activeGameObject = button.gameObject;
        Debug.Log("Mine door button configured.", controller);
    }
}

