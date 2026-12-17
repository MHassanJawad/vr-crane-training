# Test report

14 December 2026, with the Blender models. Unity 6000.3.24f1, Windows 11, Intel Iris Xe, 16 GB RAM. Commands are in the README.

| Suite | Result |
|---|---|
| EditMode | 17 passed, 0 failed |
| PlayMode | 25 passed, 0 failed, 336 s |
| `Validate` (missing scripts, meshes, materials) | All scenes clean (13 December; scenes unchanged since) |
| Built Windows game, autopilot, all levels | Completed and passed, exit code 0 |

The PlayMode suite includes a full play-through of each level, with time sped up and the physics step unchanged:

| Level | Score | Pass mark | Transfers | Max swing | Placement errors (m) |
|---|---|---|---|---|---|
| 1 | 98 | 70 | 1/1 | 7.4° | 0.10 |
| 2 | 98 | 75 | 3/3 | 7.3° | 0.09 0.07 0.05 |
| 3 | 90 | 80 | 4/4 | 8.1° | 0.13 0.07 0.07 0.06 |

The autopilot drives the crane through the normal crane commands and safety rules, but it places itself beside each inspection board instead of walking there.

The built Windows game scored 98, 98 and 96.

## Matrix

| ID | Test | Result | Evidence or gap |
|---|---|---|---|
| T01 | Fresh checkout, import, compile | PARTIAL | Compiles cleanly here; a clone on a second machine was not tried |
| T02 | Generate twice | PASS | All asset GUIDs identical after the second run |
| T03 | Load all scenes | PASS | `T03_*` |
| T04 | Desktop walk and interact | PASS | `T04_*`, `T05_*` |
| T05 | Enter and exit five times | PASS | `T05_*` |
| T06 | Unsafe exit refused | PASS | `T06_*`, and the loaded case in `T10_T12_*` |
| T07 | Travel and hoist extremes | PASS | `T07_*` |
| T08 | Inspection and hazard gates | PASS | `T08_*` |
| T09 | Misaligned lock | PASS | `T09_*` |
| T10 | Lock and lift | PASS | `T10_T12_*` |
| T11 | Quick reversal | PASS | Swing peaked at 3.7° and decayed |
| T12 | Release in air | PASS | `T10_T12_*` |
| T13 | Wrong cargo, zone or rotation | PASS | Wrong zone, rotation and distance tested |
| T14 | Valid placement counts once | PASS | `T13_T14_*` |
| T15 | One penalty per incident | PASS | `T15_*` |
| T16 | Emergency stop and reset | PASS | `T16_*` |
| T17 | All levels | PASS | `T17_*` |
| T18 | Pause, retry, transitions | PASS | `T18_*` |
| T19 | Save, reload, corruption | PASS | `T19_*` |
| T20 | Focus and tracking loss | PARTIAL | Safety pause and neutral resume pass; real tracking loss NOT RUN |
| T21 | XR on device | NOT RUN | No headset. The rig, cabin entry and exit are tested without one |
| T22 | Wind in Level 3 | PASS | Mean drift 0.19 m, against 0.00 m in Level 1 |
| T23 | Quest ten-minute run | NOT RUN | No headset |
| T24 | Offline Windows and Quest builds | PARTIAL | Windows build plays fully, with no network code in the project; not tried with the network unplugged. Quest APK builds and its signature verifies, but it has not been run. It declares Android's INTERNET permission, which the game does not use |
