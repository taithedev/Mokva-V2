/*
I really quick wanted to say sorry for adding 3 spaces after every section. Visual code just had really weird spacing and it was not visible in the slightest.
*/

namespace Prism.Locomotion.AYLYN
{
    using System.Collections;
    using Prism.Framework.Inputs;
    using UnityEngine;
    using Input = Prism.Locomotion.AYLYN.AylynInput;
    using Prism.Locomotion.AYLYN.Components;

    public class AYLYN : MonoBehaviour
    {
        static AYLYN _instance;
        public static AYLYN Instance => _instance;



        [Header("References")]
        public SphereCollider headCollider;
        public CapsuleCollider bodyCollider;
        public Transform leftHandFollower, rightHandFollower, rightHandTransform, leftHandTransform;



        [Header("Locomotion")]
        public int velocityHistorySize;
        public float maxArmLength = 1.5f, unStickDistance = 1f, velocityLimit = .3f, maxJumpSpeed = 10f, jumpMultiplier = 1.2f;
        public float minRaycastDist = 0.05f;
        public Vector3 rightHandOffset, leftHandOffset;
        public LayerMask locomotionEnabledLayers;
        public bool disableMovement;



        [Header("Turning")]
        public TurnMode turnMode = TurnMode.Snap;
        public ControllerChoice turnController = ControllerChoice.Right;
        [Range(1, 9)] public int turnSpeed = 3;
        public float snapDeadzone = 0.7f;
        public float smoothDeadzone = 0.12f;
        public float snapCooldown = 0.35f;
        public float responseCurve = 0.75f;
        public float sensitivityMultiplier = 1.4f;



        [Header("PC Movement")]
        public float pcMoveSpeed = 5f;
        public float pcSprintMultiplier = 2.5f;
        public float pcJumpForce = 6f;
        public float pcMouseSensitivity = 2f;
        public float buttonInteractDistance = 6f;



        [Header("Swimming")]
        public LayerMask swimmingLayers;
        public float swimGravityMultiplier = 0.2f;
        public float swimStrokeMultiplier = 1f;
        public float minStrokeSpeed = 1f;
        public float maxSpeed = 10f;

        [Range(0,90)] public float snapDegreesOverride;
        float snapAngle => snapDegreesOverride>0?snapDegreesOverride:turnSpeed * 10f;
        float smoothSpeed => turnSpeed * 40f;

        Rigidbody rb;
        Vector3 lastLHandPos, lastRHandPos, lastHeadPos, lastPos;
        Vector3[] velHistory;
        int velIndex;
        Vector3 curVel, avgVel;
        public bool wasLeftHandTouching, wasRightHandTouching;

        float turnCooldown;
        bool wasActiveL, wasActiveR;
        float pendingAngle;
        RigidbodyConstraints savedConstraints;
        bool constraintsSaved;
        Vector3 savedVel, savedAngVel;
        float processedX;
        AylynButton lookedAtButton;
        bool isSwimming;
        bool origUseGrav;
        bool cachedGravity;
        Vector3 lastRawLHandPos, lastRawRHandPos;
        Vector3 pcEextVel;

        public bool desktopInputBlocked;
        bool pcActive;
        float pcYaw, pcPitch;
        void Awake()
        {
            if (_instance && _instance != this) { Destroy(gameObject); return; }
            _instance = this;
            InitializeValues();
        }

        public void InitializeValues()
        {
            rb = GetComponent<Rigidbody>();
            if (rb)
            {
                origUseGrav = rb.useGravity;
                cachedGravity = true;
            }
            velocityHistorySize = Mathf.Clamp(velocityHistorySize, 2, 64);
            velHistory = new Vector3[velocityHistorySize];
            lastLHandPos = leftHandFollower.position;
            lastRHandPos = rightHandFollower.position;
            lastHeadPos = headCollider.transform.position;
            lastRawLHandPos = PosWithOffset(leftHandTransform, leftHandOffset);
            lastRawRHandPos = PosWithOffset(rightHandTransform, rightHandOffset);
            velIndex = 0;
            lastPos = transform.position;
        }

