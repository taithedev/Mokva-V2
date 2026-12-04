/*
I really quick wanted to say sorry for adding 3 spaces after every section. Visual code just had really weird spacing and it was not visible in the slightest.
*/

namespace Prism.Locomotion.AYLYN
{
    using Prism.Framework.Inputs;
    using UnityEngine;
    using Input = Prism.Locomotion.AYLYN.AylynInput;
    using Prism.Locomotion.AYLYN.Components;

    [DefaultExecutionOrder(0), DisallowMultipleComponent, RequireComponent(typeof(Rigidbody))]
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

        [Header("Contact stability")]
        [Tooltip("Set by the local XR tracking owner. Invalid tracking never drives locomotion.")]
        public bool trackingReady = true;
        [Tooltip("Head tracking keeps gravity active when a controller temporarily disconnects.")] public bool headTrackingReady = true;
        [Range(.03f, .2f)] public float momentumWindow = .08f;
        [Min(.1f)] public float maxCorrectionSpeed = 8f;
        [Range(0, 1)] public float defaultSurfaceFriction = .95f;
        [Range(.001f, .02f)] public float contactSkin = .003f;
        [Min(.1f)] public float maximumTrackingStep = .65f;
        public bool bodyFollowHead = true;
        [Range(.2f, 1f)] public float minimumBodyHeight = .35f;
        [Range(1f, 2.2f)] public float maximumBodyHeight = 1.8f;
        public Collider LeftContactCollider { get; private set; }
        public Collider RightContactCollider { get; private set; }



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

        Mokra.MokraXRTracking trackingOwner;
        bool XRActive => trackingOwner ? trackingOwner.VRActive : UnityEngine.XR.XRSettings.isDeviceActive;
        Rigidbody rb;
        Vector3 lastLHandPos, lastRHandPos, lastHeadPos, lastPos;
        Vector3 curVel, avgVel;
        public bool wasLeftHandTouching, wasRightHandTouching;

        float turnCooldown;
        float pendingAngle;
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
        bool initialized, trackingWasReady, focused = true, paused;
        Vector3 previousHeadLocal, previousLeftLocal, previousRightLocal;
        readonly RaycastHit[] castHits = new RaycastHit[32];
        readonly Collider[] overlapHits = new Collider[32];
        readonly Vector3[] momentumDeltas = new Vector3[64];
        readonly float[] momentumTimes = new float[64];
        int momentumStart, momentumCount;
        float momentumDuration;
        Vector3 momentumDisplacement;
        SphereCollider overlapProbe;
        Collider lastCastCollider;
        bool recoveredOverlap;
        float configuredBodyRadius;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetInstance() { _instance = null; }

        void Awake()
        {
            if (_instance && _instance != this) {
                Debug.LogError("Only one local Aylyn locomotion may be active. Disabled duplicate component; the player model was preserved.", this);
                enabled = false; return;
            }
            _instance = this;
            trackingOwner=GetComponent<Mokra.MokraXRTracking>();
            InitializeValues();
        }

        public void InitializeValues()
        {
            rb = GetComponent<Rigidbody>();
            if (rb && !cachedGravity)
            {
                origUseGrav = rb.useGravity;
                cachedGravity = true;
            }
            velocityHistorySize = Mathf.Clamp(velocityHistorySize, 2, 64);
            initialized = rb && headCollider && bodyCollider && leftHandFollower && rightHandFollower && leftHandTransform && rightHandTransform;
            if (!initialized) return;
            if (configuredBodyRadius <= 0) configuredBodyRadius=bodyCollider.radius;
            // Unity 2022 requires an enabled native shape for ComputePenetration.
            // This isolated trigger is only a query shape, never a physical player collider.
            if (!overlapProbe && Application.isPlaying) {
                var probe = new GameObject("Aylyn overlap query");
                probe.hideFlags = HideFlags.HideAndDontSave;
                probe.layer = 2; // Ignore Raycast; setup also excludes it from locomotion layers.
                // Keep unit scale, independent of artist scaling on the player hierarchy.
                probe.transform.SetPositionAndRotation(new Vector3(100000,100000,100000), Quaternion.identity);
                overlapProbe = probe.AddComponent<SphereCollider>();
                overlapProbe.isTrigger = true;
                overlapProbe.enabled = true;
            }
            FollowBody();
            ResetLocoState();
        }

