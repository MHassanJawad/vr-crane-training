# Project handoff

For the coding agent (or person) continuing this project. Read this file first, then `README.md` for setup, controls and commands. Keep the *Status* section here up to date when you finish something, so the next person can continue from it.

## What this is

A first-person training simulator for a rail-mounted port gantry crane, made in Unity for a university VR course. It runs on Windows (keyboard and mouse) and targets Meta Quest 3 (OpenXR). It is a prototype, not certified training software.

One attempt goes: briefing, three inspections on foot, enter the cabin, move containers, park, exit, final check, results. There are three levels with 1, 3 and 4 containers and tightening limits. The table is in the README.

## Requirements to preserve

- At least three playable levels, not counting the menu. Every level starts and ends on foot; leaving the cabin returns control of a walking player, not just a camera change.
- Gantry, trolley and hoist movement, lock and release, emergency stop, collision and swing warnings.
- Load swing comes from physics joints. Never parent the load to the crane or animate the swing.
- The crane stays blocked until inspections are done and hazards are resolved. Only a correct placement counts as a transfer.
- VR: teleport, 30° snap turn, seated calibration, levers and buttons, vibration, pause on tracking loss. Desktop mode must keep working too.
- Fully offline. Progress is a versioned local JSON file with no personal data.
- Target: 72 FPS on Quest 3 during ten minutes of Level 3. Never write down a measurement that was not taken.
- Out of scope: multiplayer, online services, AI traffic, hand tracking, ladder climbing, realistic ropes.

## Status (17 December 2026)

Done:
- Menu, three levels, crane physics, inspections, scoring, saving, audio and spoken guidance.
- The team's Blender models for the crane, containers and port.
- Last test run, 14 December: EditMode 17/17, PlayMode 25/25. The Windows build passed all levels on autopilot (scores 98, 98, 96).
- The Quest APK builds and its signature verifies.

Next, in this order:
1. **Run it on a real Quest 3.** No VR feature has ever been tried on a headset. Build the APK, follow the checklist in `Docs/DEVICE_PROFILING.md`, and fill in the results.
2. Fix what that finds. If it misses 72 FPS, that file lists what to lower first. Baked lighting and LODs were left out on purpose until profiling shows a need.
3. Listen to the sounds and spoken guidance. They were generated but nobody has checked them by ear.

Smaller gaps:
- A fresh clone on a second machine has not been tried. If you are the first, record the result as T01 in `Docs/TEST_REPORT.md`.
- The RESET and EXIT labels in the cabin were not visible in any checked screenshot. Look at them once.
- The APK declares Android's INTERNET permission, which the game does not use.

`Docs/IMPLEMENTATION_STATUS.md` also lists where the build differs from the original proposal, and why. `Docs/TEST_REPORT.md` has the full test matrix.

## First steps after cloning

1. Install Unity **6000.3.24f1** exactly. Add Windows Build Support, and Android Build Support for Quest.
2. Open the folder in Unity Hub. The first import is slow because `Library` is not in the repo.
3. *Tools > Port Crane > Open Main Menu Scene*, then Play.
4. Run both test suites before changing anything (commands in the README). PlayMode takes about 6 minutes.

Builds are not in the repo. Make them with *Tools > Port Crane > Build Windows* or *Build Quest APK*.

## How the code fits together

Game code is in `Assets/_Project/Scripts`, namespace `PortCrane`. `Assets/_Project/Tests` has `EditMode/LogicTests.cs` (pure logic) and `PlayMode/GameTests.cs` (real scenes).

| Part | Role |
|---|---|
| `Core/GameBootstrap` | The only object that persists between scenes: progress, audio, scene loading |
| `Core/Level` | One per scene. `Level.Current` connects that scene's managers |
| `Core/LevelConfig` | Tuning per level, stored in `Data/Level1..3.asset`; `Level0` is for the sandbox |
| `Input/InputRouter` | The only reader of player input. Publishes one `CraneCommand` plus events |
| `Safety/SafetyManager` | Decides whether a command may reach the crane. Also emergency stop, pause, focus and tracking loss |
| `Crane/CraneController`, `HoistController` | Move a kinematic anchor: X is trolley, Z is gantry, Y is hoist. The visuals only follow |
| `Crane/SpreaderController` | Hangs from the anchor by a joint. Holds cargo with a `FixedJoint` |
| `Gameplay/TaskManager` | The only owner of the objective state. Score never moves it forward |
| `Core/ScoreModel`, `Gameplay/ScoreManager` | Scoring rules, one penalty per incident |
| `Player/DesktopRig`, `XRRig` | The two player rigs. `PlayerModeController` handles cabin entry and exit |
| `Development/AutoPilot` | Plays whole levels through the normal crane commands, for tests and the `-autopilot` option |
| `Editor/*` | Model import, scene and prefab generator, validation and builds |

## Traps

- **Scenes, prefabs and meshes are generated.** `SceneFactory.cs` and `PrefabFactory.cs` build them, and *Generate Project* overwrites hand edits. Make lasting changes in those scripts, then run Generate and *Validate Scenes*.
- Commit every `.meta` file with its asset. Losing one breaks references.
- The FBX files in `Models/Blender` have import fixes in `Editor/BlenderModels.cs`. Keep file names and crane part names (`Crane_Trolley`, `Crane_Cabin`, ...) when replacing a model.
- Send any new player input through `InputRouter`, and any new movement rule through `SafetyManager`. The tests and autopilot depend on that path.
- Close the Unity editor before running command-line tests or builds. Do not add `-quit` to a `-runTests` command.
- For the Quest command-line build, add `-buildTarget Android`. It needs several GB of free memory and about 5 GB of disk; an earlier try stopped when memory ran low.

## Before you call a change done

Run EditMode and PlayMode tests. If scenes or prefabs changed, also run `Validate`. Update *Status* above, and `Docs/TEST_REPORT.md` with results you really got.
