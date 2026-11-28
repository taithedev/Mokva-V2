using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace Mokra {
    public static class MokraSceneAudit {
        [MenuItem("Mokra/Tools/Audit Current Scene")]
        static void Audit(){
            int warnings=0;
            foreach(var p in Object.FindObjectsOfType<MokraPlayer>())if(!p.head||!p.leftHand||!p.rightHand){Debug.LogWarning("Missing tracked transforms",p);warnings++;}
            foreach(var ai in Object.FindObjectsOfType<MonsterBrain>()){
                if(!ai.target||!ai.round||ai.patrol==null||ai.patrol.Length==0){Debug.LogWarning("AI missing references",ai);warnings++;}
                if(!NavMesh.SamplePosition(ai.transform.position,out _,2,NavMesh.AllAreas)){Debug.LogWarning("No nearby baked NavMesh",ai);warnings++;}
            }
            foreach(var round in Object.FindObjectsOfType<MokraRound>())if(!round.player||!round.monster||round.scrapPrefabs==null||round.scrapPrefabs.Length==0||round.spawnPoints==null||round.spawnPoints.Length==0){Debug.LogWarning("Round missing references",round);warnings++;}
            foreach(var lamp in Object.FindObjectsOfType<Light>())if(lamp.type!=LightType.Directional&&lamp.shadows!=LightShadows.None){Debug.LogWarning("Realtime shadows can be expensive in VR",lamp);warnings++;}
            if(!Object.FindObjectOfType<MokraRound>()){Debug.LogWarning("No MokraRound in scene");warnings++;}
            Debug.Log("Mokra scene audit: "+warnings+" warnings.");
        }
        [MenuItem("Mokra/Tools/Auto Setup Selected Scrap")]
        static void Scrap(){
            foreach(var go in Selection.gameObjects){
                if(EditorUtility.IsPersistent(go))continue;
                if(!go.GetComponentInChildren<Collider>())Undo.AddComponent<BoxCollider>(go);
                if(!go.GetComponent<Rigidbody>())Undo.AddComponent<Rigidbody>(go);
                if(!go.GetComponent<ScrapItem>())Undo.AddComponent<ScrapItem>(go);
                EditorSceneManager.MarkSceneDirty(go.scene);
            }
        }
        [MenuItem("Mokra/Tools/Bake NavMesh")]
        static void Bake(){UnityEditor.AI.NavMeshBuilder.BuildNavMesh();EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());}
    }
}