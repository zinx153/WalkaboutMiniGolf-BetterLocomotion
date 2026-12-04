using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Mighty.Input;

namespace WalkaboutBetterLocomotion
{
    /// The game's input manager turns "left stick pulled back" into a ThumbstickDown button state, which
    /// BallPickup (and its visuals) react to. Left stick back is walk-backward now, so clear that state
    /// for the left hand every frame. Walking backward reads the stick directly and is unaffected.
    [HarmonyPatch]
    internal static class InputFilter
    {
        static bool _logged;

        [HarmonyPostfix, HarmonyPatch(typeof(MightyInputManager), "Update")]
        static void Update_Postfix(MightyInputManager __instance)
        {
            if (!Plugin.DisableStickDownPickup.Value) return;
            int n = Clear(__instance.leftHandInput) + Clear(__instance.leftControllerInputs);
            if (n > 0 && !_logged) { _logged = true; Plugin.Diag($"[input] clearing left ThumbstickDown ({n} entries)"); }
        }

        static int Clear(Il2CppReferenceArray<MightyInput> arr)
        {
            if (arr == null) return 0;
            int n = 0;
            foreach (var i in arr)
            {
                if (i == null || i.inputType != ControllerInputType.ThumbstickDown) continue;
                i.pressed = false; i.held = false; i.released = false; i.lastState = false; i.amount = 0f;
                n++;
            }
            return n;
        }
    }
}
