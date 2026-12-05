using UnityEditor;
using UnityEngine;
using Prism.Locomotion.AYLYN;

namespace Mokra {
    [CustomEditor(typeof(MokraXRTracking))]
    sealed class MokraXRTrackingInspector : Editor {
        public override void OnInspectorGUI() {
            DrawDefaultInspector();
            var tracking = (MokraXRTracking)target;
            EditorGUILayout.HelpBox(Application.isPlaying ? tracking.Status + "\nHead: " + tracking.HeadTracked + "  Left: " + tracking.LeftTracked + "  Right: " + tracking.RightTracked : "Owns all three raw XR poses and floor/device origin. The selected locomotion solver owns contact followers; avatar IK and Photon consume those resolved poses.", MessageType.Info);
            if (GUILayout.Button("Assign references from local locomotion")) { Undo.RecordObject(tracking, "Assign XR references"); tracking.AssignReferences(); EditorUtility.SetDirty(tracking); }
        }
    }
    [CustomEditor(typeof(AYLYN))]
    sealed class MokraAylynInspector : Editor {
        public override void OnInspectorGUI() {
            DrawDefaultInspector();
            var solver = (AYLYN)target;
            if (!solver.headCollider || !solver.bodyCollider || !solver.leftHandTransform || !solver.rightHandTransform || !solver.leftHandFollower || !solver.rightHandFollower)
                EditorGUILayout.HelpBox("Missing required references. Run Mokra > Locomotion > Repair and Validate.", MessageType.Error);
            if (solver.bodyCollider && (solver.locomotionEnabledLayers.value & (1 << solver.bodyCollider.gameObject.layer)) != 0)
                EditorGUILayout.HelpBox("Collision mask includes this player's body layer; exclude it to prevent self collisions.", MessageType.Error);
            EditorGUILayout.HelpBox("Friction: 1 grips, 0 slides. Add MokraHitSurface to a collider or surface parent for material sound/friction overrides. Movement and launch limits are metres per second; momentum uses a duration window.", MessageType.Info);
        }
    }
}
