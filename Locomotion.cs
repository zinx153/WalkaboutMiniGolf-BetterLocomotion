using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;

namespace WalkaboutBetterLocomotion
{
    [HarmonyPatch]
    internal static class LocomotionPatches
    {
        const float MoveDeadzone = 0.15f;

        static float _nextLog;
        static Vector3 _posBefore, _origDir, _newDir;
        static Vector2 _origStick, _newStick;
        static int _gameCalledFrame = -1;
        static bool _selfCall;
        static bool _headIsWorld = true;
        static bool _loggedHeadSpace;

        // ------------------------------------------------------------------ per-frame
        [HarmonyPostfix]
        [HarmonyPatch(typeof(XRRig), "Update")]
        static void XRRig_Update_Postfix(XRRig __instance)
        {
            var kb = Keyboard.current;
            if (kb != null && kb.f8Key.wasPressedThisFrame)
                Plugin.SetSource(Plugin.Source.Value == DirectionSource.Head ? DirectionSource.Hand : DirectionSource.Head);

            DriveMissingLocomotion(__instance);
        }

        // The game only calls HandleLocomotion while the stick is pushed forward-ish (pull-down was
        // reserved for ball pickup). When the stick is held back/sideways and the game didn't move us
        // this frame, call HandleLocomotion ourselves; our prefix turns it into the right direction.
        static void DriveMissingLocomotion(XRRig rig)
        {
            if (_gameCalledFrame == Time.frameCount) return;
            if (!rig.smoothLocomotion) return;
            Vector2 stick = XrInput.LeftStick;
            if (stick.magnitude < MoveDeadzone) return;

            var cam = Camera.main;
            if (cam == null) return;

            Vector3 handFwd = HandForward(rig);
            Vector3 headPos = _headIsWorld ? cam.transform.position : cam.transform.localPosition;

            _selfCall = true;
            try { rig.HandleLocomotion(handFwd, headPos, stick); }
            catch (System.Exception e) { Plugin.Logger.LogError($"self HandleLocomotion failed: {e.Message}"); }
            finally { _selfCall = false; }
        }

        static Vector3 HandForward(XRRig rig)
        {
            Transform space = rig.activeRig != null ? rig.activeRig.transform : rig.transform;
            Vector3 f = XrInput.TryLeftRotation(out var q) ? space.rotation * (q * Vector3.forward) : space.forward;
            f.y = 0f;
            return f.sqrMagnitude > 1e-6f ? f.normalized : space.forward;
        }

        // ------------------------------------------------------------------ HandleLocomotion
        // private void HandleLocomotion(Vector3 moveDirection, Vector3 headPosition, Vector2 stickPosition)
        // moveDirection = flattened left-hand forward, length = hand-reach factor. Distance scales with stick.y.
        [HarmonyPrefix]
        [HarmonyPatch(typeof(XRRig), "HandleLocomotion")]
        static void HandleLocomotion_Prefix(XRRig __instance, ref Vector3 moveDirection, Vector3 headPosition, ref Vector2 stickPosition)
        {
            if (!_selfCall)
            {
                _gameCalledFrame = Time.frameCount;
                LearnHeadSpace(headPosition);
            }
            _origDir = moveDirection; _origStick = stickPosition;
            _posBefore = __instance.transform.position;

            bool head = Plugin.Source.Value == DirectionSource.Head;
            Vector3 fwd; float speed;
            if (head)
            {
                var cam = Camera.main;
                fwd = cam != null ? FlatForward(cam.transform) : Vector3.zero;
                speed = 1f;
            }
            else
            {
                fwd = new Vector3(moveDirection.x, 0f, moveDirection.z);
                speed = _selfCall ? 1f : fwd.magnitude; // hand-reach speed only when the game measured it
                float m = fwd.magnitude;
                fwd = m > 1e-4f ? fwd / m : Vector3.zero;
            }

            if (fwd != Vector3.zero)
            {
                Vector3 right = Vector3.Cross(Vector3.up, fwd);
                Vector3 wish = fwd * stickPosition.y + right * stickPosition.x;
                float mag = Mathf.Clamp01(wish.magnitude);
                if (mag > 1e-4f)
                {
                    Vector3 dir = wish / wish.magnitude * speed;
                    dir.y = moveDirection.y;
                    moveDirection = dir;
                    stickPosition = new Vector2(0f, mag); // game sees a plain forward push
                }
            }
            _newDir = moveDirection; _newStick = stickPosition;
        }

        static void LearnHeadSpace(Vector3 hp)
        {
            var cam = Camera.main;
            if (cam == null) return;
            float dw = (hp - cam.transform.position).sqrMagnitude;
            float dl = (hp - cam.transform.localPosition).sqrMagnitude;
            _headIsWorld = dw <= dl;
            if (!_loggedHeadSpace)
            {
                _loggedHeadSpace = true;
                Plugin.Diag($"[move] game headPosition={hp} camWorld={cam.transform.position} camLocal={cam.transform.localPosition} -> {(_headIsWorld ? "world" : "local")}");
            }
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(XRRig), "HandleLocomotion")]
        static void HandleLocomotion_Postfix(XRRig __instance)
        {
            if (!Plugin.DiagnosticLog.Value || _origStick.sqrMagnitude < 0.01f || Time.unscaledTime < _nextLog) return;
            _nextLog = Time.unscaledTime + 0.5f;

            Vector3 moved = __instance.transform.position - _posBefore; moved.y = 0f;
            var cam = Camera.main;
            float headYaw = cam != null ? Yaw(FlatForward(cam.transform)) : float.NaN;
            Plugin.Logger.LogInfo(
                $"[move] {(_selfCall ? "self" : "game")} src={Plugin.Source.Value} stick {_origStick}->{_newStick} " +
                $"dir yaw {Yaw(_origDir):F0}(len {_origDir.magnitude:F2}) -> {Yaw(_newDir):F0}(len {_newDir.magnitude:F2}) " +
                $"head={headYaw:F0} moved yaw={(moved.sqrMagnitude > 1e-8f ? Yaw(moved).ToString("F0") : "-")} dist={moved.magnitude:F4}");
        }

        // ------------------------------------------------------------------ helpers
        internal static Vector3 FlatForward(Transform t)
        {
            Vector3 f = t.forward; f.y = 0f;
            if (f.sqrMagnitude < 1e-4f) { f = t.up; f.y = 0f; }
            return f.sqrMagnitude < 1e-6f ? Vector3.zero : f.normalized;
        }

        internal static float Yaw(Vector3 v) => Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
    }
}
