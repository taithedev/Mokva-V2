using UnityEngine;
using UnityEngine.XR;
namespace Mokra {
    // The holder moves their own rig. Never transfers ownership or applies force to another player.
    [DefaultExecutionOrder(20), RequireComponent(typeof(MokraPlayer)), DisallowMultipleComponent]
    public sealed class MokraPlayerGrab : MonoBehaviour {
        public float reach = .22f, breakDistance = .85f, maximumFollowSpeed = 4;
        sealed class Hold { public MokraRemoteRig peer; public Transform target, contact; public Vector3 offset; public bool armed = true; }
        readonly Hold[] hands = { new Hold(), new Hold() };
        MokraPlayer player; Rigidbody body; MokraRooms rooms;
        bool Full(MokraRemoteRig peer)=>rooms&&rooms.CanPlayFight(peer);
        public Transform Contact(bool left) { var h = hands[left ? 0 : 1]; return h.peer && h.peer.CanBeGrabbed ? h.contact : null; }
        void Awake() {
            rooms=FindObjectOfType<MokraRooms>();player = GetComponent<MokraPlayer>(); body = GetComponent<Rigidbody>();
            for (int i = 0; i < 2; i++) hands[i].contact = new GameObject("Player grip anchor " + i).transform;
        }
        void LateUpdate() {
            if (!player.TrackingReady || !Application.isFocused) { ReleaseAll(); return; }
            Vector3 correction = Vector3.zero; int count = 0;
            for (int i = 0; i < 2; i++) {
                var h = hands[i]; bool left = i == 0;
                if (!player.IsHandTracked(left)) { h.peer = null; h.armed = false; continue; }
                var raw = left ? player.leftHand : player.rightHand;
                var device = InputDevices.GetDeviceAtXRNode(left ? XRNode.LeftHand : XRNode.RightHand);
                bool grip = device.TryGetFeatureValue(CommonUsages.gripButton, out bool down) && down;
                if (!grip) { h.peer = null; h.armed = true; continue; }
                if (player.GetHeld(left)) { h.peer = null; h.armed = false; continue; }
                if (h.peer && (!h.peer.CanBeGrabbed || !h.target || (!Full(h.peer)&&h.target!=h.peer.HandAnchor(true)&&h.target!=h.peer.HandAnchor(false)))) { h.peer = null; h.armed = false; }
                if (!h.peer && h.armed) {
                    foreach (var peer in MokraRemoteRig.Active) {
                        if (!peer || !peer.CanBeGrabbed || !peer.TryGrabPoint(raw.position, reach, Full(peer), out Transform target, out Vector3 point)) continue;
                        var resolved=left?player.LeftContact:player.RightContact;
                        if(Physics.Linecast(resolved.position,point,player.handSurfaces,QueryTriggerInteraction.Ignore))continue;
                        h.peer = peer; h.target = target; h.offset = target.InverseTransformPoint(point); h.armed = false;
                        MokraHaptics.Pulse(left, .35f, .06f); break;
                    }
                }
                if (!h.peer) continue;
                Vector3 anchor = h.target.TransformPoint(h.offset);
                if ((anchor - raw.position).sqrMagnitude > breakDistance * breakDistance) { h.peer = null; h.armed = false; continue; }
                h.contact.SetPositionAndRotation(anchor, raw.rotation); correction += anchor - raw.position; count++;
            }
            if (count == 0) return;
            Vector3 move = Vector3.ClampMagnitude(correction / count, maximumFollowSpeed * Mathf.Min(Time.deltaTime, .033f));
            var capsule = player.BodyCollider;
            Vector3 scale = capsule.transform.lossyScale, center = capsule.transform.TransformPoint(capsule.center);
            float radius = capsule.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            float half = Mathf.Max(0, capsule.height * Mathf.Abs(scale.y) / 2 - radius);
            if (move.sqrMagnitude > .000001f && Physics.CapsuleCast(center + Vector3.up * half, center - Vector3.up * half, radius, move.normalized, out var hit, move.magnitude + .015f, player.handSurfaces, QueryTriggerInteraction.Ignore))
                move = move.normalized * Mathf.Max(0, hit.distance - .015f);
            body.position += move; transform.position = body.position; body.velocity = Vector3.zero;
        }
        public void ReleaseAll() { foreach (var h in hands) { h.peer = null; h.armed = false; } }
        void OnDisable() => ReleaseAll();
        void OnDestroy(){foreach(var hand in hands)if(hand.contact)Destroy(hand.contact.gameObject);}
    }
}