        public void SynchronizeTrackingState(){InitializeValues();pcYaw=transform.eulerAngles.y;pcPitch=NormalizePitch(headCollider.transform.localEulerAngles.x);}
        void Start(){if(!UnityEngine.XR.XRSettings.isDeviceActive)SetPCActive(true);}
        void Update()
        {
            CheckSwimming();

            bool desktop=!UnityEngine.XR.XRSettings.isDeviceActive;
            if(desktop!=pcActive)SetPCActive(desktop);
            if(desktop){bool menu=desktopInputBlocked;Cursor.lockState=menu?CursorLockMode.None:CursorLockMode.Locked;Cursor.visible=menu;}

            if (pcActive) PCLocomotion();
            else
            {
                VRLocomotion();
                if (turnMode != TurnMode.None) Turn();
            }

            if(!UnityEngine.XR.XRSettings.isDeviceActive)CheckForButton();
        }

        void FixedUpdate()
        {
            CheckSwimming();
            if (!pcActive) FixedTurn();

            if (!rb || !isSwimming)
                return;

            rb.AddForce(Physics.gravity * swimGravityMultiplier, ForceMode.Acceleration);
        }

        Vector3 CurHandPos(bool rightHand = false) //last minute change. I hope I didnt break anything... please tell me in the discord.
        {
            Vector3 pos = PosWithOffset(rightHand ? rightHandTransform : leftHandTransform, rightHand ? rightHandOffset : leftHandOffset);
            Vector3 toHead = pos - headCollider.transform.position;
            return toHead.magnitude < maxArmLength ? pos : headCollider.transform.position + toHead.normalized * maxArmLength;
        }

        Vector3 PosWithOffset(Transform t, Vector3 off) => t.position + t.rotation * off;

