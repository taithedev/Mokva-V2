using System;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace Mokra {
    [CustomEditor(typeof(MokraData))]
    public sealed class MokraDataEditor : Editor {
        [MenuItem("Mokra/MokraData")]
        static void Open() {
            Selection.activeObject = MokraData.Current;
            EditorGUIUtility.PingObject(Selection.activeObject);
        }

        public override void OnInspectorGUI() {
            EditorGUILayout.HelpBox("Single source for all Mokra services. Only public client IDs belong here, never secret keys.", MessageType.Info);
            DrawDefaultInspector();
            var data = (MokraData)target;
            Check(Regex.IsMatch(data.playFabTitleId ?? "", "^[A-Fa-f0-9]{1,32}$"), "PlayFab Title ID");
            Check(Guid.TryParse(data.photonRealtimeId, out var realtime) && realtime != Guid.Empty, "Photon PUN App ID");
            Check(Guid.TryParse(data.photonVoiceId, out var voice) && voice != Guid.Empty, "Photon Voice App ID");
            Check(Regex.IsMatch(data.currencyCode ?? "", "^[A-Z0-9]{2}$"), "Primary legacy currency code");
            Check(Regex.IsMatch(data.secondaryCurrencyCode ?? "", "^[A-Z0-9]{2}$"), "Secondary legacy currency code");
            if (data.useCloudScript) EditorGUILayout.HelpBox("Deploy CloudScript/MokraCloudScript.js as a live revision. Missing handlers fall back to the direct client API.", MessageType.Info);
            EditorGUILayout.HelpBox("Legacy Economy only. Catalog version blank uses the default catalog. Titles created from November 1, 2026 onward cannot call Legacy Economy APIs.", MessageType.Info);
            EditorGUILayout.HelpBox("Restart Play Mode after changing service settings. Validation checks ID format, not remote credentials.", MessageType.Info);
        }

        static void Check(bool valid, string field) =>
            EditorGUILayout.HelpBox(field + (valid ? ": configured" : ": missing or invalid"), valid ? MessageType.Info : MessageType.Error);
    }
}
