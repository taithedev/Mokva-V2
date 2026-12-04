using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Mokra {
    public sealed class MokraMonsterDestinationWindow : EditorWindow {
        MokraMonsterGame game;
        Transform point,monster;
        string id="map_01",title="MAP 01";
        [MenuItem("Mokra/Become the Monster/Choose Map Teleport Point")]
        static void Open(){var window=GetWindow<MokraMonsterDestinationWindow>("Map teleport point");window.minSize=new Vector2(420,290);window.game=UnityEngine.Object.FindObjectOfType<MokraMonsterGame>();window.point=Selection.activeTransform;}
        void OnGUI(){
            EditorGUILayout.LabelField("Choose the arrival point for a map",EditorStyles.boldLabel);
            game=(MokraMonsterGame)EditorGUILayout.ObjectField("Lobby controller",game,typeof(MokraMonsterGame),true);
            id=EditorGUILayout.TextField("Map ID",id);title=EditorGUILayout.TextField("Voting card title",title);
            point=(Transform)EditorGUILayout.ObjectField("Player teleport point",point,typeof(Transform),true);
            monster=(Transform)EditorGUILayout.ObjectField("Monster point (optional)",monster,typeof(Transform),true);
            EditorGUILayout.HelpBox("Place an empty object on a safe floor in your actual map and select it here. Its position and rotation are used exactly. The map is not copied or moved. Keep map geometry and its points loaded in the scene.",MessageType.Info);
            bool valid=game&&game.catalog&&point&&point.gameObject.scene.IsValid()&&System.Text.RegularExpressions.Regex.IsMatch(id??"","^[A-Za-z0-9_-]{1,48}$")&&(!game.lobbyGeometry||!game.lobbyGeometry.bounds.Contains(point.position+Vector3.up*.1f));
            if(point&&game&&game.lobbyGeometry&&game.lobbyGeometry.bounds.Contains(point.position+Vector3.up*.1f))EditorGUILayout.HelpBox("Choose a point in a gameplay map outside the lobby.",MessageType.Warning);
            using(new EditorGUI.DisabledScope(!valid))if(GUILayout.Button("SAVE MAP DESTINATION",GUILayout.Height(36))){
                Undo.RecordObject(game,"Choose map teleport point");Undo.RecordObject(game.catalog,"Name map voting card");
                var card=game.catalog.Find(id);if(card==null){card=new MokraMonsterCatalog.Map{id=id};game.catalog.maps=game.catalog.maps.Concat(new[]{card}).ToArray();}
                card.title=title;card.enabled=true;card.prefab=null;
                var entry=game.mapDestinations.FirstOrDefault(item=>item!=null&&item.mapId==id);
                if(entry==null){entry=new MokraMonsterDestination{mapId=id};game.mapDestinations=game.mapDestinations.Concat(new[]{entry}).ToArray();}
                entry.playerTeleportPoint=point;entry.monsterTeleportPoint=monster;
                EditorUtility.SetDirty(game);EditorUtility.SetDirty(game.catalog);if(PrefabUtility.IsPartOfPrefabInstance(game))PrefabUtility.RecordPrefabInstancePropertyModifications(game);
                EditorSceneManager.MarkSceneDirty(game.gameObject.scene);AssetDatabase.SaveAssets();
                foreach(var board in UnityEngine.Object.FindObjectsOfType<MokraMonsterBoard>())board.RenderPreview();
                Selection.activeGameObject=game.gameObject;
            }
        }
    }
}