        public void SynchronizeTrackingState(){InitializeValues();pcYaw=transform.eulerAngles.y;if(headCollider)pcPitch=NormalizePitch(headCollider.transform.localEulerAngles.x);}
        void Start(){if (!initialized) { Debug.LogError("Aylyn requires a Rigidbody, head sphere, body capsule, two tracked controller transforms and two separate contact followers. Run Mokra locomotion setup.", this); enabled=false; return; } SetPCActive(!XRActive);}
        void Update()
        {
            if (!initialized) return;
            CheckSwimming();

            bool desktop=!XRActive;
            if(desktop!=pcActive)SetPCActive(desktop);
            if(desktop){bool menu=desktopInputBlocked;Cursor.lockState=menu?CursorLockMode.None:CursorLockMode.Locked;Cursor.visible=menu;}

            if (pcActive) PCLocomotion();
            else if (trackingReady && focused && !paused && turnMode != TurnMode.None) Turn();

            if(!XRActive)CheckForButton();
        }

        void LateUpdate()
        {
            if (!initialized || pcActive) return;
            bool ready = trackingReady && focused && !paused && Time.deltaTime > 0f && Time.deltaTime <= .12f;
            if (!ready) {
                if (trackingWasReady) { rb.velocity=Vector3.zero; rb.angularVelocity=Vector3.zero; ResetLocoState(); }
                trackingWasReady=false; return;
            }
            if (!trackingWasReady || TrackingDiscontinuity()) {
                rb.velocity=new Vector3(0, Mathf.Min(0,rb.velocity.y), 0); rb.angularVelocity=Vector3.zero; ResetLocoState();
                trackingWasReady=true; return;
            }
            VRLocomotion();
            CaptureTrackingLocals();
        }

        void FixedUpdate()
        {
            CheckSwimming();
            if (!initialized) return;
            if (!pcActive && trackingReady && focused && !paused) FixedTurn();

            if (!rb || !isSwimming || (!pcActive && (!trackingReady || !focused || paused)))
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
            float dt = Mathf.Min(Time.deltaTime, .05f);
            Vector3 left = CurHandPos(), right = CurHandPos(true), head = headCollider.transform.position;
            bool hadContact = wasLeftHandTouching || wasRightHandTouching;
            Vector3 previousVelocity = rb.velocity;
            recoveredOverlap = false;
            Vector3 gravityMove = GetGravityMoveDelta();
            Vector3 leftMove=Vector3.zero, rightMove=Vector3.zero;
            bool leftContact = IterColSphereCast(lastLHandPos, minRaycastDist, left-lastLHandPos+gravityMove, .995f, out var leftEnd, true);
            LeftContactCollider = leftContact ? lastCastCollider : null;
            if (leftContact) leftMove=leftEnd-left;
            bool rightContact = IterColSphereCast(lastRHandPos, minRaycastDist, right-lastRHandPos+gravityMove, .995f, out var rightEnd, true);
            RightContactCollider = rightContact ? lastCastCollider : null;
            if (rightContact) rightMove=rightEnd-right;
            Vector3 correction = leftContact && rightContact ? (leftMove+rightMove)*.5f : leftMove+rightMove;
            if (disableMovement) correction=Vector3.zero;
            correction=Vector3.ClampMagnitude(correction,maxCorrectionSpeed*dt);
            // Head collision includes room-scale movement; it cannot clip through thin walls.
            if (IterColSphereCast(lastHeadPos, HeadRadius(), head+correction-lastHeadPos, .995f, out var headEnd, false))
                correction=Vector3.ClampMagnitude(headEnd-head,maxCorrectionSpeed*dt);
            correction=LimitBodyMovement(correction);
            if (correction.sqrMagnitude>.00000001f) {
                transform.position+=correction;
                rb.position=transform.position;
            }
            FollowBody();
            lastHeadPos=headCollider.transform.position;
            left=CurHandPos(); right=CurHandPos(true);
            bool both=leftContact&&rightContact;
            if (IterColSphereCast(lastLHandPos,minRaycastDist,left-lastLHandPos,.995f,out leftEnd,!both)) {
                lastLHandPos=leftEnd; leftContact=true; LeftContactCollider=lastCastCollider;
            } else { lastLHandPos=left; }
            if (IterColSphereCast(lastRHandPos,minRaycastDist,right-lastRHandPos,.995f,out rightEnd,!both)) {
                lastRHandPos=rightEnd; rightContact=true; RightContactCollider=lastCastCollider;
            } else { lastRHandPos=right; }
            // A contact releases when a clear path exists and the controller has pulled away.
            if (leftContact && (left-lastLHandPos).sqrMagnitude>unStickDistance*unStickDistance && ClearFromHead(left)) {
                lastLHandPos=left; leftContact=false; LeftContactCollider=null;
            }
            if (rightContact && (right-lastRHandPos).sqrMagnitude>unStickDistance*unStickDistance && ClearFromHead(right)) {
                lastRHandPos=right; rightContact=false; RightContactCollider=null;
            }
            bool contact=leftContact||rightContact;
            StoreVels(transform.position-lastPos,contact||hadContact,dt);
            if (recoveredOverlap) ClearMomentum();
            if (!disableMovement && (contact||hadContact)) {
                if (avgVel.magnitude>velocityLimit)
                    rb.velocity=Vector3.ClampMagnitude(avgVel*jumpMultiplier,maxJumpSpeed);
                else if (contact) rb.velocity=Vector3.zero;
                else rb.velocity=previousVelocity;
            }
            leftHandFollower.SetPositionAndRotation(lastLHandPos,leftHandTransform.rotation);
            rightHandFollower.SetPositionAndRotation(lastRHandPos,rightHandTransform.rotation);
            wasLeftHandTouching=leftContact; wasRightHandTouching=rightContact;
            SwimStroke();
        }

