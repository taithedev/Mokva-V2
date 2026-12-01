
using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
public class MokraDoor : MonoBehaviour
{
    #region Modes

    public enum MovementMode
    {
        OpenPoint,
        CustomTransform
    }

    public enum AccessMode
    {
        Disabled,
        MinimumLevel,
        ExactLevel
    }

    #endregion

    #region Door

    [Header("Door")]
    [SerializeField] private Transform door;
    [SerializeField] private MovementMode movementMode;

    [Header("Open Point")]
    [SerializeField] private Transform openPoint;

    [Header("Custom Transform")]
    [SerializeField] private Vector3 openPosition;
    [SerializeField] private Vector3 openRotation;

    #endregion

    #region Movement

    [Header("Movement Settings")]
    [SerializeField, Min(0.01f)] private float moveDuration = 1.5f;
    [SerializeField, Min(0f)] private float cooldown = 2f;

    [SerializeField]
    private AnimationCurve movementCurve =
        AnimationCurve.EaseInOut(0, 0, 1, 1);

    [Header("Automatic Closing")]
    [SerializeField] private bool autoClose;
    [SerializeField, Min(0f)] private float autoCloseDelay = 5f;

    #endregion

    #region Access

    [Header("Access Settings")]
    [SerializeField] private AccessMode accessMode;
    [SerializeField, Min(1)] private int requiredKeycardLevel = 1;
    [SerializeField] private bool locked;
    [SerializeField] private string handTag = "HandTag";

    #endregion

    #region Materials

    [Header("Button Materials")]
    [SerializeField] private Renderer buttonRenderer;
    [SerializeField] private Material greenMaterial;
    [SerializeField] private Material redMaterial;

    #endregion

    #region Audio