        void VRLocomotion()
        {
            bool lCol = false, rCol = false;
            Vector3 finalPos, rbMove = Vector3.zero, firstIterL = Vector3.zero, firstIterR = Vector3.zero;
            RaycastHit hit;
            Vector3 gravityMove = GetGravityMoveDelta();

            bodyCollider.transform.eulerAngles = new Vector3(0, headCollider.transform.eulerAngles.y, 0);

            Vector3 dist = CurHandPos() - lastLHandPos + gravityMove;
            if (IterColSphereCast(lastLHandPos, minRaycastDist, dist, 0.995f, out finalPos, true))
            {
                firstIterL = (wasLeftHandTouching ? lastLHandPos : finalPos) - CurHandPos();
                rb.velocity = Vector3.zero;
                lCol = true;
            }

            dist = CurHandPos(true) - lastRHandPos + gravityMove;
            if (IterColSphereCast(lastRHandPos, minRaycastDist, dist, 0.995f, out finalPos, true))
            {
                firstIterR = (wasRightHandTouching ? lastRHandPos : finalPos) - CurHandPos(true);
                rb.velocity = Vector3.zero;
                rCol = true;
            }

            if ((lCol || wasLeftHandTouching) && (rCol || wasRightHandTouching))
                rbMove = (firstIterL + firstIterR) / 2;
            else
                rbMove = firstIterL + firstIterR;

            if (IterColSphereCast(lastHeadPos, headCollider.radius, headCollider.transform.position + rbMove - lastHeadPos, 0.995f, out finalPos, false))
            {
                rbMove = finalPos - lastHeadPos;
                if (Physics.Raycast(lastHeadPos, headCollider.transform.position - lastHeadPos + rbMove, out hit, (headCollider.transform.position - lastHeadPos + rbMove).magnitude + headCollider.radius * 0.995f * 0.999f, locomotionEnabledLayers.value))
                    rbMove = lastHeadPos - headCollider.transform.position;
            }

            if (rbMove != Vector3.zero) transform.position += rbMove;
            lastHeadPos = headCollider.transform.position;

            dist = CurHandPos() - lastLHandPos;
            if (IterColSphereCast(lastLHandPos, minRaycastDist, dist, 0.995f, out finalPos, !((lCol || wasLeftHandTouching) && (rCol || wasRightHandTouching))))
            { lastLHandPos = finalPos; lCol = true; }
            else lastLHandPos = CurHandPos();

            dist = CurHandPos(true) - lastRHandPos;
            if (IterColSphereCast(lastRHandPos, minRaycastDist, dist, 0.995f, out finalPos, !((lCol || wasLeftHandTouching) && (rCol || wasRightHandTouching))))
            { lastRHandPos = finalPos; rCol = true; }
            else lastRHandPos = CurHandPos(true);

            StoreVels();

            if ((rCol || lCol) && !disableMovement && avgVel.magnitude > velocityLimit)
                rb.velocity = avgVel.magnitude * jumpMultiplier > maxJumpSpeed ? avgVel.normalized * maxJumpSpeed : jumpMultiplier * avgVel;

            if (lCol && (CurHandPos() - lastLHandPos).magnitude > unStickDistance && !Physics.SphereCast(headCollider.transform.position, minRaycastDist * 0.995f, CurHandPos() - headCollider.transform.position, out hit, (CurHandPos() - headCollider.transform.position).magnitude - minRaycastDist, locomotionEnabledLayers.value))
            { lastLHandPos = CurHandPos(); lCol = false; }

            if (rCol && (CurHandPos(true) - lastRHandPos).magnitude > unStickDistance && !Physics.SphereCast(headCollider.transform.position, minRaycastDist * 0.995f, CurHandPos(true) - headCollider.transform.position, out hit, (CurHandPos(true) - headCollider.transform.position).magnitude - minRaycastDist, locomotionEnabledLayers.value))
            { lastRHandPos = CurHandPos(true); rCol = false; }

            leftHandFollower.position = lastLHandPos;
            rightHandFollower.position = lastRHandPos;
            wasLeftHandTouching = lCol;
            wasRightHandTouching = rCol;

            SwimStroke();
        }

        bool IterColSphereCast(Vector3 start, float rad, Vector3 move, float prec, out Vector3 end, bool singleHand)
        {
            RaycastHit hit;
            if (ColSphereCast(start, rad * prec, move, prec, out end, out hit))
            {
                Vector3 firstPos = end;
                Vector3 moveProj = Vector3.ProjectOnPlane(start + move - firstPos, hit.normal) * 0.03f;
                if (ColSphereCast(end, rad, moveProj, prec * prec, out end, out hit)) return true;
                else if (ColSphereCast(moveProj + firstPos, rad, start + move - (moveProj + firstPos), prec * prec * prec, out end, out hit)) return true;
                else { end = firstPos; return true; }
            }
            else if (ColSphereCast(start, rad * prec * 0.66f, move.normalized * (move.magnitude + rad * prec * 0.34f), prec * 0.66f, out end, out hit))
            { end = start; return true; }
            else { end = Vector3.zero; return false; }
        }

        bool ColSphereCast(Vector3 start, float rad, Vector3 move, float prec, out Vector3 finalPos, out RaycastHit hit)
        {
            RaycastHit innerHit;
            if (Physics.SphereCast(start, rad * prec, move, out hit, move.magnitude + rad * (1 - prec), locomotionEnabledLayers.value))
            {
                finalPos = hit.point + hit.normal * rad;
                if (Physics.SphereCast(start, rad * prec * prec, finalPos - start, out innerHit, (finalPos - start).magnitude + rad * (1 - prec * prec), locomotionEnabledLayers.value))
                { finalPos = start + (finalPos - start).normalized * Mathf.Max(0, hit.distance - rad * (1f - prec * prec)); hit = innerHit; }
                else if (Physics.Raycast(start, finalPos - start, out innerHit, (finalPos - start).magnitude + rad * prec * prec * 0.999f, locomotionEnabledLayers.value))
                { finalPos = start; hit = innerHit; return true; }
                return true;
            }
            else if (Physics.Raycast(start, move, out hit, move.magnitude + rad * prec * 0.999f, locomotionEnabledLayers.value))
            { finalPos = start; return true; }
            else { finalPos = Vector3.zero; return false; }
        }