        float HeadRadius() {
            Vector3 scale=headCollider.transform.lossyScale;
            return headCollider.radius*Mathf.Max(Mathf.Abs(scale.x),Mathf.Max(Mathf.Abs(scale.y),Mathf.Abs(scale.z)));
        }

        void FollowBody() {
            if (!bodyFollowHead || !bodyCollider || !headCollider) return;
            Vector3 scale=bodyCollider.transform.lossyScale;
            float height=bodyCollider.height*Mathf.Abs(scale.y);
            Vector3 center=headCollider.transform.position-Vector3.up*(height*.5f+HeadRadius()*.25f);
            if (!pcActive && headCollider.transform.parent) {
                // The raw head's parent is the floor tracking space. Crouching shortens
                // the capsule from the floor up instead of driving its feet underground.
                float floor=headCollider.transform.parent.position.y;
                height=Mathf.Clamp(headCollider.transform.position.y-floor-HeadRadius()*.5f,minimumBodyHeight,maximumBodyHeight);
                bodyCollider.height=height/Mathf.Max(.001f,Mathf.Abs(scale.y));
                bodyCollider.radius=Mathf.Min(configuredBodyRadius,bodyCollider.height*.45f);
                center=new Vector3(headCollider.transform.position.x,floor+height*.5f,headCollider.transform.position.z);
            }
            // Moving a root capsule's transform would move the whole tracking space.
            if (bodyCollider.transform==transform) bodyCollider.center=transform.InverseTransformPoint(center);
            else {
                bodyCollider.transform.rotation=Quaternion.Euler(0,headCollider.transform.eulerAngles.y,0);
                bodyCollider.transform.position=center-bodyCollider.transform.TransformVector(bodyCollider.center);
            }
        }

        Vector3 LimitBodyMovement(Vector3 movement) {
            if (!bodyCollider || movement.sqrMagnitude<.00000001f) return movement;
            Vector3 scale=bodyCollider.transform.lossyScale,center=bodyCollider.transform.TransformPoint(bodyCollider.center);
            float radius=bodyCollider.radius*Mathf.Max(Mathf.Abs(scale.x),Mathf.Abs(scale.z));
            float half=Mathf.Max(0,bodyCollider.height*Mathf.Abs(scale.y)*.5f-radius);
            int count=Physics.CapsuleCastNonAlloc(center+Vector3.up*half,center-Vector3.up*half,Mathf.Max(.01f,radius-contactSkin),movement.normalized,castHits,movement.magnitude+contactSkin,locomotionEnabledLayers,QueryTriggerInteraction.Ignore);
            float distance=movement.magnitude;
            for(int i=0;i<count;i++) if (Solid(castHits[i].collider) && Vector3.Dot(movement,castHits[i].normal)<-.00001f)
                distance=Mathf.Min(distance,Mathf.Max(0,castHits[i].distance-contactSkin));
            return movement.normalized*distance;
        }

