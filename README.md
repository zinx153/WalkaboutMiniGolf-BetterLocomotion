# Walkabout Mini Golf: Better Locomotion

A BepInEx mod for **Walkabout Mini Golf** (Steam, PC VR) that makes smooth locomotion feel like a standard VR game:

- **Left stick moves where you look.** Forward, back and strafe are relative to your headset, always at full speed. You can switch back to the game's hand-directed movement in the settings.
- **Right stick turns, and nothing else does.** The game's own turning also listened to the left stick, so steering could spin you. Smooth and snap turning both follow the game's Rotation settings.
- **Pull the left stick back to walk backward.** In the base game that gesture pulled your ball to your hand.
- **Right stick click picks up your ball.** Press it in and hold to bring your ball to your hand, then let go to drop it on the path.
- **New "Movement Direction" setting** on the Movement page, with a tooltip. The page is resized so everything fits.
- **Rotation Speed slider goes up to 360** instead of 120.

## Requirements

- Walkabout Mini Golf on Steam (PC VR)
- [BepInEx 6 Bleeding Edge, IL2CPP x64](https://builds.bepinex.dev/projects/bepinex_be), build **be.793 or newer**. The game runs on Unity 6.3 with IL2CPP metadata v39, and BepInEx 6.0.0-pre.1 and pre.2 are too old to load it.

## Install

1. Download `BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.<number>.zip` and extract it into the game folder, next to `WalkaboutMiniGolf.exe`.
2. Launch the game once and quit. The first launch takes a while because BepInEx generates its interop files.
3. Download `WalkaboutMiniGolf-BetterLocomotion.dll` from [Releases](../../releases) and put it in `BepInEx\plugins\`.
4. Launch the game.

## Controls

| Input | Action |
|---|---|
| Left stick | Move (forward / back / strafe), relative to your head or your left hand |
| Right stick left/right | Turn (smooth or snap, per game settings) |
| Right stick click (hold) | Pull your ball to your hand; release to drop it |
| F8 (keyboard) | Toggle head / hand movement direction |

## Settings

In game, go to **Settings → Movement → Movement Direction**. When "Follow Head" is checked, movement follows your head; when it's unchecked, it follows your left hand.

Everything else is in `BepInEx\config\zinx.walkaboutminigolf.betterlocomotion.cfg`:

| Key | Default | What it does |
|---|---|---|
| `DirectionSource` | `Head` | `Head` or `Hand` |
| `RightStickOnlyTurning` | `true` | Only the right stick turns you |
| `TurnStickDeadzone` | `0.2` | Right-stick deflection needed to start turning |
| `SmoothTurnSpeedMultiplier` | `2` | Smooth-turn speed = Rotation Speed slider × this |
| `SmoothTurnDegreesPerSecond` | `0` | Fixed turn speed. 0 means use the slider |
| `RotationSpeedSliderMax` | `360` | Max value of the game's Rotation Speed slider |
| `DisableStickDownPickup` | `true` | Left stick back walks backward; pickup moves to right stick click |
| `MovementPageScale` | `1.0` | Extra shrink for the Movement settings page |
| `DiagnosticLog` | `false` | Write movement, turning and UI debug info to `BepInEx\LogOutput.log` |

## Building from source

Requires the .NET 6 SDK or newer, and the game with BepInEx already installed and run once, because the project references BepInEx's generated interop DLLs.

```
dotnet build -c Release -p:GameDir="C:\Path\To\Walkabout Mini Golf"
```

If `GameDir` points at a real install, the build copies the DLL into `BepInEx\plugins` automatically. Close the game first, because Windows locks the DLL while it's running.

## How it works

The mod uses Harmony patches on the game's IL2CPP code:

- `XRRig.HandleLocomotion(moveDirection, headPosition, stickPosition)`: the move direction is rebuilt from the head (or hand) yaw plus the stick vector, at full speed. When the game skips the call (stick pulled back or pushed sideways), the mod makes the call itself.
- `XRRig.SmoothRotation` and `SnapTurnLeft/Right` are skipped, and the rig is rotated around the head from the right stick. A yaw guard undoes any other rotation while you're walking.
- `MightyInputManager`: the left stick's "thumbstick down" input is cleared, so `BallPickup` no longer reacts to it. Right stick click drives `BallPickup.PickupBall` and `ReleaseBall` instead.
- `SettingsPanel`: the Locomotion row is cloned into a new row, its toggle is disconnected from the game's save data, and the page is scaled to fit.

## Notes

- Tested and working in both single player and online multiplayer. All changes run on your own client only, so other players see you move and turn normally and don't need the mod.
- The mod doesn't include or redistribute any game files.
- **Use at your own risk.** This is an unofficial fan mod, not made or supported by the game's developers. Turn it off by removing the DLL from `BepInEx\plugins`.
- **Game updates can break it.** The mod patches the game's internal code, so a Walkabout Mini Golf update can stop it working or cause odd behaviour until it's updated. If that happens, remove the DLL and check [Releases](../../releases) for a newer version.

## License

MIT. See [LICENSE](LICENSE).
