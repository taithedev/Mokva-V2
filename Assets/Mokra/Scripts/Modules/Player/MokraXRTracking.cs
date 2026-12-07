using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using Prism.Locomotion.AYLYN;

namespace Mokra {
    // A single pose owner. XRNode poses are supplied by the installed OpenXR loader;
    // this does not require the missing XR Interaction Toolkit controller component.
    [DefaultExecutionOrder(-200), DisallowMultipleComponent]
    public sealed class MokraXRTracking : MonoBehaviour {
        [Header("Tracking references (raw poses, never IK bones)")]
        public Transform trackingSpace, head, leftController, rightController;
        public AYLYN locomotion; // Legacy rigs only.
        public GorillaLocomotion.Player gorilla;
        [Header("Tracking origin")]
        public bool preferFloorTracking = true;
        [Range(.8f, 2.2f)] public float deviceEyeHeight = 1.6f;
        [Header("Diagnostics")]
        [Header("Height adjustment (metres, 0 uses your physical height)")]
        [Range(-.4f,.4f)] public float heightAdjustment;
        public bool logTrackingChanges = true;
        public bool HeadTracked { get; private set; }
        public bool LeftTracked { get; private set; }
        public bool RightTracked { get; private set; }
        public bool VRActive => XRSettings.isDeviceActive || (input != null && input.running);
        public bool Ready => HeadTracked && (gorilla ? LeftTracked || RightTracked : LeftTracked && RightTracked) && focused && !paused;
        public string Status { get; private set; } = "Waiting for XR";
        readonly List<XRInputSubsystem> inputs = new List<XRInputSubsystem>(2);
        XRInputSubsystem input;
        float nextSubsystemCheck, nextWarning, offset;
        bool focused = true, paused, originChanged;
        bool wasReady;float lastHeightAdjustment;

