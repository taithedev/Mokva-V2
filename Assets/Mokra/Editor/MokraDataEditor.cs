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
            Check(Regex.IsMatch(data.currencyCode ?? "", "^[A-Z0-9]{2}$"), "Legacy currency code");
            if (data.useCloudScript) EditorGUILayout.HelpBox("Legacy CloudScript v5 is authoritative. Client operations use ExecuteCloudScript and the existing authenticated PlayFab session.", MessageType.Info);
            EditorGUILayout.HelpBox("Legacy Economy only. Catalog version blank uses the default catalog. PlayFab Evaluation Mode restricts Legacy APIs and classic CloudScript.", MessageType.Info);
            EditorGUILayout.HelpBox(data.photonAuthentication == MokraPhotonAuthentication.PlayFabCustom ? "Custom Auth: both Photon apps must have PlayFab authentication enabled. Failure never falls back." : "Explicit permitted mode: Photon identities are unverified. PlayFab account permissions do not prove a Photon peer identity.", MessageType.Warning);
            EditorGUILayout.HelpBox("Restart Play Mode after changing service settings. Validation checks ID format, not remote credentials.", MessageType.Info);
        }

        static void Check(bool valid, string field) =>
            EditorGUILayout.HelpBox(field + (valid ? ": configured" : ": missing or invalid"), valid ? MessageType.Info : MessageType.Error);
    }
}