        bool Solid(Collider value) => value && value.enabled && !value.isTrigger && !value.transform.IsChildOf(transform);

        bool Sweep(Vector3 start,float radius,Vector3 movement,out RaycastHit nearest) {
            nearest=default;
            float length=movement.magnitude;
            if (length<.000001f) return false;
            int count=Physics.SphereCastNonAlloc(start,radius,movement/length,castHits,length+contactSkin,locomotionEnabledLayers,QueryTriggerInteraction.Ignore);
            float distance=float.MaxValue;
            for(int i=0;i<count;i++) {
                var candidate=castHits[i];
                if (!Solid(candidate.collider) || candidate.distance>=distance || Vector3.Dot(movement,candidate.normal)>=0) continue;
                nearest=candidate; distance=candidate.distance;
            }
            return distance<float.MaxValue;
        }

        bool RecoverOverlap(ref Vector3 position,float radius) {
            if (!overlapProbe) return false;
            overlapProbe.radius=radius; overlapProbe.center=Vector3.zero;
            bool changed=false;
            // Explicit poses keep the enabled query shape isolated from gameplay space.
            for(int pass=0;pass<3;pass++) {
                bool moved=false;
                int count=Physics.OverlapSphereNonAlloc(position,radius,overlapHits,locomotionEnabledLayers,QueryTriggerInteraction.Ignore);
                for(int i=0;i<count;i++) {
                    Collider solid=overlapHits[i];
                    if (!Solid(solid)) continue;
                    if (Physics.ComputePenetration(overlapProbe,position,Quaternion.identity,solid,solid.transform.position,solid.transform.rotation,out var direction,out float distance) && distance>.0001f) {
                        position+=direction*Mathf.Min(distance+contactSkin,radius*2);
                        lastCastCollider=solid; moved=changed=true;
                    }
                }
                if (!moved) break;
            }
            if (changed) recoveredOverlap=true;
            return changed;
        }

        bool IterColSphereCast(Vector3 start,float rad,Vector3 move,float prec,out Vector3 end,bool singleHand)
        {
            lastCastCollider=null;
            Vector3 position=start,target=start+move;
            bool contact=RecoverOverlap(ref position,rad);
            Vector3 remaining=target-position;
            for(int step=0;step<3;step++) {
                if (!Sweep(position,rad*prec,remaining,out var hit)) { position+=remaining; break; }
                contact=true; lastCastCollider=hit.collider;
                position+=remaining.normalized*Mathf.Max(0,hit.distance-contactSkin);
                float friction=defaultSurfaceFriction;
                var surface=hit.collider.GetComponentInParent<Mokra.MokraHitSurface>();
                if (surface) friction=surface.friction;
                float slide=1-Mathf.Clamp01(friction);
                if (!singleHand) slide*=.25f;
                remaining=Vector3.ProjectOnPlane(target-position,hit.normal)*slide;
                if (remaining.sqrMagnitude<.00000001f) break;
            }
            end=position;
            return contact;
        }

        bool ClearFromHead(Vector3 hand) => !Sweep(headCollider.transform.position,minRaycastDist,hand-headCollider.transform.position,out _);

        void ClearMomentum() {
            momentumStart=momentumCount=0; momentumDuration=0;
            momentumDisplacement=avgVel=curVel=Vector3.zero;
        }

        void StoreVels(Vector3 correction,bool contact,float dt)
        {
            if (!contact) { ClearMomentum(); lastPos=transform.position; return; }
            // Integrate a duration window, rather than an FPS-dependent number of samples.
            if (momentumCount==momentumTimes.Length) {
                momentumDuration-=momentumTimes[momentumStart]; momentumDisplacement-=momentumDeltas[momentumStart];
                momentumStart=(momentumStart+1)%momentumTimes.Length; momentumCount--;
            }
            int index=(momentumStart+momentumCount)%momentumTimes.Length;
            Vector3 delta=Vector3.ClampMagnitude(correction,maxCorrectionSpeed*dt);
            momentumDeltas[index]=delta; momentumTimes[index]=dt;
            momentumDuration+=dt; momentumDisplacement+=delta; momentumCount++;
            float window=Mathf.Clamp(momentumWindow,.03f,.2f);
            while(momentumCount>0 && momentumDuration>window) {
                float remove=Mathf.Min(momentumDuration-window,momentumTimes[momentumStart]);
                float fraction=remove/momentumTimes[momentumStart];
                Vector3 removed=momentumDeltas[momentumStart]*fraction;
                momentumDisplacement-=removed; momentumDuration-=remove;
                momentumDeltas[momentumStart]-=removed; momentumTimes[momentumStart]-=remove;
                if(momentumTimes[momentumStart]<.00001f) { momentumStart=(momentumStart+1)%momentumTimes.Length; momentumCount--; }
            }
            curVel=delta/Mathf.Max(dt,.0001f);
            avgVel=momentumDisplacement/Mathf.Max(momentumDuration,.0001f);
            lastPos=transform.position;
        }

