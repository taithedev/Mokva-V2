using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mokra {
    [CreateAssetMenu(menuName = "Mokra/Become the Monster/Map Catalog")]
    public sealed class MokraMonsterCatalog : ScriptableObject {
        [Serializable]
        public sealed class Map {
            [Tooltip("Permanent unique ID. Keep identical on every client.")]
            public string id;
            public string title;
            [TextArea] public string description;
            public Texture2D thumbnail;
            [HideInInspector] public MokraMonsterMap prefab;
            public bool enabled = true;
            public bool Playable => enabled && !string.IsNullOrWhiteSpace(id) && prefab && prefab.Ready;
        }
        public Map[] maps = Array.Empty<Map>();
        public Map Find(string id) => Array.Find(maps, map => map != null && map.id == id);
        public List<Map> PlayableMaps() {
            var result = new List<Map>();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var map in maps)
                if (map != null && map.Playable && ids.Add(map.id)) result.Add(map);
            return result;
        }
    }
}
