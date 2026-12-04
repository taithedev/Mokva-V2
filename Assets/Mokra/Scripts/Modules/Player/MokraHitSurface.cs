using UnityEngine;

namespace Mokra {
    // Add to a surface root to override its sound and the Aylyn contact friction.
    [DisallowMultipleComponent]
    public sealed class MokraHitSurface : MonoBehaviour {
        public enum MaterialKind { Concrete, Metal, Wood, Rock, Dirt, Other }
        public MaterialKind material = MaterialKind.Concrete;
        public AudioClip clip;
        public bool soft;
        [Tooltip("1 grips firmly; 0 slides freely. Applied by Aylyn's collision solver.")]
        [Range(0, 1)] public float friction = .95f;
    }
}
