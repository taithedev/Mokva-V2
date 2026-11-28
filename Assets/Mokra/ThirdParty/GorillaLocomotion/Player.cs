namespace GorillaLocomotion
{
    using UnityEngine;

    [DefaultExecutionOrder(-50)]
    [RequireComponent(typeof(Rigidbody))]
    public class Player : MonoBehaviour
    {
        private static Player _instance;

        public static Player Instance { get { return _instance; } }

        public SphereCollider headCollider;
        public CapsuleCollider bodyCollider;

        public Transform leftHandFollower;
        public Transform rightHandFollower;

        public Transform rightHandTransform;
        public Transform leftHandTransform;

        private Vector3 lastLeftHandPosition;
        private Vector3 lastRightHandPosition;
        private Vector3 lastHeadPosition;

        private Rigidbody playerRigidBody;

        public int velocityHistorySize;
        public float maxArmLength = 1.5f;
        public float unStickDistance = .65f;
        [Min(.01f)] public float contactSkin = .005f;
        [Range(.03f,.2f)] public float momentumWindow = .085f;
        [Min(.1f)] public float maxCorrectionSpeed = 9f;
        [Min(.1f)] public float maxHeadCorrectionSpeed = 5f;
        public Vector3 LeftContactPosition => lastLeftHandPosition;
        public Vector3 RightContactPosition => lastRightHandPosition;

        public float velocityLimit;
        public float maxJumpSpeed;
        public float jumpMultiplier;
        public float minimumRaycastDistance = 0.05f;
        public float defaultSlideFactor = 0.03f;
        public float defaultPrecision = 0.995f;

        private Vector3[] velocityHistory;
        private int velocityIndex;
        private Vector3 currentVelocity;
        private Vector3 denormalizedVelocityAverage;
        private bool jumpHandIsLeft;
        private Vector3 lastPosition;

        public Vector3 rightHandOffset;
        public Vector3 leftHandOffset;

        public LayerMask locomotionEnabledLayers;

        public bool wasLeftHandTouching;
        public bool wasRightHandTouching;

        public bool disableMovement = false;

        private void OnDestroy() { if (_instance == this) _instance = null; }
        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(this);
                return;
            }
            else
            {
                _instance = this;
            }
            if (headCollider && bodyCollider && leftHandFollower && rightHandFollower) InitializeValues();
            else enabled = false;
        }

        public void InitializeValues()
        {
            playerRigidBody = GetComponent<Rigidbody>();
            if (!playerRigidBody || !headCollider || !bodyCollider || !leftHandFollower || !rightHandFollower || !leftHandTransform || !rightHandTransform) { enabled = false; return; }
            velocityHistorySize = Mathf.Clamp(velocityHistorySize, 1, 60);
            if (velocityHistory == null || velocityHistory.Length != velocityHistorySize) velocityHistory = new Vector3[velocityHistorySize];
            else System.Array.Clear(velocityHistory, 0, velocityHistory.Length);
            denormalizedVelocityAverage = Vector3.zero;
            wasLeftHandTouching = wasRightHandTouching = false;
            lastLeftHandPosition = CurrentLeftHandPosition();
            lastRightHandPosition = CurrentRightHandPosition();
            leftHandFollower.position = lastLeftHandPosition;
            rightHandFollower.position = lastRightHandPosition;
            lastHeadPosition = headCollider.transform.position;
            velocityIndex = 0;
            lastPosition = transform.position;
        }

        private Vector3 CurrentLeftHandPosition()
        {
            if ((PositionWithOffset(leftHandTransform, leftHandOffset) - headCollider.transform.position).magnitude < maxArmLength)
            {
                return PositionWithOffset(leftHandTransform, leftHandOffset);
            }
            else
            {
                return headCollider.transform.position + (PositionWithOffset(leftHandTransform, leftHandOffset) - headCollider.transform.position).normalized * maxArmLength;
            }
        }

        private Vector3 CurrentRightHandPosition()
        {
            if ((PositionWithOffset(rightHandTransform, rightHandOffset) - headCollider.transform.position).magnitude < maxArmLength)
            {
                return PositionWithOffset(rightHandTransform, rightHandOffset);
            }
            else
            {
                return headCollider.transform.position + (PositionWithOffset(rightHandTransform, rightHandOffset) - headCollider.transform.position).normalized * maxArmLength;
            }
        }

        private Vector3 PositionWithOffset(Transform transformToModify, Vector3 offsetVector)
        {
            return transformToModify.position + transformToModify.rotation * offsetVector;
        }

        private void Update()
        {
            if (Time.deltaTime <= 0f || velocityHistory == null || !playerRigidBody) return;
            if (disableMovement) { playerRigidBody.velocity=Vector3.zero; InitializeValues(); return; }
            if (Time.deltaTime > .12f) { playerRigidBody.velocity=Vector3.zero; InitializeValues(); return; }
            float dt=Mathf.Min(Time.deltaTime,.05f);
            bool leftHandColliding = false;
            bool rightHandColliding = false;
            Vector3 finalPosition;
            Vector3 rigidBodyMovement = Vector3.zero;
            Vector3 firstIterationLeftHand = Vector3.zero;
            Vector3 firstIterationRightHand = Vector3.zero;
            RaycastHit hitInfo;

            if (bodyCollider.transform != transform) bodyCollider.transform.eulerAngles = new Vector3(0, headCollider.transform.eulerAngles.y, 0);


            Vector3 distanceTraveled = CurrentLeftHandPosition() - lastLeftHandPosition + Vector3.down * 2f * 9.8f * Mathf.Min(dt, .033f) * Mathf.Min(dt, .033f);

            if (IterativeCollisionSphereCast(lastLeftHandPosition, minimumRaycastDistance, distanceTraveled, defaultPrecision, out finalPosition, true))
            {

                if (wasLeftHandTouching)
                {
                    firstIterationLeftHand = lastLeftHandPosition - CurrentLeftHandPosition();
                }
                else
                {
                    firstIterationLeftHand = finalPosition - CurrentLeftHandPosition();
                }
                playerRigidBody.velocity = Vector3.zero;

                leftHandColliding = true;
            }


            distanceTraveled = CurrentRightHandPosition() - lastRightHandPosition + Vector3.down * 2f * 9.8f * Mathf.Min(dt, .033f) * Mathf.Min(dt, .033f);

            if (IterativeCollisionSphereCast(lastRightHandPosition, minimumRaycastDistance, distanceTraveled, defaultPrecision, out finalPosition, true))
            {
                if (wasRightHandTouching)
                {
                    firstIterationRightHand = lastRightHandPosition - CurrentRightHandPosition();
                }
                else
                {
                    firstIterationRightHand = finalPosition - CurrentRightHandPosition();
                }

                playerRigidBody.velocity = Vector3.zero;

                rightHandColliding = true;
            }


            if (leftHandColliding && rightHandColliding)
            {

                rigidBodyMovement = (firstIterationLeftHand + firstIterationRightHand) / 2;
            }
            else
            {
                rigidBodyMovement = firstIterationLeftHand + firstIterationRightHand;
            }


            rigidBodyMovement=Vector3.ClampMagnitude(rigidBodyMovement,maxCorrectionSpeed*dt);
            Vector3 headNow=headCollider.transform.position;
            Vector3 intendedHead=headNow+rigidBodyMovement;
            if (IterativeCollisionSphereCast(lastHeadPosition, headCollider.radius, intendedHead-lastHeadPosition, defaultPrecision, out finalPosition, false))
            {
                Vector3 correction=finalPosition-headNow;
                rigidBodyMovement=Vector3.ClampMagnitude(correction,maxHeadCorrectionSpeed*dt);
            }
            if (rigidBodyMovement.sqrMagnitude > .00000001f)
            {
                rigidBodyMovement = LimitBodyMovement(rigidBodyMovement);
                transform.position += rigidBodyMovement;
                Physics.SyncTransforms();
            }

            lastHeadPosition = headCollider.transform.position;


            distanceTraveled = CurrentLeftHandPosition() - lastLeftHandPosition;

            if (IterativeCollisionSphereCast(lastLeftHandPosition, minimumRaycastDistance, distanceTraveled, defaultPrecision, out finalPosition, !((leftHandColliding || wasLeftHandTouching) && (rightHandColliding || wasRightHandTouching))))
            {
                lastLeftHandPosition = finalPosition;
                leftHandColliding = true;
            }
            else
            {
                lastLeftHandPosition = CurrentLeftHandPosition();
            }


            distanceTraveled = CurrentRightHandPosition() - lastRightHandPosition;

            if (IterativeCollisionSphereCast(lastRightHandPosition, minimumRaycastDistance, distanceTraveled, defaultPrecision, out finalPosition, !((leftHandColliding || wasLeftHandTouching) && (rightHandColliding || wasRightHandTouching))))
            {
                lastRightHandPosition = finalPosition;
                rightHandColliding = true;
            }
            else
            {
                lastRightHandPosition = CurrentRightHandPosition();
            }

            StoreVelocities(rigidBodyMovement, leftHandColliding || rightHandColliding, dt);

            if ((rightHandColliding || leftHandColliding) && !disableMovement)
            {
                if (denormalizedVelocityAverage.magnitude > velocityLimit)
                {
                    if (denormalizedVelocityAverage.magnitude * jumpMultiplier > maxJumpSpeed)
                    {
                        playerRigidBody.velocity = denormalizedVelocityAverage.normalized * maxJumpSpeed;
                    }
                    else
                    {
                        playerRigidBody.velocity = jumpMultiplier * denormalizedVelocityAverage;
                    }
                }
            }


            if (leftHandColliding && (CurrentLeftHandPosition() - lastLeftHandPosition).magnitude > unStickDistance && !Physics.SphereCast(headCollider.transform.position, minimumRaycastDistance * defaultPrecision, CurrentLeftHandPosition() - headCollider.transform.position, out hitInfo, (CurrentLeftHandPosition() - headCollider.transform.position).magnitude - minimumRaycastDistance, locomotionEnabledLayers.value, QueryTriggerInteraction.Ignore))
            {
                lastLeftHandPosition = CurrentLeftHandPosition();
                leftHandColliding = false;
            }


            if (rightHandColliding && (CurrentRightHandPosition() - lastRightHandPosition).magnitude > unStickDistance && !Physics.SphereCast(headCollider.transform.position, minimumRaycastDistance * defaultPrecision, CurrentRightHandPosition() - headCollider.transform.position, out hitInfo, (CurrentRightHandPosition() - headCollider.transform.position).magnitude - minimumRaycastDistance, locomotionEnabledLayers.value, QueryTriggerInteraction.Ignore))
            {
                lastRightHandPosition = CurrentRightHandPosition();
                rightHandColliding = false;
            }

            leftHandFollower.position = lastLeftHandPosition;
            rightHandFollower.position = lastRightHandPosition;

            wasLeftHandTouching = leftHandColliding;
            wasRightHandTouching = rightHandColliding;
        }

        private bool IterativeCollisionSphereCast(Vector3 startPosition, float sphereRadius, Vector3 movementVector, float precision, out Vector3 endPosition, bool singleHand)
        {
            RaycastHit hitInfo;
            Vector3 movementToProjectedAboveCollisionPlane;
            Surface gorillaSurface;
            float slipPercentage;

            if (CollisionsSphereCast(startPosition, sphereRadius * precision, movementVector, precision, out endPosition, out hitInfo))
            {


                Vector3 firstPosition = endPosition;
                gorillaSurface = hitInfo.collider.GetComponent<Surface>();
                slipPercentage = gorillaSurface != null ? Mathf.Clamp01(gorillaSurface.slipPercentage) : (!singleHand ? defaultSlideFactor : 0.001f);
                movementToProjectedAboveCollisionPlane = Vector3.ProjectOnPlane(startPosition + movementVector - firstPosition, hitInfo.normal) * slipPercentage;
                if (CollisionsSphereCast(endPosition, sphereRadius, movementToProjectedAboveCollisionPlane, precision * precision, out endPosition, out hitInfo))
                {

                    return true;
                }

                else if (CollisionsSphereCast(movementToProjectedAboveCollisionPlane + firstPosition, sphereRadius, startPosition + movementVector - (movementToProjectedAboveCollisionPlane + firstPosition), precision * precision * precision, out endPosition, out hitInfo))
                {

                    return true;
                }
                else
                {

                    endPosition = firstPosition;
                    return true;
                }
            }

            else if (CollisionsSphereCast(startPosition, sphereRadius * precision * 0.66f, movementVector.normalized * (movementVector.magnitude + sphereRadius * precision * 0.34f), precision * 0.66f, out endPosition, out hitInfo))
            {
                endPosition = startPosition;
                return true;
            } else
            {
                endPosition = Vector3.zero;
                return false;
            }
        }

        private bool CollisionsSphereCast(Vector3 startPosition, float sphereRadius, Vector3 movementVector, float precision, out Vector3 finalPosition, out RaycastHit hitInfo)
        {



            RaycastHit innerHit;
            if (movementVector.sqrMagnitude < 1e-10f) { finalPosition = startPosition; hitInfo = default; return false; }
            if (Physics.SphereCast(startPosition, sphereRadius * precision, movementVector, out hitInfo, movementVector.magnitude + sphereRadius * (1 - precision), locomotionEnabledLayers.value, QueryTriggerInteraction.Ignore))
            {

                finalPosition = hitInfo.point + hitInfo.normal * sphereRadius;

                if (Physics.SphereCast(startPosition, sphereRadius * precision * precision, finalPosition - startPosition, out innerHit, (finalPosition - startPosition).magnitude + sphereRadius * (1 - precision * precision), locomotionEnabledLayers.value, QueryTriggerInteraction.Ignore))
                {
                    finalPosition = startPosition + (finalPosition - startPosition).normalized * Mathf.Max(0, innerHit.distance - sphereRadius * (1f - precision * precision));
                    hitInfo = innerHit;
                }

                else if (Physics.Raycast(startPosition, finalPosition - startPosition, out innerHit, (finalPosition - startPosition).magnitude + sphereRadius * precision * precision * 0.999f, locomotionEnabledLayers.value, QueryTriggerInteraction.Ignore))
                {
                    finalPosition = startPosition;
                    hitInfo = innerHit;
                    return true;
                }
                return true;
            }

            else if (Physics.Raycast(startPosition, movementVector, out hitInfo, movementVector.magnitude + sphereRadius * precision * 0.999f, locomotionEnabledLayers.value, QueryTriggerInteraction.Ignore))
            {
                finalPosition = startPosition;
                return true;
            }
            else
            {
                finalPosition = Vector3.zero;
                return false;
            }
        }

        private Vector3 LimitBodyMovement(Vector3 motion)
        {
            float distance = motion.magnitude;
            if (distance < .0001f) return motion;
            Vector3 center = bodyCollider.transform.TransformPoint(bodyCollider.center);
            float radius = bodyCollider.radius * .94f;
            float half = Mathf.Max(0f, bodyCollider.height * .5f - bodyCollider.radius);
            Vector3 axis = bodyCollider.transform.up * half;
            if (Physics.CapsuleCast(center + axis, center - axis, radius, motion / distance, out RaycastHit hit, distance, locomotionEnabledLayers, QueryTriggerInteraction.Ignore))
            {
                Vector3 first=motion.normalized*Mathf.Max(0f,hit.distance-contactSkin);
                Vector3 slide=Vector3.ProjectOnPlane(motion-first,hit.normal);
                float slideDistance=slide.magnitude;
                if(slideDistance<.0001f)return first;
                if(Physics.CapsuleCast(center+axis+first,center-axis+first,radius,slide/slideDistance,out RaycastHit sideHit,slideDistance,locomotionEnabledLayers,QueryTriggerInteraction.Ignore))
                    slide=slide.normalized*Mathf.Max(0,sideHit.distance-contactSkin);
                return first+slide;
            }
            return motion;
        }

        public bool IsHandTouching(bool forLeftHand)
        {
            if (forLeftHand)
            {
                return wasLeftHandTouching;
            }
            else
            {
                return wasRightHandTouching;
            }
        }

        public void Turn(float degrees)
        {
            if (!headCollider || !playerRigidBody) return;
            Vector3 pivot = headCollider.transform.position;
            Quaternion rotation = Quaternion.AngleAxis(degrees, Vector3.up);
            Vector3 displacement = pivot + rotation * (transform.position - pivot) - transform.position;
            if ((LimitBodyMovement(displacement) - displacement).sqrMagnitude > .0001f) return;
            transform.RotateAround(pivot, Vector3.up, degrees);
            Physics.SyncTransforms();
            playerRigidBody.velocity = rotation * playerRigidBody.velocity;
            InitializeValues();
        }

        private void StoreVelocities(Vector3 motion,bool contact,float dt)
        {
            currentVelocity=contact?Vector3.ClampMagnitude(motion/Mathf.Max(.001f,dt),Mathf.Max(1f,maxJumpSpeed*2f)):Vector3.zero;
            float blend=1-Mathf.Exp(-dt/Mathf.Max(.03f,momentumWindow));
            denormalizedVelocityAverage=Vector3.Lerp(denormalizedVelocityAverage,currentVelocity,blend);
            velocityIndex=(velocityIndex+1)%velocityHistory.Length;
            velocityHistory[velocityIndex]=currentVelocity;
            lastPosition=transform.position;
        }
    }
}