        void StoreVels()
        {
            velIndex = (velIndex + 1) % velocityHistorySize;
            Vector3 oldVel = velHistory[velIndex];
            curVel = (transform.position - lastPos) / Time.deltaTime;
            avgVel += (curVel - oldVel) / velocityHistorySize;
            velHistory[velIndex] = curVel;
            lastPos = transform.position;
        }

        public bool IsHandTouching(bool forLeft) => forLeft ? wasLeftHandTouching : wasRightHandTouching;
        public bool IsSwimming => isSwimming;
        public bool IsPCActive => pcActive;

        public void AddVelocity(Vector3 velocity) //yep, its more simple to do it like this then do it in every script.
        {
            if (pcActive)
                pcEextVel += velocity;
            else if (rb)
                rb.velocity += velocity;
        }

        public void Teleport(Transform target, bool tryAlignVelocity = false) // align velocity might not work corectly (as of testing it doent work at all)
        {
            if (!target)
                return;

            Quaternion rotationDelta = target.rotation * Quaternion.Inverse(transform.rotation);

            if (rb)
            {
                Vector3 nextVelocity = tryAlignVelocity ? rotationDelta * rb.velocity : Vector3.zero;
                Vector3 nextAngularVelocity = tryAlignVelocity ? rotationDelta * rb.angularVelocity : Vector3.zero;

                rb.velocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.position = target.position;
                rb.rotation = target.rotation;
                rb.velocity = nextVelocity;
                rb.angularVelocity = nextAngularVelocity;
            }
            else
            {
                transform.SetPositionAndRotation(target.position, target.rotation);
            }

            ResetLocoState();
        }

        void ResetLocoState()
        {
            SyncAnch();
            pendingAngle = 0f;
            processedX = 0f;
            turnCooldown = 0f;
            avgVel = Vector3.zero;
            curVel = Vector3.zero;
            velIndex = 0;
            if (velHistory == null || velHistory.Length != velocityHistorySize)
                velHistory = new Vector3[velocityHistorySize];
            else
                System.Array.Clear(velHistory, 0, velHistory.Length);
            lastPos = transform.position;
            lastRawLHandPos = PosWithOffset(leftHandTransform, leftHandOffset);
            lastRawRHandPos = PosWithOffset(rightHandTransform, rightHandOffset);
            pcEextVel = Vector3.MoveTowards(pcEextVel, Vector3.zero, 6 * Time.deltaTime);
        }

        void SyncAnch()
        {
            lastLHandPos = CurHandPos();
            lastRHandPos = CurHandPos(true);
            lastHeadPos = headCollider.transform.position;
            leftHandFollower.position = lastLHandPos;
            rightHandFollower.position = lastRHandPos;
            wasLeftHandTouching = false;
            wasRightHandTouching = false;
        }

        Vector3 GetGravityMoveDelta()
        {
            return Physics.gravity * (isSwimming ? swimGravityMultiplier : 1f) * 2f * Time.deltaTime * Time.deltaTime;
        }

        void CheckSwimming()
        {
            Vector3 bodyCenter = bodyCollider ? bodyCollider.bounds.center : transform.position;
            Vector3 headCenter = headCollider ? headCollider.transform.position : transform.position;
            isSwimming = Physics.CheckSphere(bodyCenter, .35f, swimmingLayers, QueryTriggerInteraction.Collide) ||
                         Physics.CheckSphere(headCenter, .35f, swimmingLayers, QueryTriggerInteraction.Collide);

            if (rb && cachedGravity)
                rb.useGravity = !isSwimming && origUseGrav;
        }

