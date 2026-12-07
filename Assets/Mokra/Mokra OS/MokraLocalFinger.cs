using UnityEngine;

namespace Mokra {
    // Only colliders installed on the local tracked avatar may operate a terminal.
    public sealed class MokraLocalFinger : MonoBehaviour {
        public MokraTrackedAvatarBinding owner;
        public bool left;
        Vector3 previous;bool sampled;
        internal int Touch(MokraPanel panel){var point=GetComponent<Collider>().bounds.center;int hit=panel.Touch(point);return hit>=0?hit:sampled?panel.SweepTouch(previous,point):-1;}
        void LateUpdate(){var collider=GetComponent<Collider>();sampled=Accept(collider,out _);previous=collider.bounds.center;}
        void OnDisable(){sampled=false;}
        public bool IsLocal => owner && owner.isActiveAndEnabled && owner.proxy && owner.avatar &&
            transform.IsChildOf(owner.avatar.transform) && owner.avatar.useLocalFingerInput;
        public static void BindExisting(MokraTrackedAvatarBinding binding){
            if(!binding||!binding.avatar)return;
            foreach(var collider in binding.avatar.GetComponentsInChildren<Collider>(true))if(collider.CompareTag("FC")){
                var marker=collider.GetComponent<MokraLocalFinger>();if(!marker)marker=collider.gameObject.AddComponent<MokraLocalFinger>();marker.owner=binding;
                for(var bone=collider.transform;bone&&bone!=binding.avatar.transform;bone=bone.parent)if(bone.name.EndsWith(".L")||bone.name.EndsWith(".R")){marker.left=bone.name.EndsWith(".L");break;}
            }
        }
        public static bool Accept(Collider collider, out MokraLocalFinger finger){
            finger=collider?collider.GetComponent<MokraLocalFinger>():null;
            return collider && collider.enabled && collider.gameObject.activeInHierarchy && collider.CompareTag("FC") && finger && finger.IsLocal && (!Application.isPlaying||finger.owner.proxy.IsHandTracked(finger.left));
        }
    }
}
