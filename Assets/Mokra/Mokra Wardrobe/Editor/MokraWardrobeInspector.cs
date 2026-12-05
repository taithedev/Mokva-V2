using UnityEditor;
using UnityEngine;

namespace Mokra {
    [CustomEditor(typeof(MokraWardrobe))]
    public sealed class MokraWardrobeInspector : Editor {
        public override void OnInspectorGUI() {
            DrawDefaultInspector();
            var wardrobe=(MokraWardrobe)target;
            if(!wardrobe.WardrobeOnly)return;
            var catalog=wardrobe.loadout && wardrobe.loadout.catalog ? wardrobe.loadout.catalog :
                (MokraCosmeticCatalog)serializedObject.FindProperty("standaloneCatalog").objectReferenceValue;
            if(!catalog)return;
            var catalogEditor=new SerializedObject(catalog);
            catalogEditor.Update();
            EditorGUILayout.PropertyField(catalogEditor.FindProperty("items"),new GUIContent("Cosmetic Elements"),true);
            catalogEditor.ApplyModifiedProperties();
        }
    }
}
