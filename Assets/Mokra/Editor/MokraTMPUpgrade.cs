using System.Linq;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
namespace Mokra {
    public static class MokraTMPUpgrade {
        #region Font And Keyboard Installation
        public static void Install(){
            const string path="Assets/Mokra/Resources/MokraTerminalTMP.asset";
            var font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if(!font){font=TMP_FontAsset.CreateFontAsset(Resources.Load<Font>("MokraTerminalTypeface"),48,4,GlyphRenderMode.SDFAA,1024,1024,AtlasPopulationMode.Dynamic,true);var material=font.material;var textures=font.atlasTextures;font.name="Mokra Terminal TMP";AssetDatabase.CreateAsset(font,path);if(material){AssetDatabase.AddObjectToAsset(material,font);font.material=material;}foreach(var texture in textures)if(texture)AssetDatabase.AddObjectToAsset(texture,font);font.atlasTextures=textures;}
            if(!font.material){var texture=new Texture2D(1024,1024,TextureFormat.Alpha8,false){name="Mokra TMP Atlas"};AssetDatabase.AddObjectToAsset(texture,font);font.atlasTextures=new[]{texture};var material=new Material(Shader.Find("TextMeshPro/Distance Field")){name="Mokra TMP Shared"};material.SetTexture("_MainTex",texture);material.SetFloat("_GradientScale",5);material.SetFloat("_TextureWidth",1024);material.SetFloat("_TextureHeight",1024);AssetDatabase.AddObjectToAsset(material,font);font.material=material;}
            font.TryAddCharacters(string.Concat(Enumerable.Range(32,95).Select(c=>(char)c)));font.fallbackFontAssetTable=new List<TMP_FontAsset>();var fallback=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");if(fallback)font.fallbackFontAssetTable.Add(fallback);EditorUtility.SetDirty(font);EditorUtility.SetDirty(font.material);
            foreach(var keyboard in Object.FindObjectsOfType<MokraTerminalKeyboard>())Upgrade(keyboard,font);
            foreach(string prefab in new[]{"Assets/Mokra/Prefabs/Mokra Local Player.prefab","Assets/Mokra/Mokra OS/Prefabs/Mokra Spawn Screen.prefab"}){var root=PrefabUtility.LoadPrefabContents(prefab);try{foreach(var keyboard in root.GetComponentsInChildren<MokraTerminalKeyboard>(true))Upgrade(keyboard,font);PrefabUtility.SaveAsPrefabAsset(root,prefab);}finally{PrefabUtility.UnloadPrefabContents(root);}}
            EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());EditorSceneManager.SaveOpenScenes();AssetDatabase.SaveAssets();
        }
        static void Upgrade(MokraTerminalKeyboard keyboard,TMP_FontAsset font){
            var screen=keyboard.screen;
            if(screen&&keyboard.transform.parent==screen.transform&&(keyboard.transform.localPosition.sqrMagnitude>.000001f||Quaternion.Angle(keyboard.transform.localRotation,Quaternion.identity)>.01f)){var position=keyboard.transform.position;var rotation=keyboard.transform.rotation;screen.transform.SetPositionAndRotation(position,rotation);keyboard.transform.SetPositionAndRotation(position,rotation);EditorUtility.SetDirty(screen.transform);EditorUtility.SetDirty(keyboard.transform);}
            var keys=keyboard.keys.ToList();
            foreach(string value in new[]{"ESC","TAB","CAPS","SHIFT"})if(!keys.Any(k=>k.value==value)){var source=keys.First(k=>k.value=="HOME").collider;var clone=Object.Instantiate(source.gameObject,source.transform.parent);clone.name="Control "+value;clone.transform.localPosition=new Vector3(value=="TAB"?.94f:-.94f,-.665f,value=="ESC"||value=="TAB"?0:value=="CAPS"?-.54f:-.66f);clone.transform.localScale=new Vector3(.17f,.05f,.1f);var relay=clone.GetComponent<MokraTerminalKey>();relay.keyboard=keyboard;relay.index=keys.Count;keys.Add(new MokraTerminalKeyboard.Key{collider=clone.GetComponent<Collider>(),value=value});}
            for(int i=0;i<keys.Count;i++){var key=keys[i];key.clip=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Mokra/Mokra OS/Audio/Mechanical "+(1+i%3)+".wav");keys[i]=key;}
            string[] rows={"1234567890","QWERTYUIOP","ASDFGHJKL","ZXCVBNM.#-"};
            foreach(var key in keys){var at=key.collider.transform.localPosition;if(key.value.Length==1&&key.value!=" "){for(int row=0;row<rows.Length;row++)if(rows[row].Contains(key.value)){at.z=-.23f-row*.105f;break;}}else if(new[]{"HOME","BACK","ENTER"," "}.Contains(key.value))at.z=-.65f;key.collider.transform.localPosition=at;}
            keyboard.keys=keys.ToArray();
            foreach(var key in keyboard.keys){var legacy=key.collider.GetComponentInChildren<TextMesh>(true);if(legacy)Object.DestroyImmediate(legacy.gameObject);var existing=key.collider.GetComponentInChildren<TextMeshPro>(true);if(existing){existing.font=font;existing.fontSharedMaterial=font.material;existing.text=key.value==" "?"SPACE":key.value;existing.fontSize=key.value.Length>1||key.value==" "?1.4f:2.8f;existing.fontSizeMax=existing.fontSize;existing.color=KeyInk(key.collider);EditorUtility.SetDirty(existing);continue;}var label=new GameObject("TMP key legend");label.layer=key.collider.gameObject.layer;label.transform.SetParent(key.collider.transform,false);label.transform.localPosition=new Vector3(0,.55f,0);label.transform.localRotation=Quaternion.Euler(90,0,0);label.transform.localScale=new Vector3(1/key.collider.transform.localScale.x,1/key.collider.transform.localScale.z,1/key.collider.transform.localScale.y);var text=label.AddComponent<TextMeshPro>();text.font=font;text.fontSharedMaterial=font.material;text.text=key.value==" "?"SPACE":key.value;text.fontSize=key.value.Length>1||key.value==" "?1.4f:2.8f;text.alignment=TextAlignmentOptions.Center;text.rectTransform.sizeDelta=new Vector2(.15f,.06f);text.enableAutoSizing=true;text.fontSizeMin=.1f;text.fontSizeMax=text.fontSize;text.richText=false;text.color=KeyInk(key.collider);}
            EditorUtility.SetDirty(keyboard);
        }
        static Color KeyInk(Collider key){var material=key.GetComponent<Renderer>().sharedMaterial;return material&&material.HasProperty("_BaseColor")&&material.GetColor("_BaseColor").grayscale>.25f?new Color(.055f,.06f,.055f):new Color(.95f,.96f,.92f);}
        #endregion
    }
}
