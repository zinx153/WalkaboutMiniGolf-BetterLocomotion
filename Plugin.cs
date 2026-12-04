using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;

namespace WalkaboutBetterLocomotion
{
    public enum DirectionSource { Head, Hand }

    [BepInPlugin(Guid, "Walkabout Mini Golf Better Locomotion", "1.0.0")]
    public class Plugin : BasePlugin
    {
        public const string Guid = "zinx.walkaboutminigolf.betterlocomotion";

        internal static ManualLogSource Logger;
        internal static ConfigEntry<DirectionSource> Source;
        internal static ConfigEntry<bool> RightStickOnlyTurning;
        internal static ConfigEntry<float> TurnStickDeadzone;
        internal static ConfigEntry<float> SmoothTurnDegreesPerSecond;
        internal static ConfigEntry<bool> DisableStickDownPickup;
        internal static ConfigEntry<string> ToggleLabel;
        internal static ConfigEntry<string> TooltipText;
        internal static ConfigEntry<float> SettingsTextScale;
        internal static ConfigEntry<string> RowLabel;
        internal static ConfigEntry<float> NewRowTextScale;
        internal static ConfigEntry<float> MovementPageScale;
        internal static ConfigEntry<float> RotationSpeedSliderMax;
        internal static ConfigEntry<float> SmoothTurnSpeedMultiplier;
        internal static ConfigEntry<bool> DiagnosticLog;

        public override void Load()
        {
            Logger = Log;
            Source = Config.Bind("General", "DirectionSource", DirectionSource.Head,
                "Left stick moves relative to: Head = where you look (full speed). " +
                "Hand = where the left controller points (game's hand-reach speed). " +
                "Also in Settings > Movement > Movement Direction, or F8.");
            RightStickOnlyTurning = Config.Bind("General", "RightStickOnlyTurning", true,
                "Only the right thumbstick turns you. The game's own turning (which also listens to the left stick's X axis) " +
                "is disabled and replaced; Smooth/Snap Rotation and its speed still come from the game's settings.");
            TurnStickDeadzone = Config.Bind("General", "TurnStickDeadzone", 0.2f,
                "Right stick X deflection needed before turning starts.");
            SmoothTurnDegreesPerSecond = Config.Bind("General", "SmoothTurnDegreesPerSecond", 0f,
                "Smooth-turn speed in degrees/second. 0 = game's rotation speed setting x SmoothTurnSpeedMultiplier.");
            SmoothTurnSpeedMultiplier = Config.Bind("General", "SmoothTurnSpeedMultiplier", 2.0f,
                "Multiplier on the game's rotation speed setting (the game's own turning ran ~2x its setting).");
            DisableStickDownPickup = Config.Bind("General", "DisableStickDownPickup", true,
                "Pulling the left stick back walks backward. The game's 'pull your ball to your hand' action moves to the " +
                "right stick click (press in and hold = hold the ball, let go = drop it).");
            RowLabel = Config.Bind("UI", "RowLabel", "Movement Direction", "Label of the settings row the toggle sits in.");
            ToggleLabel = Config.Bind("UI", "ToggleLabel", "Follow Head", "Caption under the settings checkbox.");
            TooltipText = Config.Bind("UI", "ToggleTooltip",
                "When checked uses HMD head tracking for movement instead of hand",
                "Tooltip shown when pointing at the settings checkbox.");
            MovementPageScale = Config.Bind("UI", "MovementPageScale", 1.0f,
                "Extra shrink for the whole Movement settings page (applied after auto-fit). 0.9 = 10% smaller.");
            RotationSpeedSliderMax = Config.Bind("General", "RotationSpeedSliderMax", 360f,
                "Raises the max of the game's Rotation Speed slider (game default 120). " +
                "Actual smooth-turn speed = slider value x SmoothTurnSpeedMultiplier.");
            NewRowTextScale = Config.Bind("UI", "NewRowTextScale", 0.75f,
                "Extra text size multiplier for the added Movement Direction row (it also auto-shrinks to fit).");
            SettingsTextScale = Config.Bind("UI", "SettingsTextScale", 0.85f,
                "Multiplier for all text sizes on the settings panel (1 = game default).");
            DiagnosticLog = Config.Bind("Advanced", "DiagnosticLog", false,
                "Log movement / turning / settings-UI debug info to LogOutput.log (for bug reports).");

            var h = new Harmony(Guid);
            h.PatchAll(typeof(LocomotionPatches));
            h.PatchAll(typeof(TurnGuard));
            h.PatchAll(typeof(SettingsUiPatches));
            h.PatchAll(typeof(BallPickupRemap));
            h.PatchAll(typeof(InputFilter));
            Logger.LogInfo($"Loaded v1.0.0. DirectionSource={Source.Value}, RightStickOnlyTurning={RightStickOnlyTurning.Value}");
        }

        internal static void SetSource(DirectionSource s)
        {
            if (Source.Value == s) return;
            Source.Value = s; // BepInEx auto-saves the cfg
            Logger.LogInfo($"DirectionSource -> {s}");
            SettingsUiPatches.RefreshToggleVisual();
        }

        internal static void Diag(string msg)
        {
            if (DiagnosticLog.Value) Logger.LogInfo(msg);
        }
    }
}
