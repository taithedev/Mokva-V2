using UnityEngine;

namespace Mokra {
    [RequireComponent(typeof(MokraPlayer))]
    public sealed class MokraRecovery : MonoBehaviour {
        public float minimumY=-8;
        public Vector2 facilityHalfExtents=new Vector2(98,110);
        MokraPlayer player;
        Vector3 checkpoint;
        Quaternion rotation;
        void Awake(){player=GetComponent<MokraPlayer>();checkpoint=transform.position;rotation=transform.rotation;}
        public void SetCheckpoint(Vector3 position,Quaternion facing){checkpoint=position;rotation=facing;}
        public void ResetCheckpoint(){checkpoint=player.SpawnPosition;rotation=Quaternion.identity;}
        public void Recover(){player.Teleport(checkpoint,rotation);}
        void FixedUpdate(){
            var p=transform.position;
            if(float.IsNaN(p.x)||float.IsNaN(p.y)||float.IsNaN(p.z)||p.y<minimumY||Mathf.Abs(p.x)>facilityHalfExtents.x||Mathf.Abs(p.z)>facilityHalfExtents.y)Recover();
        }
    }
}