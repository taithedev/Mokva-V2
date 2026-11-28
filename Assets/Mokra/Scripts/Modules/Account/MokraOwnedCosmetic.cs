using UnityEngine;
namespace Mokra {
    [DisallowMultipleComponent]
    public sealed class MokraOwnedCosmetic : MonoBehaviour {
        [SerializeField] MokraPlayFab account;
        [SerializeField] string itemId;
        [SerializeField] Renderer[] cosmeticRenderers;
        [SerializeField] bool equipOnStart;
        bool equipped;
        void OnEnable(){equipped=equipOnStart;if(account)account.onChanged.AddListener(Refresh);Refresh();}
        void OnDisable(){if(account)account.onChanged.RemoveListener(Refresh);Apply(false);}
        public void Equip(){equipped=true;Refresh();}
        public void Unequip(){equipped=false;Refresh();}
        public void Refresh(){Apply(equipped&&account&&account.Owns(itemId));}
        void Apply(bool visible){if(cosmeticRenderers==null)return;foreach(var r in cosmeticRenderers)if(r)r.enabled=visible;}
    }
}
