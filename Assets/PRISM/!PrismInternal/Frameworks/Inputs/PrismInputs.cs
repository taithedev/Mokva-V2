namespace Prism.Framework.Inputs
{
    using System;
    using System.Collections;
    using Unity.XR.Oculus;
    using UnityEngine;
    using UnityEngine.XR;

    public static partial class PrismInputs
    {
        private static InputDevice GetDevice(PrismHand hand) =>
            InputDevices.GetDeviceAtXRNode(hand == PrismHand.Left ? XRNode.LeftHand : XRNode.RightHand);

        public static bool GripButton(PrismHand hand)
        {
            GetDevice(hand).TryGetFeatureValue(CommonUsages.gripButton, out bool value);
            return value;
        }

        public static bool TriggerButton(PrismHand hand)
        {
            GetDevice(hand).TryGetFeatureValue(CommonUsages.triggerButton, out bool value);
            return value;
        }

        public static bool TriggerTouch(PrismHand hand)
        {
            GetDevice(hand).TryGetFeatureValue(OculusUsages.indexTouch, out bool value);
            return value;
        }

        public static float GripAxis(PrismHand hand)
        {
            GetDevice(hand).TryGetFeatureValue(CommonUsages.grip, out float value);
            return value;
        }

        public static float TriggerAxis(PrismHand hand)
        {
            GetDevice(hand).TryGetFeatureValue(CommonUsages.trigger, out float value);
            return value;
        }

        public static bool PrimaryButton(PrismHand hand)
        {
            GetDevice(hand).TryGetFeatureValue(CommonUsages.primaryButton, out bool value);
            return value;
        }

        public static bool PrimaryTouch(PrismHand hand)
        {
            GetDevice(hand).TryGetFeatureValue(CommonUsages.primaryTouch, out bool value);
            return value;
        }

        public static bool SecondaryButton(PrismHand hand)
        {
            GetDevice(hand).TryGetFeatureValue(CommonUsages.secondaryButton, out bool value);
            return value;
        }

        public static bool SecondaryTouch(PrismHand hand)
        {
            GetDevice(hand).TryGetFeatureValue(CommonUsages.secondaryTouch, out bool value);
            return value;
        }

        public static bool ThumbstickButton(PrismHand hand)
        {
            GetDevice(hand).TryGetFeatureValue(CommonUsages.primary2DAxisClick, out bool value);
            return value;
        }

        public static bool ThumbstickTouch(PrismHand hand)
        {
            GetDevice(hand).TryGetFeatureValue(CommonUsages.primary2DAxisTouch, out bool value);
            return value;
        }

        public static Vector2 ThumbstickAxis(PrismHand hand)
        {
            GetDevice(hand).TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 value);
            return value;
        }

        public static Vector3 DeviceVelocity(PrismHand hand)
        {
            GetDevice(hand).TryGetFeatureValue(CommonUsages.deviceVelocity, out Vector3 value);
            return value;
        }

        public static Vector3 DeviceAngularVelocity(PrismHand hand)
        {
            GetDevice(hand).TryGetFeatureValue(CommonUsages.deviceAngularVelocity, out Vector3 value);
            return value;
        }

        public static Vector3 DeviceAcceleration(PrismHand hand)
        {
            GetDevice(hand).TryGetFeatureValue(CommonUsages.deviceAcceleration, out Vector3 value);
            return value;
        }

        public static bool MenuButton(PrismHand hand)
        {
            GetDevice(hand).TryGetFeatureValue(CommonUsages.menuButton, out bool value);
            return value;
        }

        public static void Haptic(PrismHand hand, float amplitude, float duration)
        {
            GetDevice(hand).SendHapticImpulse(0, Mathf.Clamp01(amplitude), duration);
        }
    }

    public enum PrismHand
    {
        Left,
        Right
    }
}