using System;
using UnityEngine;

namespace Mokra {
    [Serializable]
    public sealed class MokraMonsterDestination {
        [Tooltip("Matches the permanent ID of the map's voting card.")]
        public string mapId;
        [Tooltip("The point YOU choose inside the actual map. No map is cloned or moved.")]
        public Transform playerTeleportPoint;
        [Tooltip("Optional separate monster start. Uses Player Teleport Point when empty.")]
        public Transform monsterTeleportPoint;
        [Tooltip("Optional extra runner points; otherwise everyone uses Player Teleport Point.")]
        public Transform[] extraRunnerPoints = Array.Empty<Transform>();
        public bool Ready => !string.IsNullOrWhiteSpace(mapId) && playerTeleportPoint;
        public Transform MonsterPoint => monsterTeleportPoint ? monsterTeleportPoint : playerTeleportPoint;
    }
}
