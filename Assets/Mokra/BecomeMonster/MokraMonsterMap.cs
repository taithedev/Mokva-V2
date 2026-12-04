using System;
using UnityEngine;

namespace Mokra {
    [DisallowMultipleComponent]
    public sealed class MokraMonsterMap : MonoBehaviour {
        [Tooltip("Place each marker on safe walkable ground, at the player rig's floor origin.")]
        public Transform[] runnerSpawns = Array.Empty<Transform>();
        [Tooltip("Keep this away from the runners for their hiding countdown.")]
        public Transform monsterSpawn;
        [Min(5)] public float fallDepth = 25;
        public bool Ready => monsterSpawn && runnerSpawns != null && runnerSpawns.Length > 0 &&
            Array.TrueForAll(runnerSpawns, spawn => spawn);

        void OnDrawGizmosSelected() {
            Gizmos.color = Color.cyan;
            if (runnerSpawns != null) foreach (var spawn in runnerSpawns) if (spawn) {
                Gizmos.DrawWireSphere(spawn.position + Vector3.up, .35f);
                Gizmos.DrawLine(spawn.position, spawn.position + spawn.forward);
            }
            if (monsterSpawn) {
                Gizmos.color = new Color(1, .4f, .3f);
                Gizmos.DrawWireSphere(monsterSpawn.position + Vector3.up, .5f);
            }
        }
    }
}
