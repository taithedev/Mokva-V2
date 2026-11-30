using UnityEngine;
using Prism.Locomotion.AYLYN.Components;

public class DemoTrigger : MonoBehaviour
{
    public bool destroyOnTrigger;
    void OnTriggerEnter(Collider other)
    {
        DialogSys.instance.AdvanceStep();

        if (destroyOnTrigger)
            Destroy(gameObject);
    }
}
