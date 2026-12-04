using HarmonyLib;
using UnityEngine;

namespace WalkaboutBetterLocomotion
{
    /// Right-stick-only turning.
    /// The game's SmoothRotation reads the X axis of BOTH sticks, so steering with the left stick turned you.
    /// With RightStickOnlyTurning on we:
    ///   1. skip the game's SmoothRotation / SnapTurnLeft / SnapTurnRight entirely,
    ///   2. turn the rig ourselves from the right stick (smooth or snap, following the game's Smooth Rotation setting),
    ///   3. keep a yaw guard that undoes any other rotation applied while you're walking.
    [HarmonyPatch]
    internal static class TurnGuard
    {
        const float WarpDistance = 0.5f;
        const float SnapPress = 0.7f, SnapRelease = 0.35f;

        static bool _ourCall;
        static bool _snapArmed = true;
        static bool _loggedSpeed;
        static float _lastSpeed;

        // guard state
        static bool _has;
        static float _expectedYaw;
        static Vector3 _lastPos;
        static int _rigId;
        static float _lastWalkTime = -10f;
        static float _nextBlockLog, _blockedAccum;

        static bool On => Plugin.RightStickOnlyTurning.Value;

        internal static Transform RigTransform(XRRig rig)
        {
            var a = rig.activeRig;
            return a != null ? a.transform : rig.transform;
        }

        // ------------------------------------------------------------------ block game turning
        [HarmonyPrefix, HarmonyPatch(typeof(XRRig), "SmoothRotation")]
        static bool SmoothRotation_Prefix() => !On || _ourCall;

        [HarmonyPrefix, HarmonyPatch(typeof(XRRig), "SnapTurnLeft")]
        static bool SnapLeft_Prefix() => !On || _ourCall;

        [HarmonyPrefix, HarmonyPatch(typeof(XRRig), "SnapTurnRight")]
        static bool SnapRight_Prefix() => !On || _ourCall;

        // ------------------------------------------------------------------ our turning + guard
        [HarmonyPrefix, HarmonyPatch(typeof(XRRig), "Update")]
        static void Update_Prefix(XRRig __instance) => Guard(__instance, "between frames");

        [HarmonyPostfix, HarmonyPatch(typeof(XRRig), "Update")]
        static void Update_Postfix(XRRig __instance)
        {
            Guard(__instance, "XRRig.Update");
            if (On) RightStickTurn(__instance);
            Sync(__instance); // our own turn is accepted
        }

        [HarmonyPostfix, HarmonyPatch(typeof(XRRig), "LateUpdate")]
        static void LateUpdate_Postfix(XRRig __instance) => Guard(__instance, "XRRig.LateUpdate");

        static void RightStickTurn(XRRig rig)
        {
            float x = XrInput.RightStick.x;
            float dz = Plugin.TurnStickDeadzone.Value;

            if (rig.smoothRotation)
            {
                if (Mathf.Abs(x) <= dz) return;
                float scaled = Mathf.Sign(x) * (Mathf.Abs(x) - dz) / (1f - dz);
                float angle = scaled * TurnSpeed(rig) * Time.deltaTime;
                var cam = Camera.main;
                var t = RigTransform(rig);
                t.RotateAround(cam != null ? cam.transform.position : t.position, Vector3.up, angle);
            }
            else
            {
                if (_snapArmed && Mathf.Abs(x) >= SnapPress)
                {
                    _snapArmed = false;
                    _ourCall = true;
                    try { if (x > 0) rig.SnapTurnRight(); else rig.SnapTurnLeft(); }
                    finally { _ourCall = false; }
                }
                else if (Mathf.Abs(x) <= SnapRelease) _snapArmed = true;
            }
        }

        static float TurnSpeed(XRRig rig)
        {
            float cfg = Plugin.SmoothTurnDegreesPerSecond.Value;
            float game = rig.rotationSpeed;
            float baseSpeed = game >= 10f && game <= 1000f ? game : 120f;
            float s = cfg > 0f ? cfg : baseSpeed * Mathf.Max(0.1f, Plugin.SmoothTurnSpeedMultiplier.Value);
            if (!_loggedSpeed || Mathf.Abs(s - _lastSpeed) > 0.5f)
            {
                _loggedSpeed = true; _lastSpeed = s;
                Plugin.Diag($"[turn] smooth turn speed {s} deg/s (config={cfg}, game rotationSpeed={game}, ROTATE_DEGREES_PER_SECOND={XRRig.ROTATE_DEGREES_PER_SECOND}, rotateDegrees={rig.rotateDegrees})");
            }
            return s;
        }

        static void Sync(XRRig rig)
        {
            var t = RigTransform(rig);
            _expectedYaw = t.eulerAngles.y;
            _lastPos = t.position;
        }

        // Undo rotation from anything else while walking (left stick active, or just released).
        static void Guard(XRRig rig, string where)
        {
            if (!On) { _has = false; return; }

            var t = RigTransform(rig);
            float yaw = t.eulerAngles.y;
            Vector3 pos = t.position;

            int id = rig.GetInstanceID();
            if (!_has || id != _rigId) { _has = true; _rigId = id; _expectedYaw = yaw; _lastPos = pos; return; }

            if (XrInput.LeftStick.magnitude > 0.1f) _lastWalkTime = Time.unscaledTime;
            bool walking = Time.unscaledTime - _lastWalkTime < 0.5f;

            float d = Mathf.DeltaAngle(_expectedYaw, yaw);
            bool warped = (pos - _lastPos).sqrMagnitude > WarpDistance * WarpDistance;
            _lastPos = pos;
            if (Mathf.Abs(d) < 0.01f) return;

            if (!walking || warped) { _expectedYaw = yaw; return; }

            var cam = Camera.main;
            t.RotateAround(cam != null ? cam.transform.position : pos, Vector3.up, -d);
            _lastPos = t.position;

            _blockedAccum += d;
            if (Plugin.DiagnosticLog.Value && Time.unscaledTime >= _nextBlockLog)
            {
                _nextBlockLog = Time.unscaledTime + 0.5f;
                Plugin.Logger.LogInfo($"[turn] guard undid {_blockedAccum:F2}deg (last at {where}) left={XrInput.LeftStick} right={XrInput.RightStick}");
                _blockedAccum = 0f;
            }
        }
    }
}
