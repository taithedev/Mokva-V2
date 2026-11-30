using UnityEngine;
using UnityEngine.InputSystem;

public class ArmSwingerMovement : MonoBehaviour
{
    [Header("Movement Settings")]
    public float forceMultiplier;

    public float maxMovementSpeed;
    public float maxfinal;
    
    [Header("References")]
    public Rigidbody rb;

    public Transform leftHandTransform;

    public Transform rightHandTransform;

    public Transform headTransform;

    
    [Header("Control Settings")]
    public bool enableMovement;

    public float currentVelocity;

    public bool isPressing;

    private Vector3 lastLeftHandLocalPos;

    private Vector3 lastRightHandLocalPos;

    private Vector3 combinedHandVelocity;
    
    public float speed = 1f;

    public InputActionReference primaryButton;

    private void Start()
    {
        lastLeftHandLocalPos = leftHandTransform.localPosition;
        lastRightHandLocalPos = rightHandTransform.localPosition;
    }

    private void Update()
    {
        Vector3 leftVelocity = (leftHandTransform.localPosition - lastLeftHandLocalPos) / Time.deltaTime;
        Vector3 rightVelocity = (rightHandTransform.localPosition - lastRightHandLocalPos) / Time.deltaTime;
        lastLeftHandLocalPos = leftHandTransform.localPosition;
        lastRightHandLocalPos = rightHandTransform.localPosition;

        combinedHandVelocity = leftVelocity + rightVelocity;

        isPressing = primaryButton.action.ReadValue<float>() > 0.5f;
        if (enableMovement && isPressing )
        {
            currentVelocity = combinedHandVelocity.magnitude;
            float min = Mathf.Min(currentVelocity, 4);
            // make so it limits the max speed cus its hella fast!

            Vector3 forward = headTransform.forward;
            forward.y = 0f;
            forward = forward.normalized;

            Vector3 movementDirection = forward * Mathf.Min(min * speed, maxMovementSpeed);
            rb.AddForce(movementDirection * forceMultiplier);
        }
    }
}