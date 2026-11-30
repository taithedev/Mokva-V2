using TMPro;
using UnityEngine;

public class Timer : MonoBehaviour
{
    public TMP_Text timerText;

    float elapsedTime;
    bool isRunning = true;

    void Update()
    {
        if (!isRunning)
            return;

        elapsedTime += Time.unscaledDeltaTime;
        UpdateDisplay();
    }

    public void StopTimer()
    {
        isRunning = false;
        UpdateDisplay();
    }

    void UpdateDisplay()
    {
        timerText.text = System.TimeSpan.FromSeconds(elapsedTime).ToString(@"mm\:ss\.ff");
    }
}