        void SwimStroke()
        {
            if (!rb || !isSwimming)
            {
                lastRawLHandPos = PosWithOffset(leftHandTransform, leftHandOffset);
                lastRawRHandPos = PosWithOffset(rightHandTransform, rightHandOffset);
                return;
            }

            Vector3 currentLHandPos = PosWithOffset(leftHandTransform, leftHandOffset);
            Vector3 currentRHandPos = PosWithOffset(rightHandTransform, rightHandOffset);
            float deltaTime = Mathf.Max(Time.deltaTime, 0.0001f);

            Vector3 leftVelocity = (currentLHandPos - lastRawLHandPos) / deltaTime;
            Vector3 rightVelocity = (currentRHandPos - lastRawRHandPos) / deltaTime;
            Vector3 swimVelocity = (leftVelocity + rightVelocity) * 0.5f * swimStrokeMultiplier;

            if (leftVelocity.magnitude > minStrokeSpeed || rightVelocity.magnitude > minStrokeSpeed)
            {
                rb.AddForce(-swimVelocity, ForceMode.Acceleration);
                if (rb.velocity.magnitude > maxSpeed)
                    rb.velocity = rb.velocity.normalized * maxSpeed;
            }

            lastRawLHandPos = currentLHandPos;
            lastRawRHandPos = currentRHandPos;
        }

        void Turn()
        {
            turnCooldown -= Time.deltaTime;

            float lx = PrismInputs.ThumbstickAxis(PrismHand.Left).x;
            float rx = PrismInputs.ThumbstickAxis(PrismHand.Right).x;

            if (turnMode == TurnMode.Snap)
            {
                bool lA = Mathf.Abs(lx) >= snapDeadzone;
                bool rA = Mathf.Abs(rx) >= snapDeadzone;
                switch (turnController)
                {
                    case ControllerChoice.Left: HandleSnap(lA, lx); break;
                    case ControllerChoice.Right: HandleSnap(rA, rx); break;
                }
            }
            else
            {
                float raw = turnController switch
                {
                    ControllerChoice.Left => lx,
                    ControllerChoice.Right => rx,
                    _ => Mathf.Abs(lx) >= Mathf.Abs(rx) ? lx : rx
                };

                if (Mathf.Abs(raw) < smoothDeadzone) raw = 0f;

                if (raw == 0f)
                {
                    processedX = 0f;
                }
                else
                {
                    float sign = Mathf.Sign(raw);
                    float mag = Mathf.Pow(Mathf.Abs(raw), responseCurve) * sensitivityMultiplier;
                    processedX = sign * Mathf.Clamp01(mag);
                }

                if (!rb && Mathf.Abs(processedX) > 0f)
                    ApplyRotationTrans(processedX * smoothSpeed * Time.deltaTime);
            }
        }

        void FixedTurn()
        {
            if (turnMode == TurnMode.Smooth && Mathf.Abs(processedX) > 0f)
                ApplyRotationRB(processedX * smoothSpeed * Time.fixedDeltaTime);

            if (turnMode == TurnMode.Snap && Mathf.Abs(pendingAngle) > 0.0001f)
            {
                float angle = pendingAngle;
                pendingAngle = 0f;

                var q = Quaternion.Euler(0f, angle, 0f);
                var pivot = headCollider.transform.position;
                var newPos = pivot + q * (rb.position - pivot);
                var newRot = Quaternion.Euler(0f, (q * rb.rotation).eulerAngles.y, 0f);

                Save();
                rb.MovePosition(newPos);
                rb.MoveRotation(newRot);
                StartCoroutine(RestoreAfter(.12f));
            }
        }

