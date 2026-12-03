using UnityEngine;
namespace Mokra {
    // Optional per-object override; all solid map/object colliders work without one.
    public sealed class MokraHitSurface : MonoBehaviour {
        public AudioClip clip;
        public bool soft;
    }
}
