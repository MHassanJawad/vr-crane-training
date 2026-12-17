# Port Crane VR Simulator

A training prototype for a rail-mounted gantry crane. You inspect a berth on foot, climb into the cabin, move containers that swing on a real physics joint, park, climb down, and receive a score.

It runs on Windows with keyboard and mouse, and on Meta Quest 3. It is fully offline. It is not certified for real machinery.

## Play (Windows)

Builds are not in the repository. Open the project (below), choose *Tools > Port Crane > Build Windows*, then run `Builds\Windows\PortCraneVR.exe`. Keep the whole folder together.

Continuing development, yourself or with a coding agent? Start with [AGENTS.md](AGENTS.md).

## Open the project

You need **Unity 6000.3.24f1** with Windows Build Support. The Quest build also needs Android Build Support and an Android SDK, NDK 27.2.12479018 and JDK 17, set under *Preferences > External Tools*. Packages install by themselves from `Packages/manifest.json`.

1. Add this folder in Unity Hub and open it.
2. Choose *Tools > Port Crane > Open Main Menu Scene*.
3. Press Play.

The scenes are already saved in the project. *Tools > Port Crane > Generate Project* rebuilds scenes, prefabs and meshes from code. **It overwrites hand edits made inside those generated files.** Asset paths and GUIDs stay the same.

## Blender models

The crane, containers, ship, dock, warehouse and props are the team's FBX files in `Assets/_Project/Models/Blender` (MemberA: crane, MemberB: port). Crane and containers are used at full size: 24 m span, 40-foot containers.

To update one, overwrite the FBX with a new export of the same name; prefabs and scenes follow. Keep the part names inside the crane (`Crane_Trolley`, `Crane_Cabin`, `Crane_Lever_Left`...). If a part changes size or place, also run *Tools > Port Crane > Generate Project*. Colours are in `Materials/Blender`.

## Scenes

| Scene | Task | Placement limit | Swing warning | Pass |
|---|---|---|---|---|
| `MainMenu` | Level choice, results, controls, settings, headset check | | | |
| `Level01_Basic` | 1 container, full hints and spoken guidance | 0.75 m | 15° | 70 |
| `Level02_Operational` | 3 containers, barriers, restricted areas, one hazard | 0.50 m | 10° | 75 |
| `Level03_Assessment` | 4 containers, wind, hazards, minimal hints | 0.25 m | 8° | 80 |
| `Development/CraneSandbox` | Crane test bed, not in builds | | | |

The order in every level is: briefing, three inspections, cabin, transfers, park in the blue box, exit, final check, results. Levels 2 and 3 can be opened early as practice.

## Controls

| On foot | Desktop | Quest |
|---|---|---|
| Move | WASD | Right stick forward to aim, let go to teleport |
| Look / turn | Mouse | Head; right stick left or right turns 30° |
| Interact | E or left click | Point and pull the trigger |
| Inspect | F | Point and pull the trigger |
| Tablet | Tab | Y |
| Pause | Esc | Menu button |

| In the cabin | Desktop | Quest |
|---|---|---|
| Gantry (along the quay) | W / S | Left lever or left stick, forward and back |
| Trolley (across) | A / D | Left lever or left stick, sideways |
| Hoist | E raises, Q lowers | Right lever or right stick |
| Slow, precise movement | Shift | Push less |
| Lock / release | F | A, or the green button |
| Emergency stop | Space | B, or the red button |
| Reset the stop | R | Blue button |
| Exit cabin | X | X, or the white button |

Grip a lever to hold it. A held lever overrides the stick on that hand.

**Playing tips.** Raise to about 9 m, centre the dot on the cabin display, let the swing settle, then lower until the load rests before pressing F. Move gently: the score drops 5 each time swing passes the warning angle.

## Scoring

Start at 100. Obstacle hit -10, excessive swing -5, unsafe release -10, skipped inspection or hazard -10, restricted area -10, placement error up to -15 (averaged over the transfers). One penalty per incident. An unfinished attempt never passes, whatever the score.

## Build and test from the command line

Close the Unity editor first. `UNITY` is the path to `Unity.exe`; add `-logFile <path>` to keep a log.

```
UNITY -batchmode -projectPath . -quit -executeMethod PortCrane.EditorTools.PortCraneTools.Generate
UNITY -batchmode -projectPath . -quit -executeMethod PortCrane.EditorTools.PortCraneTools.Validate
UNITY -batchmode -projectPath . -quit -executeMethod PortCrane.EditorTools.PortCraneTools.BuildWindows
UNITY -batchmode -projectPath . -quit -executeMethod PortCrane.EditorTools.PortCraneTools.BuildQuest
UNITY -batchmode -projectPath . -runTests -testPlatform EditMode -testResults edit.xml
UNITY -batchmode -projectPath . -runTests -testPlatform PlayMode -testResults play.xml
```

Let the game play itself through all three levels, then quit:

```
Builds\Windows\PortCraneVR.exe -autopilot D:\some\folder -screen-fullscreen 0 -screen-width 1600 -screen-height 900
```

It saves screenshots and `autopilot_report.txt` in that folder. Exit code 0 means every level passed.

## Install on Quest 3

The APK is not in the repository. Build it to `Builds\Quest\PortCraneVR.apk` with `BuildQuest` above (add `-buildTarget Android`) with other programs closed; it needs about 5 GB of disk space.

1. Turn on Developer Mode, connect by USB, accept the prompt in the headset.
2. `adb install -r Builds\Quest\PortCraneVR.apk`
3. Open it from *Library > Unknown Sources*.

PC VR: start the Windows game with `-vr`.

## Code layout

`Assets/_Project/Scripts`: `Core` (state, config, scoring maths), `Crane`, `Gameplay`, `Player`, `Safety`, `Input`, `UI`, `Persistence`, `Development` (autopilot), `Editor` (model import, generator and builds). `Level.Current` connects the managers of a scene. `InputRouter` is the only reader of player input, and `SafetyManager` decides whether a command may reach the crane. Level tuning is in `Data/Level1..3.asset`.

## Troubleshooting

| Problem | Fix |
|---|---|
| Crane will not move | Finish all inspections and resolve hazards, and centre the controls. The message at the top gives the reason. |
| "Emergency stop" appeared by itself | The load was snagged. Centre the controls, press R, raise or back away. |
| Cannot leave the cabin | Release the load, stop, and park in the blue box. The message names what is missing. |
| Progress looks wrong | Delete `profile.json` in `%USERPROFILE%\AppData\LocalLow\NUST SEECS\Port Crane VR`. |
| Android build cannot find SDK/NDK/JDK | Set them in *Preferences > External Tools*. |
| Pink materials | Run *Tools > Port Crane > Generate Project*. |

## Limitations

See [Docs/IMPLEMENTATION_STATUS.md](Docs/IMPLEMENTATION_STATUS.md). The important one: **nothing has been tested on a headset yet.** Comfort, tracking loss and Quest frame rate are unknown. Also in Docs: [test report](Docs/TEST_REPORT.md), [device profiling](Docs/DEVICE_PROFILING.md), [demo script](Docs/DEMO_SCRIPT.md), [asset credits](Docs/ASSET_CREDITS.md).