        void HandleSnap(bool active, float x)
        {
            if (active && turnCooldown <= 0f) { QueueSnap(Mathf.Sign(x)); turnCooldown = snapCooldown; }
        }

        void QueueSnap(float dir)
        {
            float angle = snapAngle * dir;
            if (!rb)
            {
                ApplyInstantSnap(angle);
            }
            else
            {
                pendingAngle += angle;
            }
        }

        void ApplyInstantSnap(float angle)
        {
            var pivot = headCollider.transform.position;
            transform.GetPositionAndRotation(out var pos, out var rot);
            var q = Quaternion.Euler(0f, angle, 0f);
            transform.SetPositionAndRotation(pivot + q * (pos - pivot), Quaternion.Euler(0f, (q * rot).eulerAngles.y, 0f));
        }

        void ApplyRotationRB(float yaw)
        {
            var pivot = headCollider.transform.position;
            var q = Quaternion.Euler(0f, yaw, 0f);
            rb.MovePosition(pivot + q * (rb.position - pivot));
            rb.MoveRotation(Quaternion.Euler(0f, (q * rb.rotation).eulerAngles.y, 0f));
        }

        void ApplyRotationTrans(float yaw)
        {
            var pivot = headCollider.transform.position;
            transform.GetPositionAndRotation(out var pos, out var rot);
            var q = Quaternion.Euler(0f, yaw, 0f);
            transform.SetPositionAndRotation(pivot + q * (pos - pivot), Quaternion.Euler(0f, (q * rot).eulerAngles.y, 0f));
        }

        void Save()
        {
            savedVel = rb.velocity;
            savedAngVel = rb.angularVelocity;
            if (!constraintsSaved) { savedConstraints = rb.constraints; constraintsSaved = true; }
            rb.constraints = savedConstraints | RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationY | RigidbodyConstraints.FreezeRotationZ;
        }

        IEnumerator RestoreAfter(float delay)
        {
            yield return new WaitForSeconds(delay);
            if (!rb) yield break;
            if (constraintsSaved) { rb.constraints = savedConstraints; constraintsSaved = false; }
            rb.velocity = savedVel;
            rb.angularVelocity = savedAngVel;
        }

        void PCLocomotion()
        {
            if(!Application.isFocused||desktopInputBlocked){if(rb)rb.velocity=new Vector3(0,rb.velocity.y,0);return;}
            pcYaw += Input.GetAxis("Mouse X") * pcMouseSensitivity;
            pcPitch = Mathf.Clamp(pcPitch - Input.GetAxis("Mouse Y") * pcMouseSensitivity, -80f, 80f);

            if (headCollider.transform) headCollider.transform.localEulerAngles = new Vector3(pcPitch, 0f, 0f);
            transform.eulerAngles = new Vector3(0f, pcYaw, 0f);
            if(bodyCollider)bodyCollider.transform.SetPositionAndRotation(headCollider.transform.position-Vector3.up*bodyCollider.height*.5f,Quaternion.Euler(0,pcYaw,0));

            if (Input.GetMouseButtonDown(0))
                Interact();

            float speed = pcMoveSpeed * (Input.GetKey(KeyCode.LeftShift) ? pcSprintMultiplier : 1f);
            Vector3 planarInput = new Vector3(Input.GetAxisRaw("Horizontal"), 0f, Input.GetAxisRaw("Vertical"));
            float verticalInput = 0f;

            if (isSwimming)
            {
                if (Input.GetKey(KeyCode.Space))
                    verticalInput += 1f;
                if (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.C))
                    verticalInput -= 1f;
            }

            Vector3 move = isSwimming
                ? GetPCSwimMove(planarInput, verticalInput) * speed
                : transform.TransformDirection(planarInput.normalized) * speed;

