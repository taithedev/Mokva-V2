using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Mokra {
    public static class MokraLightingProfile {
        const string Folder="Assets/Mokra/Generated";
        const string FastPath=Folder+"/FacilityLighting.lighting";
        const string QualityPath=Folder+"/FacilityLightingQuality.lighting";

        public static void Apply(bool quality=false) {
            if(!AssetDatabase.IsValidFolder(Folder))AssetDatabase.CreateFolder("Assets/Mokra","Generated");
            string path=quality?QualityPath:FastPath;
            var settings=AssetDatabase.LoadAssetAtPath<LightingSettings>(path);
            if(!settings){
                settings=new LightingSettings();
                settings.name=quality?"Facility Lighting Quality":"Facility Lighting";
                AssetDatabase.CreateAsset(settings,path);
            }
            var so=new SerializedObject(settings);
            void Int(string key,int value){var p=so.FindProperty(key);if(p!=null)p.intValue=value;}
            void Float(string key,float value){var p=so.FindProperty(key);if(p!=null)p.floatValue=value;}
            void Bool(string key,bool value){var p=so.FindProperty(key);if(p!=null)p.boolValue=value;}
            Bool("m_EnableBakedLightmaps",true);Bool("m_EnableRealtimeLightmaps",false);
            Int("m_GIWorkflowMode",1);Int("m_BakeBackend",1);
            Int("m_LightmapMaxSize",quality?2048:1024);
            Float("m_BakeResolution",quality?20:15);
            Int("m_Padding",quality?4:2);Int("m_LightmapCompression",1);
            Bool("m_AO",true);Float("m_AOMaxDistance",quality?2:1.5f);
            Float("m_CompAOExponent",quality?1.2f:1);Float("m_CompAOExponentDirect",.3f);
            Float("m_BounceScale",quality?1.2f:1);Float("m_AlbedoBoost",quality?1.1f:1);
            Float("m_IndirectOutputScale",quality?1.3f:1);
            Bool("m_UsingShadowmask",false);Int("m_MixedBakeMode",0);
            Int("m_LightmapsBakeMode",1);
            Int("m_PVRDirectSampleCount",quality?64:16);Int("m_PVRSampleCount",quality?2048:256);
            Int("m_PVREnvironmentSampleCount",quality?512:128);Int("m_PVRBounces",quality?3:2);
            Int("m_PVRFilteringMode",2);
            so.ApplyModifiedPropertiesWithoutUndo();
            settings.lightmapper=LightingSettings.Lightmapper.ProgressiveCPU;
            settings.mixedBakeMode=MixedLightingMode.IndirectOnly;
            Lightmapping.lightingSettings=settings;
            EditorUtility.SetDirty(settings);AssetDatabase.SaveAssets();
        }

        [MenuItem("Mokra/Lighting/Apply Fast Profile")]
        static void Fast(){Apply();EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());}
        [MenuItem("Mokra/Lighting/Apply Quality Profile")]
        static void Quality(){Apply(true);EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());}
        [MenuItem("Mokra/Lighting/Bake Current Map")]
        static void Bake(){
            if(Lightmapping.isRunning)return;
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            Lightmapping.BakeAsync();
        }

        public static void AddProbes() {
            var group=new GameObject("Facility Light Probes").AddComponent<LightProbeGroup>();
            var points=new System.Collections.Generic.List<Vector3>();
            Physics.SyncTransforms();
            for(int x=-88;x<=88;x+=8)for(int z=-MokraAnnexBuilder.HalfDepth+4;z<=MokraAnnexBuilder.HalfDepth-4;z+=8)
                foreach(float y in (MokraAnnexBuilder.TallBayAt(x,z)||Mathf.Abs(x)<12&&z>=12&&z<=36)?new[]{.5f,1.6f,3.1f,5.2f,7.2f}:new[]{.5f,1.6f,3.1f}){
                    var p=new Vector3(x,y,z);
                    if(!Physics.CheckSphere(p,.3f,1,QueryTriggerInteraction.Ignore))points.Add(p);
                }
            group.probePositions=points.ToArray();
        }
    }
}