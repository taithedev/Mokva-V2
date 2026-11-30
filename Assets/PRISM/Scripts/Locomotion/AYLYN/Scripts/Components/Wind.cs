using UnityEngine;

namespace Prism.Locomotion.AYLYN.Components
{
    public class Wind : MonoBehaviour
    {
        public Vector3 direction = Vector3.forward;
        public float strength = 1f;

        void OnTriggerStay(Collider other)
        {
            if (other.attachedRigidbody)
            {
                Vector3 velocityDelta = direction.normalized * strength * Time.deltaTime;
                AYLYN aylyn = other.attachedRigidbody.GetComponent<AYLYN>();

                if (!aylyn)
                    aylyn = other.attachedRigidbody.GetComponentInParent<AYLYN>();

                if (aylyn)
                    aylyn.AddVelocity(velocityDelta);
                else
                    other.attachedRigidbody.AddForce(direction.normalized * strength, ForceMode.Acceleration);
            }
        }
    }
}