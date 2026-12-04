using UnityEngine;
using UnityEngine.XR;

namespace WalkaboutBetterLocomotion
{
    /// Reads controllers straight from the XR runtime, independent of the game's bindings.
    internal static class XrInput
    {
        static int _frame = -1;
        static Vector2 _left, _right;
        static Quaternion _leftRot = Quaternion.identity;
        static bool _leftRotValid;

        public static Vector2 LeftStick { get { Poll(); return _left; } }
        public static Vector2 RightStick { get { Poll(); return _right; } }
        /// Left controller rotation in tracking space (relative to the rig), if available.
        public static bool TryLeftRotation(out Quaternion q) { Poll(); q = _leftRot; return _leftRotValid; }

        /// Right thumbstick click (press the stick in).
        public static bool RightClickHeld { get { Poll(); return _rc; } }
        public static bool RightClickPressed { get { Poll(); return _rc && !_rcPrev; } }
        public static bool RightClickReleased { get { Poll(); return !_rc && _rcPrev; } }
        static bool _rc, _rcPrev;

        static void Poll()
        {
            if (_frame == Time.frameCount) return;
            _frame = Time.frameCount;

            var l = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            var r = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            _left = ReadStick(l);
            _right = ReadStick(r);
            _leftRotValid = l.isValid && l.TryGetFeatureValue(CommonUsages.deviceRotation, out _leftRot);
            _rcPrev = _rc;
            _rc = r.isValid && r.TryGetFeatureValue(CommonUsages.primary2DAxisClick, out bool c) && c;
        }

        static Vector2 ReadStick(InputDevice dev)
        {
            if (!dev.isValid) return Vector2.zero;
            return dev.TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 v) ? v : Vector2.zero;
        }
    }
}
