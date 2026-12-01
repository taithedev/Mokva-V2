using System;
using UnityEngine;
namespace Mokra {
    [CreateAssetMenu(menuName="Mokra/Network Spawn Registry")]
    public sealed class MokraSpawnRegistry : ScriptableObject {
        #region Registered Prefabs
        [Serializable]public sealed class Entry {public string id,label,category,path;public int triangles;public bool testingOnly;public GameObject prefab;}
        [Range(32,512)]public int maximumEntries=256;
        public Entry[] entries=Array.Empty<Entry>();
        public Entry Find(string id)=>Array.Find(entries,e=>e.id==id);
        #endregion
    }
}
