using System.Collections;
using UnityEngine;

namespace Mokra {
    [DefaultExecutionOrder(200)]
    public sealed class MokraSpawnScreenAnchor : MonoBehaviour {
        public MokraPlayer player;
        [Range(.8f,3)] public float distance=2;
        #region Placement
        IEnumerator Start(){
            yield return new WaitForSeconds(.5f);
            if(!player)player=FindObjectOfType<MokraPlayer>();
            if(!player||!player.head)yield break;
            Vector3 forward=Vector3.ProjectOnPlane(player.head.forward,Vector3.up).normalized;if(forward.sqrMagnitude<.01f)forward=Vector3.forward;
            float at=distance;if(Physics.Raycast(player.head.position,forward,out var hit,distance,1,QueryTriggerInteraction.Ignore))at=Mathf.Clamp(hit.distance-.2f,.7f,distance);
            transform.SetPositionAndRotation(player.head.position+forward*at-Vector3.up*.08f,Quaternion.LookRotation(forward));
        }
        #endregion
    }
}
