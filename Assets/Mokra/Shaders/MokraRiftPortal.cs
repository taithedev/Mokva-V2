using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

namespace Mokra.Rift
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider), typeof(Rigidbody))]
    public sealed class MokraRiftPortal : MonoBehaviour
    {
        [SerializeField] private string destinationScene = "BecomeTheMonster";
        [SerializeField] private LayerMask playerLayers = ~0;
        [SerializeField] private string playerTag = "Player";
        [SerializeField] private bool loadSceneOffline;
        [SerializeField] private bool portalEnabled = true;
        [SerializeField] private Renderer portalSurface;
        [SerializeField] private UnityEvent onPortalEntered = new UnityEvent();
        private static readonly int Activation = Shader.PropertyToID("_Activation");
        private MaterialPropertyBlock block;
        private bool transitioning;
        private float visualActivation = 1f;

        private void Reset()
        {
            GetComponent<BoxCollider>().isTrigger = true;
            Rigidbody body = GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
        }

        private void Awake()
        {
            visualActivation = portalEnabled ? 1f : 0f;
            ApplyVisual();
        }

        private void Update()
        {
            float target = portalEnabled ? 1f : 0f;
            if (Mathf.Approximately(visualActivation, target)) return;
            visualActivation = Mathf.MoveTowards(visualActivation, target, Time.unscaledDeltaTime * 2f);
            ApplyVisual();
        }

        public void SetPortalEnabled(bool value) => portalEnabled = value;
        public void Rearm() => transitioning = false;

        private void ApplyVisual()
        {
            if (!portalSurface) return;
            if (block == null) block = new MaterialPropertyBlock();
            portalSurface.GetPropertyBlock(block);
            block.SetFloat(Activation, visualActivation);
            portalSurface.SetPropertyBlock(block);
        }

        private bool IsPlayer(Collider other)
        {
            if ((playerLayers.value & (1 << other.gameObject.layer)) == 0) return false;
            if (string.IsNullOrEmpty(playerTag)) return true;
            for (Transform t = other.transform; t != null; t = t.parent)
                if (t.CompareTag(playerTag)) return true;
            return false;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!portalEnabled || transitioning || !IsPlayer(other)) return;
            if (loadSceneOffline && !Application.CanStreamedLevelBeLoaded(destinationScene))
            {
                Debug.LogWarning("Mokra Rift: Add the destination scene to the build scene list: " + destinationScene, this);
                return;
            }
            transitioning = true;
            onPortalEntered.Invoke();
            if (loadSceneOffline && isActiveAndEnabled)
                SceneManager.LoadSceneAsync(destinationScene, LoadSceneMode.Single);
        }
    }
}