        bool TrackingDiscontinuity() {
            float distance=maximumTrackingStep*maximumTrackingStep;
            return (headCollider.transform.localPosition-previousHeadLocal).sqrMagnitude>distance ||
                   (leftHandTransform.localPosition-previousLeftLocal).sqrMagnitude>distance ||
                   (rightHandTransform.localPosition-previousRightLocal).sqrMagnitude>distance ||
                   (transform.position-lastPos).sqrMagnitude>Mathf.Max(4,maxJumpSpeed*maxJumpSpeed*Time.deltaTime*Time.deltaTime*4);
        }

        void CaptureTrackingLocals() {
            previousHeadLocal=headCollider.transform.localPosition;
            previousLeftLocal=leftHandTransform.localPosition;
            previousRightLocal=rightHandTransform.localPosition;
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
            if (!initialized) return;
            SyncAnch();
            pendingAngle=processedX=turnCooldown=0;
            ClearMomentum();
            lastPos=transform.position;
            lastRawLHandPos=PosWithOffset(leftHandTransform,leftHandOffset);
            lastRawRHandPos=PosWithOffset(rightHandTransform,rightHandOffset);
            pcEextVel=Vector3.zero;
            CaptureTrackingLocals();
        }

        void SyncAnch()
        {
            lastLHandPos=CurHandPos(); lastRHandPos=CurHandPos(true);
            lastHeadPos=headCollider.transform.position;
            leftHandFollower.SetPositionAndRotation(lastLHandPos,leftHandTransform.rotation);
            rightHandFollower.SetPositionAndRotation(lastRHandPos,rightHandTransform.rotation);
            wasLeftHandTouching=wasRightHandTouching=false;
            LeftContactCollider=RightContactCollider=null;
        }

        Vector3 GetGravityMoveDelta()
        {
            float dt=Mathf.Min(Time.deltaTime,.033f);
            return Physics.gravity*(isSwimming?swimGravityMultiplier:1f)*2f*dt*dt;
        }

