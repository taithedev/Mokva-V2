using UnityEngine;

namespace Mokra {
    [RequireComponent(typeof(Rigidbody))]
    public class ScrapItem : MonoBehaviour {
        public int value = 15;
        public float soundRadius = 8;
        public string rarity = "Common";
        public bool held { get; private set; }
        public bool sold { get; private set; }
        Rigidbody rb;
        float lastSound;
        void Awake() { rb = GetComponent<Rigidbody>(); }
        public bool Grab() {
            if(held || sold) return false;
            held = true;
            rb.collisionDetectionMode=CollisionDetectionMode.Discrete;
            rb.isKinematic = true;
            rb.detectCollisions = false;
            return true;
        }
        public void Move(Vector3 pos,Quaternion rot) {
            if(!held) return;
            rb.MovePosition(pos);
            rb.MoveRotation(rot);
        }
        public void Drop(Vector3 velocity) {
            if(!held) return;
            held = false;
            rb.isKinematic = false;
            rb.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
            rb.detectCollisions = true;
            rb.velocity = Vector3.ClampMagnitude(velocity,8);
        }
        public int Sell() {
            if(sold) return 0;
            sold = true;
            gameObject.SetActive(false);
            Destroy(gameObject);
            return value;
        }
        void OnCollisionEnter(Collision c) {
            if(!held && c.relativeVelocity.magnitude > 1.2f && Time.time-lastSound > .35f) {
                lastSound=Time.time;
                MokraNoise.Emit(transform.position,soundRadius*Mathf.Clamp(c.relativeVelocity.magnitude/4,.3f,1.5f));
            }
        }
    }
}