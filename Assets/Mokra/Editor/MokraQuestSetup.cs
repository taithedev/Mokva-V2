using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.Interactions;
using UnityEngine.XR.OpenXR.Features.MetaQuestSupport;
using static Mokra.MokraWorkshopAssets;

namespace Mokra {
    internal static class MokraQuestSetup {
        internal static void RegisterCurrentQuestDevices(MetaQuestFeature quest) {
            quest.AddTargetDevice("quest3", "Quest 3", true);
            quest.AddTargetDevice("quest3s", "Quest 3S", true);
        }

        internal static void Configure() {
            const string folder = Root + "/Settings";
            const string path = folder + "/XR Management.asset";
            Ensure(folder);
            if (!EditorBuildSettings.TryGetConfigObject<XRGeneralSettingsPerBuildTarget>(XRGeneralSettings.k_SettingsKey, out var general) || !general) {
                general = AssetDatabase.LoadAssetAtPath<XRGeneralSettingsPerBuildTarget>(path);
                if (!general) {
                    general = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                    AssetDatabase.CreateAsset(general,path);
                }
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, general, true);
            }

            foreach (var target in new[] { BuildTargetGroup.Standalone, BuildTargetGroup.Android }) {
                if (!general.HasSettingsForBuildTarget(target)) general.CreateDefaultSettingsForBuildTarget(target);
                if (!general.HasManagerSettingsForBuildTarget(target)) general.CreateDefaultManagerSettingsForBuildTarget(target);
                var manager = general.ManagerSettingsForBuildTarget(target);
                if (!XRPackageMetadataStore.IsLoaderAssigned(typeof(OpenXRLoader).FullName,target) &&
                    !XRPackageMetadataStore.AssignLoader(manager,typeof(OpenXRLoader).FullName,target))
                    throw new System.InvalidOperationException("Unable to assign OpenXR for " + target);
                var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(target);
                if (!settings) throw new System.InvalidOperationException("OpenXR feature settings missing for " + target);
                settings.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
                var touch = settings.GetFeature<OculusTouchControllerProfile>();
                if (touch) { touch.enabled = true; EditorUtility.SetDirty(touch); }
                if (target == BuildTargetGroup.Standalone) {
                    var index = settings.GetFeature<ValveIndexControllerProfile>();
                    if (index) { index.enabled = true; EditorUtility.SetDirty(index); }
                } else {
                    var quest = settings.GetFeature<MetaQuestFeature>();
                    if (quest) {
                        quest.enabled = true;
                        RegisterCurrentQuestDevices(quest);
                        EditorUtility.SetDirty(quest);
                    }
                }
                EditorUtility.SetDirty(manager);
                EditorUtility.SetDirty(settings);
            }

            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            if ((int)PlayerSettings.Android.minSdkVersion < 29) PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android,false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android,new[] { GraphicsDeviceType.Vulkan });
            EditorUtility.SetDirty(general);
            AssetDatabase.SaveAssets();
        }
    }
    internal sealed class MokraQuestBuildDevices : IPreprocessBuildWithReport {
        public int callbackOrder => -100;

        public void OnPreprocessBuild(BuildReport report) {
            if (report.summary.platform != BuildTarget.Android) return;
            var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
            var feature = settings ? settings.GetFeature<MetaQuestFeature>() : null;
            if (feature && feature.enabled) MokraQuestSetup.RegisterCurrentQuestDevices(feature);
        }
    }
}
