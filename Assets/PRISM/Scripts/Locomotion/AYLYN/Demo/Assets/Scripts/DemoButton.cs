using Prism.Locomotion.AYLYN.Components;
using UnityEngine.Events;
public class DemoButton : AylynButton
{
    public UnityEvent onPress;
    public override void OnPress()
    {
        onPress?.Invoke();
        StartCoroutine(ButtonAnimation());
        DialogSys.instance.CurrentTaskComplete();
    }
}