            if (rb)
            {
                if (isSwimming)
                {
                    bool hasPlanarInput = planarInput.sqrMagnitude > 0.001f;
                    bool hasVerticalInput = Mathf.Abs(verticalInput) > 0.001f;
                    Vector3 currentVelocity = rb.velocity;

                    rb.velocity = new Vector3(
                        (hasPlanarInput ? move.x : 0f) + pcEextVel.x,
                        (hasVerticalInput ? move.y : currentVelocity.y) + pcEextVel.y,
                        (hasPlanarInput ? move.z : 0f) + pcEextVel.z
                    );
                }
                else
                {
                    rb.velocity = new Vector3(move.x + pcEextVel.x, rb.velocity.y + pcEextVel.y, move.z + pcEextVel.z);
                    bool grounded = Physics.Raycast(transform.position, Vector3.down, 1.25f, locomotionEnabledLayers);
                    if (Input.GetKeyDown(KeyCode.Space) && grounded)
                        rb.velocity = new Vector3(rb.velocity.x, pcJumpForce, rb.velocity.z);
                }
            }
            else
            {
                transform.position += (move + pcEextVel) * Time.deltaTime;
                if (!isSwimming && Input.GetKeyDown(KeyCode.Space)) transform.position += Vector3.up * 0.5f;
            }

            pcEextVel = Vector3.MoveTowards(pcEextVel, Vector3.zero, 6 * Time.deltaTime);
        }

        Vector3 GetPCSwimMove(Vector3 planarInput, float verticalInput)
        {
            Transform reference = headCollider ? headCollider.transform : transform;
            Vector3 input = new Vector3(planarInput.x, verticalInput, planarInput.z);
            Vector3 move = reference.TransformDirection(input);
            return move.sqrMagnitude > 1f ? move.normalized : move;
        }

        void Interact()
        {
            if (TryGetButton(out AylynButton button))
            {
                button.OnPress();
            }
        }

        void CheckForButton() //workes but not perfectly. might make it better later
        {
            AylynButton nextButton = null;

            if (TryGetButton(out AylynButton button))
                nextButton = button;

            if (lookedAtButton == nextButton)
                return;

            if (lookedAtButton)
                lookedAtButton.SetLookedAt(false);

            lookedAtButton = nextButton;

            if (lookedAtButton)
                lookedAtButton.SetLookedAt(true);
        }

        bool TryGetButton(out AylynButton button)
        {
            Ray ray = new Ray(headCollider.transform.position, headCollider.transform.forward);
            if (Physics.Raycast(ray, out RaycastHit hit, buttonInteractDistance))
            {
                button = hit.collider.GetComponent<AylynButton>();
                if (!button)
                    button = hit.collider.GetComponentInParent<AylynButton>();

                return button;
            }

            button = null;
            return false;
        }

        void SetPCActive(bool value)
        {
            pcActive = value;
            Cursor.lockState = pcActive ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !pcActive;
            disableMovement = pcActive;
            if (pcActive)
            {
                pcYaw = transform.eulerAngles.y;
                pcPitch = headCollider.transform ? NormalizePitch(headCollider.transform.localEulerAngles.x) : 0f;
            }
            else if (rb)
            {
                rb.velocity = new Vector3(0f, rb.velocity.y, 0f);
            }

            ResetLocoState();
        }

        float NormalizePitch(float angle)
        {
            return angle > 180f ? angle - 360f : angle;
        }
    }
}

/*

────────────────────────────────────────────────────
Prism License © 2026
────────────────────────────────────────────────────
This script was created by the Prism Development Team.

Developers:
- Keo.CS – Modified UMLM (https://prism-gt.vercel.app/releases/UMLM/UMLM) and added for features
- Zalven - Gave the fixed version of the XR turning that fixes jitter and slow turning

Terms of Use: This script may be used and modified for projects or personal use without restriction.
Redistributing, selling, or claiming this script as your own is prohibited.

The file's credit for "Prism" and the listed developers must be preserved. It is strictly forbidden to distribute or resell without authorization.

This license applies to all Prism scripts unless stated otherwise.
────────────────────────────────────────────────────

*/