        void CheckSwimming()
        {
            Vector3 bodyCenter = bodyCollider ? bodyCollider.bounds.center : transform.position;
            Vector3 headCenter = headCollider ? headCollider.transform.position : transform.position;
            isSwimming = Physics.CheckSphere(bodyCenter, .35f, swimmingLayers, QueryTriggerInteraction.Collide) ||
                         Physics.CheckSphere(headCenter, .35f, swimmingLayers, QueryTriggerInteraction.Collide);

            if (rb && cachedGravity)
                rb.useGravity = !isSwimming && origUseGrav && (pcActive || (headTrackingReady && focused && !paused));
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
                rb.AddForce(-Vector3.ClampMagnitude(swimVelocity, maxSpeed) * deltaTime, ForceMode.VelocityChange);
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
            if (turnMode==TurnMode.Smooth && Mathf.Abs(processedX)>.0001f)
                ApplyRotationRB(processedX*smoothSpeed*Time.fixedDeltaTime);
            if (turnMode==TurnMode.Snap && Mathf.Abs(pendingAngle)>.0001f) {
                float angle=pendingAngle; pendingAngle=0; ApplyRotationRB(angle);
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

        void ApplyInstantSnap(float angle) => ApplyRotationTrans(angle);

        void ApplyRotationRB(float yaw) => ApplyRotationTrans(yaw);

        void ApplyRotationTrans(float yaw)
        {
            if (!initialized) return;
            Vector3 pivot=headCollider.transform.position;
            Quaternion rotation=Quaternion.Euler(0,yaw,0);
            Vector3 position=pivot+rotation*(transform.position-pivot);
            Quaternion orientation=Quaternion.Euler(0,(rotation*transform.rotation).eulerAngles.y,0);
            Vector3 velocity=rb?rotation*rb.velocity:Vector3.zero;
            transform.SetPositionAndRotation(position,orientation);
            if (rb) { rb.position=position; rb.rotation=orientation; rb.velocity=velocity; rb.angularVelocity=Vector3.zero; }
            // Turning changes tracking space, not the physical controller trajectory.
            // Rebase anchors and rotate the existing momentum without inventing a launch.
            lastLHandPos=pivot+rotation*(lastLHandPos-pivot);
            lastRHandPos=pivot+rotation*(lastRHandPos-pivot);
            lastHeadPos=headCollider.transform.position;
            leftHandFollower.SetPositionAndRotation(lastLHandPos,leftHandTransform.rotation);
            rightHandFollower.SetPositionAndRotation(lastRHandPos,rightHandTransform.rotation);
            lastRawLHandPos=PosWithOffset(leftHandTransform,leftHandOffset);
            lastRawRHandPos=PosWithOffset(rightHandTransform,rightHandOffset);
            avgVel=rotation*avgVel; curVel=rotation*curVel; momentumDisplacement=rotation*momentumDisplacement;
            for(int i=0;i<momentumCount;i++) { int index=(momentumStart+i)%momentumTimes.Length; momentumDeltas[index]=rotation*momentumDeltas[index]; }
            lastPos=transform.position;
            CaptureTrackingLocals();
        }

        void PCLocomotion()
        {
            if(!Application.isFocused||desktopInputBlocked){if(rb)rb.velocity=new Vector3(0,rb.velocity.y,0);return;}
            pcYaw += Input.GetAxis("Mouse X") * pcMouseSensitivity;
            pcPitch = Mathf.Clamp(pcPitch - Input.GetAxis("Mouse Y") * pcMouseSensitivity, -80f, 80f);

            if (headCollider.transform) headCollider.transform.localEulerAngles = new Vector3(pcPitch, 0f, 0f);
            transform.eulerAngles = new Vector3(0f, pcYaw, 0f);
            FollowBody();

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
                    Vector3 feet=bodyCollider.bounds.center-Vector3.up*(bodyCollider.bounds.extents.y-.04f);
                    bool grounded=Sweep(feet,Mathf.Max(.02f,bodyCollider.radius*.8f),Vector3.down*.15f,out _);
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
            if (pcActive)
            {
                pcYaw = transform.eulerAngles.y;
                pcPitch = headCollider.transform ? NormalizePitch(headCollider.transform.localEulerAngles.x) : 0f;
            }
            else if (rb)
            {
                rb.velocity = new Vector3(0f, rb.velocity.y, 0f);
            }

            trackingWasReady=false;
            ResetLocoState();
        }

        void OnApplicationFocus(bool value) { focused=value; if (!value) Suspend(); }
        void OnApplicationPause(bool value) { paused=value; if (value) Suspend(); }
        void Suspend() { trackingWasReady=false; if(rb){rb.velocity=Vector3.zero;rb.angularVelocity=Vector3.zero;} ResetLocoState(); }
        void OnDisable() { Suspend(); if (rb && cachedGravity) rb.useGravity=origUseGrav; }
        void OnDestroy() { if(_instance==this)_instance=null; if(overlapProbe)Destroy(overlapProbe.gameObject); }

        void OnValidate() {
            maxArmLength=Mathf.Clamp(maxArmLength,.5f,2f); minRaycastDist=Mathf.Clamp(minRaycastDist,.025f,.15f);
            unStickDistance=Mathf.Clamp(unStickDistance,.15f,1f); maxJumpSpeed=Mathf.Clamp(maxJumpSpeed,1,15);
            maxCorrectionSpeed=Mathf.Clamp(maxCorrectionSpeed,1,15); jumpMultiplier=Mathf.Clamp(jumpMultiplier,.1f,2);
            velocityLimit=Mathf.Max(.05f,velocityLimit); momentumWindow=Mathf.Clamp(momentumWindow,.03f,.2f);
            minimumBodyHeight=Mathf.Clamp(minimumBodyHeight,.2f,1);maximumBodyHeight=Mathf.Clamp(maximumBodyHeight,minimumBodyHeight,2.2f);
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




