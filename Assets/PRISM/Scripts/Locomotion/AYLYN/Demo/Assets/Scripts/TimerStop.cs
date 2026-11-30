using UnityEngine;

public class TimerStop : MonoBehaviour
{
    Timer targetTimer;
    void Start()
    {
        targetTimer = FindFirstObjectByType<Timer>();
    }

    void OnTriggerEnter(Collider other)
    {
        targetTimer.StopTimer();
    }
}
