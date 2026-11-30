using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

public class DialogSys : MonoBehaviour
{
    public static DialogSys instance;

    public enum StepType
    {
        nothing,
        esc,
        ext
    }

    [System.Serializable]
    public class DialogStep
    {
        public StepType stepType = StepType.nothing;
        [TextArea(2, 6)] public string text;
        public UnityEvent onTriggered;
    }

    public List<DialogStep> steps = new List<DialogStep>();
    public float twSpeed = 0.035f;
    public TMP_Text display;

    public AudioSource typingAudioSource;
    public AudioClip typingClip;
    public int NVissibleSound = 1;

    public float wobbleAmplitude = 1.5f;
    public float wobbleSpeed = 2f;

    int currentStepIndex;
    bool revealed;
    bool waitingForEscape;
    bool waitingForExternalTask;
    bool blockSkipUntilRelease;
    Coroutine typingRoutine;
    TMP_MeshInfo[] cachedMeshInfo;

    void OnEnable()
    {
        instance = this;
        BeginDialog();
    }

    void OnDisable()
    {
        if (typingRoutine != null)
            StopCoroutine(typingRoutine);
    }

    void Update()
    {
        if (blockSkipUntilRelease)
        {
            if (!IsAdvanceInputHeld())
                blockSkipUntilRelease = false;

            return;
        }

        if (Input.GetKeyDown(KeyCode.Return) ||
            Input.GetKeyDown(KeyCode.KeypadEnter) ||
            Input.GetMouseButtonDown(0))
            Skip();

        if (waitingForEscape && Input.GetKeyDown(KeyCode.Escape))
        {
            blockSkipUntilRelease = true;
            AdvanceStep();
        }
    }

    void LateUpdate()
    {
        TMP_TextInfo textInfo = display.textInfo;
        int charCount = textInfo.characterCount;
        if (charCount == 0 || cachedMeshInfo == null)
            return;

        for (int i = 0; i < charCount; i++)
        {
            TMP_CharacterInfo charInfo = textInfo.characterInfo[i];
            if (!charInfo.isVisible || i >= display.maxVisibleCharacters)
                continue;

            int materialIndex = charInfo.materialReferenceIndex;
            int vertexIndex = charInfo.vertexIndex;
            Vector3[] sourceVertices = cachedMeshInfo[materialIndex].vertices;
            Vector3[] destinationVertices = textInfo.meshInfo[materialIndex].vertices;
            Vector3 offset = Wobble(i, Time.unscaledTime);

            for (int j = 0; j < 4; j++)
                destinationVertices[vertexIndex + j] = sourceVertices[vertexIndex + j] + offset;
        }

        for (int i = 0; i < textInfo.meshInfo.Length; i++)
        {
            textInfo.meshInfo[i].mesh.vertices = textInfo.meshInfo[i].vertices;
            display.UpdateGeometry(textInfo.meshInfo[i].mesh, i);
        }
    }

    public void BeginDialog()
    {
        currentStepIndex = -1;
        revealed = false;
        waitingForEscape = false;
        waitingForExternalTask = false;
        blockSkipUntilRelease = false;
        display.text = string.Empty;
        display.maxVisibleCharacters = 0;
        AdvanceStep();
    }

    public void Skip()
    {
        if (currentStepIndex < 0 || currentStepIndex >= steps.Count)
            return;

        DialogStep step = steps[currentStepIndex];

        if (step.stepType != StepType.nothing)
            return;

        if (revealed)
            AdvanceStep();
        else
            RevealCurrentLineImmediately();
    }

    public void CurrentTaskComplete()
    {
        if (!waitingForExternalTask)
            return;

        waitingForExternalTask = false;
        blockSkipUntilRelease = true;
        AdvanceStep();
    }

    public void AdvanceStep()
    {
        if (typingRoutine != null)
        {
            StopCoroutine(typingRoutine);
            typingRoutine = null;
        }

        currentStepIndex++;
        waitingForEscape = false;
        waitingForExternalTask = false;

        if (currentStepIndex >= steps.Count)
            return;

        DialogStep step = steps[currentStepIndex];
        step.onTriggered?.Invoke();

        if (step.stepType == StepType.nothing)
        {
            typingRoutine = StartCoroutine(TypeLine(step.text));
            return;
        }

        ShowFullText(step.text);

        if (step.stepType == StepType.esc)
            waitingForEscape = true;

        if (step.stepType == StepType.ext)
            waitingForExternalTask = true;
    }

    IEnumerator TypeLine(string line)
    {
        revealed = false;
        display.text = line;
        display.maxVisibleCharacters = 0;
        display.ForceMeshUpdate();
        cachedMeshInfo = display.textInfo.CopyMeshInfoVertexData();

        int totalCharacters = display.textInfo.characterCount;
        for (int i = 0; i <= totalCharacters; i++)
        {
            display.maxVisibleCharacters = i;
            display.ForceMeshUpdate();
            cachedMeshInfo = display.textInfo.CopyMeshInfoVertexData();

            if (i > 0)
                TryPlayTypingSound(i - 1);

            if (i < totalCharacters)
                yield return new WaitForSeconds(twSpeed);
        }

        revealed = true;
        typingRoutine = null;
    }

    void RevealCurrentLineImmediately()
    {
        if (typingRoutine != null)
        {
            StopCoroutine(typingRoutine);
            typingRoutine = null;
        }

        ShowFullText(steps[currentStepIndex].text);
    }

    void ShowFullText(string text)
    {
        display.text = text;
        display.maxVisibleCharacters = int.MaxValue;
        display.ForceMeshUpdate();
        cachedMeshInfo = display.textInfo.CopyMeshInfoVertexData();
        revealed = true;
    }

    void TryPlayTypingSound(int charIndex)
    {
        if (NVissibleSound < 1)
            NVissibleSound = 1;

        if ((charIndex % NVissibleSound) != 0)
            return;

        char character = display.text[charIndex];
        if (char.IsWhiteSpace(character))
            return;

        typingAudioSource.PlayOneShot(typingClip, 0.5f);
    }

    Vector3 Wobble(int charIndex, float timeValue)
    {
        float phase = timeValue * wobbleSpeed + charIndex * 0.2f;
        float x = Mathf.Sin(phase) * wobbleAmplitude * 0.35f;
        float y = Mathf.Cos(phase) * wobbleAmplitude;
        return new Vector3(x, y, 0f);
    }

    bool IsAdvanceInputHeld()
    {
        return Input.GetKey(KeyCode.Return) ||
               Input.GetKey(KeyCode.KeypadEnter) ||
               Input.GetMouseButton(0);
    }
}
