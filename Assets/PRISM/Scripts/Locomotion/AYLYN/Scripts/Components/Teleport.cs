using UnityEngine;

namespace Prism.Locomotion.AYLYN.Components
{
    public class Teleport : MonoBehaviour
    {
        public Transform target;

        void OnTriggerEnter(Collider other)
        {
            if (other.CompareTag("LocPlayer") || other.CompareTag("MainCamera") || other.CompareTag("HandTag"))
                AYLYN.Instance.Teleport(target, true);
        }
    }
}