        void Reset() { AssignReferences(); }
        public void AssignReferences() {
            if(!gorilla)gorilla=GetComponent<GorillaLocomotion.Player>();
            if(gorilla){if(!head&&gorilla.headCollider)head=gorilla.headCollider.transform;if(!leftController)leftController=gorilla.leftHandTransform;if(!rightController)rightController=gorilla.rightHandTransform;if(!trackingSpace&&head)trackingSpace=head.parent;return;}
            if (!locomotion) locomotion = GetComponent<AYLYN>();
            if (!locomotion) return;
            if (!head && locomotion.headCollider) head = locomotion.headCollider.transform;
            if (!leftController) leftController = locomotion.leftHandTransform;
            if (!rightController) rightController = locomotion.rightHandTransform;
            if (!trackingSpace && head) trackingSpace = head.parent;
        }
        void Awake() {
            AssignReferences();
            focused = Application.isFocused;
            if (!head || !leftController || !rightController || !trackingSpace || head == leftController || leftController == rightController || head == rightController) {
                Debug.LogError("Mokra XR: assign three distinct raw pose transforms and their tracking space. Run Mokra/Locomotion/Repair and Validate.", this);
                if (locomotion) locomotion.trackingReady = false;
                enabled = false; return;
            }
            if (GetComponentInParent<MokraRemoteRig>()) { enabled = false; return; }
            // Disable only pose drivers on the transforms we own; leave other systems intact.
            foreach (var target in new[] { head, leftController, rightController }) {
                foreach (var driver in target.GetComponents<Behaviour>()) {
                    string type = driver.GetType().FullName;
                    if (type == "UnityEngine.SpatialTracking.TrackedPoseDriver" || type == "UnityEngine.InputSystem.XR.TrackedPoseDriver" || type == "UnityEngine.XR.Interaction.Toolkit.XRController") driver.enabled = false;
                }
            }
            SetSolverReady(false,false);
        }
        void Update() {
            HeadTracked = LeftTracked = RightTracked = false;
            EnsureSubsystem();
            if (!VRActive) { SetState("Waiting for a VR headset"); return; }
            if (!focused || paused) { SetState("XR suspended while unfocused"); return; }
            if(!Mathf.Approximately(lastHeightAdjustment,heightAdjustment)){lastHeightAdjustment=heightAdjustment;originChanged=true;}
            if(input == null || !input.running) { SetState("Waiting for running XR input subsystem"); return; }
            HeadTracked = Sample(XRNode.Head, head);
            LeftTracked = Sample(XRNode.LeftHand, leftController);
            RightTracked = Sample(XRNode.RightHand, rightController);
            SetState(Ready ? (LeftTracked && RightTracked ? "Head and both controllers tracked" : "One controller tracked") : "Waiting for headset and controller tracking");
            if (!Ready && Time.unscaledTime >= nextWarning) {
                nextWarning = Time.unscaledTime + 10;
                Debug.LogWarning($"Mokra XR waiting: head={HeadTracked}, left={LeftTracked}, right={RightTracked}. Check runtime, controller connection and OpenXR interaction profile.", this);
            }
        }
        void SetState(string status) {
            Status = status;
            bool ready = Ready;
            SetSolverReady(ready,HeadTracked && focused && !paused);
            if (ready != wasReady || originChanged) {
                SynchronizeSolver();
                if (logTrackingChanges) Debug.Log("Mokra XR: " + status, this);
                wasReady = ready; originChanged = false;
            }
        }
        public void SynchronizeSolver(){if(gorilla)gorilla.InitializeValues();else if(locomotion)locomotion.SynchronizeTrackingState();}
        void SetSolverReady(bool hands,bool hmd){
            if(gorilla)gorilla.SetControllerTracking(hmd,hands&&LeftTracked,hands&&RightTracked);
            else if(locomotion){locomotion.trackingReady=hands;locomotion.headTrackingReady=hmd;}
        }
        bool Sample(XRNode node, Transform target) {
            var device = InputDevices.GetDeviceAtXRNode(node);
            if (!device.isValid || (device.TryGetFeatureValue(CommonUsages.isTracked, out bool tracked) && !tracked)) return false;
            if (!device.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 p) || !device.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion q)) return false;
            if (!ValidPose(p, q)) return false;
            q = q.normalized; p.y += offset + heightAdjustment;
            target.SetPositionAndRotation(trackingSpace.TransformPoint(p), trackingSpace.rotation * q);
            return true;
        }
        public static bool ValidPose(Vector3 p, Quaternion q) {
            float n = Quaternion.Dot(q, q);
            return Finite(p.x) && Finite(p.y) && Finite(p.z) && p.sqrMagnitude < 10000 && Finite(n) && n > .5f && n < 1.5f;
        }
        static bool Finite(float f) => !float.IsNaN(f) && !float.IsInfinity(f);
        void EnsureSubsystem() {
            if (input != null && input.running) return;
            if (Time.unscaledTime < nextSubsystemCheck) return;
            Detach(); nextSubsystemCheck = Time.unscaledTime + 1;
            inputs.Clear(); SubsystemManager.GetInstances(inputs);
            foreach (var candidate in inputs) {
                if (!candidate.running) continue;
                input = candidate;
                if (preferFloorTracking && (input.GetSupportedTrackingOriginModes() & TrackingOriginModeFlags.Floor) != 0) input.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor);
                input.trackingOriginUpdated += OriginChanged;
                OriginChanged(input); break;
            }
        }
        void OriginChanged(XRInputSubsystem subsystem) {
            offset = (subsystem.GetTrackingOriginMode() & TrackingOriginModeFlags.Floor) != 0 ? 0 : deviceEyeHeight;
            originChanged = true;
        }
        public bool RecenterTracking(){
            if(input==null||!input.running)return false;
            bool accepted=input.TryRecenter();if(accepted)originChanged=true;return accepted;
        }
        void Detach() { if (input != null) input.trackingOriginUpdated -= OriginChanged; input = null; offset = 0; }
        void Suspend() { HeadTracked = LeftTracked = RightTracked = false; SetSolverReady(false,false); wasReady = false; originChanged = true; }
        void OnApplicationFocus(bool value) { focused = value; if (!value) Suspend(); }
        void OnApplicationPause(bool value) { paused = value; if (value) Suspend(); }
        void OnDisable() { Detach(); Suspend(); }
    }
}
