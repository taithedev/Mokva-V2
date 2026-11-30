using System.Collections;
using UnityEngine;

namespace Prism.Locomotion.AYLYN.Components
{
    public abstract class AylynButton : MonoBehaviour
    {
        Renderer cachedRenderer;
        bool isLookedAt;
        bool isPressed;

        public abstract void OnPress();

        protected virtual void OnEnable()
        {
            cachedRenderer = GetComponent<Renderer>();
            cachedRenderer.material = new Material(Shader.Find("Prism/AYLYN/Button"));
            ApplyValue();
        }

        public IEnumerator ButtonAnimation()
        {
            isPressed = true;
            ApplyValue();

            yield return new WaitForSeconds(.1f);

            isPressed = false;
            ApplyValue();
        }

        public void SetLookedAt(bool lookedAt)
        {
            isLookedAt = lookedAt;

            if (!isPressed)
                ApplyValue();
        }

        void ApplyValue()
        {
            if (!cachedRenderer)
                return;

            float value = isPressed ? 1f : (isLookedAt ? .2f : 0f);
            cachedRenderer.material.SetFloat("_Value", value);
        }
    }
}