    [Header("Audio")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip openSound;
    [SerializeField] private AudioClip closeSound;
    [SerializeField] private AudioClip deniedSound;

    #endregion

    #region State

    private Vector3 closedPosition;
    private Quaternion closedRotation;

    private Vector3 settledPosition;
    private Quaternion settledRotation;

    private float autoCloseTime;
    private bool initialized;

    public bool IsOpen { get; private set; }
    public bool IsBusy { get; private set; }
    public bool IsLocked => locked;

    public bool CanInteract =>
        initialized && !IsBusy && !locked && isActiveAndEnabled;

    #endregion

    #region Initialization

    private void Awake()
    {
        if (!door ||
            (movementMode == MovementMode.OpenPoint &&
            (!openPoint || openPoint.IsChildOf(door))))
        {
            SetButtonState(false);
            Debug.LogError("Invalid MokraDoor references.", this);
            enabled = false;
            return;
        }

        closedPosition = door.localPosition;
        closedRotation = door.localRotation;

        settledPosition = closedPosition;
        settledRotation = closedRotation;

        initialized = true;
    }

    private void OnEnable()
    {
        if (!initialized)
            return;

        autoCloseTime = Time.time + autoCloseDelay;

        RefreshButton();
    }

    private void OnDisable()
    {
        StopAllCoroutines();

        if (initialized && door)
        {
            door.localPosition = settledPosition;
            door.localRotation = settledRotation;
        }

        IsBusy = false;

        SetButtonState(false);
    }

    private void Update()
    {
        if (initialized && autoClose && IsOpen && !IsBusy &&
            Time.time >= autoCloseTime)
        {
            BeginMovement(false);
        }
    }

    #endregion

    #region Interaction

    private void OnTriggerEnter(Collider other)
    {
        if (accessMode != AccessMode.Disabled)
        {
            MokraKeycard keycard =
                other.GetComponentInParent<MokraKeycard>();

            if (keycard)
                TryToggleDoor(keycard);

            return;
        }

        if (other.CompareTag(handTag))
            ToggleDoor();
    }

    public void ToggleDoor()
    {
        TryToggleDoor(null);
    }

    public bool TryToggleDoor(MokraKeycard keycard)
    {
        if (!initialized || IsBusy || !isActiveAndEnabled)
            return false;

        if (locked || !HasAccess(keycard))
        {
            PlaySound(deniedSound);
            return false;
        }

        return BeginMovement(!IsOpen);
    }

    #endregion

    #region Authentication

    public bool HasAccess(MokraKeycard keycard)
    {
        switch (accessMode)
        {
            case AccessMode.Disabled:
                return true;

            case AccessMode.MinimumLevel:
                return keycard &&
                    keycard.KeycardLevel >= requiredKeycardLevel;

            case AccessMode.ExactLevel:
                return keycard &&
                    keycard.KeycardLevel == requiredKeycardLevel;

            default:
                return false;
        }
    }

    public void SetLocked(bool value)
    {
        locked = value;
        RefreshButton();
    }

    #endregion

    #region Movement Controller

    private bool BeginMovement(bool opening)
    {
        Vector3 targetPosition = closedPosition;
        Quaternion targetRotation = closedRotation;

        if (opening)
        {
            if (movementMode == MovementMode.OpenPoint)
            {
                if (!openPoint)
                    return false;

                Transform parent = door.parent;

                targetPosition = parent
                    ? parent.InverseTransformPoint(openPoint.position)
                    : openPoint.position;

                targetRotation = parent
                    ? Quaternion.Inverse(parent.rotation) * openPoint.rotation
                    : openPoint.rotation;
            }
            else
            {
                targetPosition = openPosition;
                targetRotation = Quaternion.Euler(openRotation);
            }
        }

        StartCoroutine(MoveDoor(
            opening, targetPosition, targetRotation));

        return true;
    }

    private IEnumerator MoveDoor(
        bool opening,
        Vector3 targetPosition,
        Quaternion targetRotation)
    {
        IsBusy = true;

        RefreshButton();
        PlaySound(opening ? openSound : closeSound);

        Vector3 startPosition = door.localPosition;
        Quaternion startRotation = door.localRotation;

        float elapsed = 0f;
        float duration = Mathf.Max(0.01f, moveDuration);

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;

            float progress = Mathf.Clamp01(elapsed / duration);

            float smooth = movementCurve != null
                ? movementCurve.Evaluate(progress)
                : Mathf.SmoothStep(0f, 1f, progress);

            door.localPosition = Vector3.Lerp(
                startPosition, targetPosition, smooth);

            door.localRotation = Quaternion.Slerp(
                startRotation, targetRotation, smooth);

            yield return null;
        }

        door.localPosition = targetPosition;
        door.localRotation = targetRotation;

        settledPosition = targetPosition;
        settledRotation = targetRotation;

        IsOpen = opening;

        autoCloseTime = Time.time + autoCloseDelay;

        if (cooldown > 0f)
            yield return new WaitForSeconds(cooldown);

        IsBusy = false;

        RefreshButton();
    }

    #endregion

    #region Visuals

    private void RefreshButton()
    {
        SetButtonState(CanInteract);
    }

    private void SetButtonState(bool available)
    {
        Material material = available
            ? greenMaterial
            : redMaterial;

        if (buttonRenderer && material)
            buttonRenderer.sharedMaterial = material;
    }

    #endregion

    #region Audio Controller

    private void PlaySound(AudioClip clip)
    {
        if (audioSource && clip)
            audioSource.PlayOneShot(clip);
    }

    #endregion

    #region Editor Tools

    [ContextMenu("Capture Open Transform")]
    private void CaptureOpenTransform()
    {
        if (!door)
            return;

#if UNITY_EDITOR
        UnityEditor.Undo.RecordObject(this, "Capture Open Transform");
#endif

        openPosition = door.localPosition;
        openRotation = door.localEulerAngles;
        movementMode = MovementMode.CustomTransform;

#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
        UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(this);
#endif
    }

    #endregion
}
