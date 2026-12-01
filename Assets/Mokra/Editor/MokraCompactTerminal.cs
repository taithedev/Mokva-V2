using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace Mokra {
    public static class MokraCompactTerminal {
        #region Compact Installation
        public static void Install(){
            if(EditorApplication.isPlaying)throw new System.InvalidOperationException("Stop Play Mode first");
            var screen=Object.FindObjectsOfType<MokraWardrobe>().First(s=>!s.portable);var prior=screen.GetComponentInChildren<MokraTerminalKeyboard>();
            var priorRoot=prior.transform.name=="Mechanical keyboard"?prior.transform.parent:prior.transform;
            foreach(var collider in priorRoot.GetComponentsInChildren<Collider>())collider.enabled=false;
            Physics.SyncTransforms();float floor=screen.player.head.position.y-1.6f;var probe=screen.transform.position;probe.y=screen.player.head.position.y;var ground=Physics.RaycastAll(probe,Vector3.down,4,1,QueryTriggerInteraction.Ignore).Where(h=>h.normal.y>.7f&&h.point.y<=probe.y-.8f&&!h.collider.transform.IsChildOf(screen.transform)).OrderBy(h=>h.distance).FirstOrDefault();if(ground.collider)floor=ground.point.y;
            screen.transform.position=new Vector3(screen.transform.position.x,floor+1.18f,screen.transform.position.z);
            var root=new GameObject("Compact industrial computer");root.transform.SetParent(screen.transform,false);
            Material Mat(string name)=>AssetDatabase.LoadAssetAtPath<Material>("Assets/Mokra/Mokra OS/Prefabs/"+name+".mat");
            var shell=Mat("Terminal graphite");var trim=Mat("Terminal steel");var rubber=Mat("Terminal rubber");var desk=Mat("Terminal worn desk");var frame=Mat("Terminal desk frame");
            GameObject Box(string name,Transform parent,Vector3 at,Vector3 size,Material material){var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.transform.SetParent(parent,false);go.transform.localPosition=at;go.transform.localScale=size;go.GetComponent<Renderer>().sharedMaterial=material;GameObjectUtility.SetStaticEditorFlags(go,StaticEditorFlags.BatchingStatic|StaticEditorFlags.ContributeGI);return go;}
            var monitor=new GameObject("16.8 inch CRT").transform;monitor.SetParent(root.transform,false);monitor.localPosition=new Vector3(0,0,.1f);monitor.localScale=new Vector3(.24f,.24f,.4f);var parts=new List<GameObject>();MokraRetroAssets.Crt(monitor,parts,shell,trim,rubber);foreach(var part in parts)GameObjectUtility.SetStaticEditorFlags(part,StaticEditorFlags.BatchingStatic|StaticEditorFlags.ContributeGI);
            Box("Rear access",monitor,new Vector3(0,0,.85f),new Vector3(1.16f,.92f,.025f),shell);
            for(int side=-1;side<=1;side+=2)for(int i=0;i<8;i++)Box("Vent",monitor,new Vector3(side*.735f,.2f-i*.055f,.32f),new Vector3(.016f,.02f,.2f),rubber);
            for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)Box("Fastener",monitor,new Vector3(x*.79f,y*.59f,-.15f),Vector3.one*.027f,rubber);
            Box("Desk",root.transform,new Vector3(0,-.22f,0),new Vector3(.95f,.04f,.92f),desk);
            for(int side=-1;side<=1;side+=2)Box("Steel support",root.transform,new Vector3(side*.4f,-.7f,.05f),new Vector3(.045f,.94f,.05f),frame);
            Box("CRT base",root.transform,new Vector3(0,-.175f,.1f),new Vector3(.25f,.05f,.25f),trim);
            Box("Keyboard case",root.transform,new Vector3(0,-.185f,-.27f),new Vector3(.7f,.025f,.27f),shell);
            Box("Cable run",root.transform,new Vector3(.2f,-.3f,.43f),new Vector3(.014f,.35f,.014f),rubber);
            var light=new GameObject("Terminal task light").AddComponent<Light>();light.transform.SetParent(root.transform,false);light.transform.localPosition=new Vector3(0,.3f,-.5f);light.type=LightType.Point;light.range=2;light.intensity=1.5f;light.shadows=LightShadows.None;light.renderMode=LightRenderMode.ForceVertex;light.cullingMask=~((1<<5)|(1<<30));
            var keyboardObject=new GameObject("Mechanical keyboard");keyboardObject.transform.SetParent(root.transform,false);keyboardObject.transform.localPosition=new Vector3(0,.053f,-.17f);keyboardObject.transform.localScale=Vector3.one*.32f;
            var keyboard=keyboardObject.AddComponent<MokraTerminalKeyboard>();keyboard.screen=screen;keyboard.cooldown=prior.cooldown;keyboard.travel=prior.travel/.32f;keyboard.releaseSpeed=prior.releaseSpeed/.32f;keyboard.haptics=prior.haptics;
            keyboard.sound=keyboardObject.AddComponent<AudioSource>();EditorUtility.CopySerialized(prior.sound,keyboard.sound);var keys=new List<MokraTerminalKeyboard.Key>();
            foreach(var key in prior.keys){var copy=Object.Instantiate(key.collider.gameObject,keyboardObject.transform,false);copy.name=key.collider.name;copy.GetComponent<Collider>().enabled=true;var relay=copy.GetComponent<MokraTerminalKey>();relay.keyboard=keyboard;relay.index=keys.Count;keys.Add(new MokraTerminalKeyboard.Key{collider=copy.GetComponent<Collider>(),value=key.value,clip=key.clip});}keyboard.keys=keys.ToArray();
            var indicator=Box("Connection light",monitor,new Vector3(.67f,-.6f,-.16f),Vector3.one*.035f,Mat("Terminal status"));Object.DestroyImmediate(indicator.GetComponent<Collider>());var status=indicator.AddComponent<MokraTerminalIndicator>();status.services=screen.services;status.rooms=screen.rooms;status.indicator=indicator.GetComponent<Renderer>();
            foreach(var oldRoot in screen.transform.Cast<Transform>().Where(t=>t!=root.transform&&(t.name=="Compact industrial computer"||t.name=="Industrial computer")).ToArray())Object.DestroyImmediate(oldRoot.gameObject);
            screen.canvas.transform.localScale=Vector3.one*.00028f;screen.canvas.transform.localPosition=new Vector3(0,0,.1f-.105f*.4f);
            var adapter=screen.services.GetComponent<ModMenus.MokraModMenu>()??screen.services.gameObject.AddComponent<ModMenus.MokraModMenu>();adapter.Bind();EditorUtility.SetDirty(adapter);
            MokraCompleteSetup.SaveLocalPlayer(Object.FindObjectOfType<MokraTrackedAvatarBinding>(),screen.services,screen);PrefabUtility.SaveAsPrefabAsset(screen.gameObject,"Assets/Mokra/Mokra OS/Prefabs/Mokra Spawn Screen.prefab");
            foreach(string name in new[]{"TeleportMenu","OPMenu","PunchMenu"}){var prefab=PrefabUtility.LoadPrefabContents("Assets/Mokra/ModMenus/"+name+".prefab");try{var mod=prefab.GetComponent<ModMenus.MokraModMenu>();mod.authorizedSandbox=false;
                if(!prefab.transform.Find("Button")){var button=GameObject.CreatePrimitive(PrimitiveType.Cube);button.name="Button";button.transform.SetParent(prefab.transform,false);button.transform.localScale=new Vector3(.26f,.09f,.025f);button.GetComponent<Renderer>().sharedMaterial=rubber;var collider=button.GetComponent<Collider>();collider.isTrigger=true;var rb=prefab.AddComponent<Rigidbody>();rb.isKinematic=true;rb.useGravity=false;var label=new GameObject("TMP menu title").AddComponent<TMPro.TextMeshPro>();label.transform.SetParent(prefab.transform,false);label.transform.localPosition=new Vector3(0,0,-.016f);label.rectTransform.sizeDelta=new Vector2(.24f,.075f);label.font=Resources.Load<TMPro.TMP_FontAsset>("MokraTerminalTMP");label.fontSize=1.3f;label.enableAutoSizing=true;label.fontSizeMin=.1f;label.fontSizeMax=1.3f;label.alignment=TMPro.TextAlignmentOptions.Center;label.text=name.Replace("Menu", " TOOLS").ToUpperInvariant();}
                PrefabUtility.SaveAsPrefabAsset(prefab,"Assets/Mokra/ModMenus/"+name+".prefab");}finally{PrefabUtility.UnloadPrefabContents(prefab);}}
            System.IO.File.WriteAllText("Logs/MokraCompactPlacement.json",Newtonsoft.Json.JsonConvert.SerializeObject(new{floor,monitorHeight=screen.transform.position.y,openingDiagonalInches=Mathf.Sqrt(Mathf.Pow(1.42f*.24f,2)+Mathf.Pow(1.07f*.24f,2))/.0254f}));
            EditorSceneManager.MarkSceneDirty(screen.gameObject.scene);EditorSceneManager.SaveOpenScenes();AssetDatabase.SaveAssets();
        }
        #endregion
    }
}
