using System.IO;
using UnityEditor;
using UnityEngine;
namespace Mokra {
    public static class MokraShaderLibraryTools {
        const string Source="Assets/Mokra/Shaders/Library";
        const string Destination="Assets/Mokra/Generated/ShaderMaterials";
        [MenuItem("Mokra/Shaders/Generate Materials")]
        public static void Generate(){
            Directory.CreateDirectory(Destination);AssetDatabase.Refresh();
            int created=0;
            foreach(string guid in AssetDatabase.FindAssets("t:Shader",new[]{Source})){
                string path=AssetDatabase.GUIDToAssetPath(guid);
                var shader=AssetDatabase.LoadAssetAtPath<Shader>(path);if(!shader)continue;
                string group=Path.GetFileName(Path.GetDirectoryName(path));
                string dir=Destination+"/"+group;Directory.CreateDirectory(dir);AssetDatabase.Refresh();
                string materialPath=dir+"/"+Path.GetFileNameWithoutExtension(path)+".mat";
                if(AssetDatabase.LoadAssetAtPath<Material>(materialPath))continue;
                AssetDatabase.CreateAsset(new Material(shader),materialPath);created++;
            }
            AssetDatabase.SaveAssets();Debug.Log("Mokra: created "+created+" shader materials. Existing materials preserved.");
        }
        [MenuItem("Mokra/Shaders/Audit Library")]
        public static void Audit(){
            int count=0,errors=0;
            foreach(string guid in AssetDatabase.FindAssets("t:Shader",new[]{Source})){
                string path=AssetDatabase.GUIDToAssetPath(guid);var shader=AssetDatabase.LoadAssetAtPath<Shader>(path);count++;
                if(!shader||ShaderUtil.ShaderHasError(shader)){errors++;Debug.LogError("Mokra shader import error: "+path);}
            }
            Debug.Log("Mokra shader audit: "+count+" assets, "+errors+" reported import errors. Audit does not compile every platform variant.");
        }
    }
}
