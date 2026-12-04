using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace WalkaboutBetterLocomotion
{
    /// Vanilla: pull the left stick back -> BallPickup.PickupBall() pulls your ball to your hand, let go -> drop it.
    /// Mod: left stick back only walks backward. The pickup moves to RIGHT STICK CLICK
    /// (press in and hold = hold the ball, let go = drop it).
    [HarmonyPatch]
    internal static class BallPickupRemap
    {
        const float BackThreshold = -0.1f;   // any backward pull on the left stick counts
        const float BackGrace = 0.4f;        // seconds after the stick returns that game pickups stay blocked

        static bool _ourCall;
        static readonly HashSet<System.IntPtr> _holding = new();
        static float _lastBackTime = -10f;

        static bool On => Plugin.DisableStickDownPickup.Value;

        static bool LeftStickBack()
        {
            if (XrInput.LeftStick.y < BackThreshold) _lastBackTime = Time.unscaledTime;
            return Time.unscaledTime - _lastBackTime < BackGrace;
        }

        // Block game-initiated pickups that come from pulling the left stick back.
        [HarmonyPrefix, HarmonyPatch(typeof(BallPickup), "PickupBall")]
        static bool PickupBall_Prefix() => Allow("PickupBall");

        [HarmonyPrefix, HarmonyPatch(typeof(BallPickup), "Reload")]
        static bool Reload_Prefix() => Allow("Reload");

        static bool Allow(string what)
        {
            if (!On || _ourCall) return true;
            bool back = LeftStickBack();
            Plugin.Diag($"[pickup] game called BallPickup.{what} leftStick={XrInput.LeftStick} -> {(back ? "BLOCKED" : "allowed")}");
            return !back;
        }

        // While the right stick is clicked in, don't let the game drop the ball we picked up.
        [HarmonyPrefix, HarmonyPatch(typeof(BallPickup), "ReleaseBall")]
        static bool ReleaseBall_Prefix(BallPickup __instance)
        {
            if (!On || _ourCall) return true;
            if (_holding.Contains(__instance.Pointer) && XrInput.RightClickHeld) return false;
            _holding.Remove(__instance.Pointer);
            return true;
        }

        [HarmonyPostfix, HarmonyPatch(typeof(BallPickup), "Update")]
        static void Update_Postfix(BallPickup __instance)
        {
            if (!On) return;
            LeftStickBack(); // keep the timer fresh every frame

            if (XrInput.RightClickPressed)
            {
                Plugin.Diag($"[pickup] right stick click: BallPickup '{__instance.gameObject.name}' isOn={__instance.isOn} ball={(__instance.ball != null ? __instance.ball.gameObject.name : "null")}");
                if (__instance.ball == null) return;

                _ourCall = true;
                try { __instance.PickupBall(true); _holding.Add(__instance.Pointer); }
                catch (System.Exception e) { Plugin.Logger.LogError($"PickupBall failed: {e.Message}"); }
                finally { _ourCall = false; }
            }
            else if (XrInput.RightClickReleased && _holding.Remove(__instance.Pointer))
            {
                _ourCall = true;
                try { __instance.ReleaseBall(); }
                catch (System.Exception e) { Plugin.Logger.LogError($"ReleaseBall failed: {e.Message}"); }
                finally { _ourCall = false; }
                Plugin.Diag("[pickup] right stick released: ball dropped");
            }
        }
    }
}
