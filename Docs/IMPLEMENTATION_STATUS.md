# Implementation status

14 December 2026.

| Part | Status |
|---|---|
| Menu and three levels with 1, 3 and 4 transfers | Done, tested |
| Crane physics, lock, release, limits, emergency stop | Done, tested |
| On foot, cabin entry and exit (desktop) | Done, tested |
| Inspections, hazards, restricted areas, scoring, results | Done, tested |
| Saved progress, with recovery from a damaged file | Done, tested |
| Wind and flag, audio, spoken guidance | Done; wind tested, sound not listened to |
| VR rig, teleport, levers, wrist tablet, vibration, tracking pause | Written, **not tested on a headset** |
| Windows build | Built with the Blender models and played end to end by the autopilot |
| Quest APK | Built, 47 MB, signature checked. **Not run on a headset** |
| Quest profiling | Not run |

## To finish

1. Install the APK (README) and do the headset checklist in DEVICE_PROFILING.md.

## Differences from the proposal and plan

| Planned | Built | Why |
|---|---|---|
| Baked lighting and probes | One realtime sun, short shadows | Simpler; bake it if Quest misses 72 FPS |
| LODs | None; the models are already low-poly | Add if profiling needs it |
| XR Grab Interactable for inspected objects | Point and trigger at inspection boards | The same task without loose physics objects |
| Headset check before play | A *Headset check* button in the menu | It does not block play |
| Placement penalty per transfer | Averaged over transfers, 15 at most | Otherwise four good placements could fail Level 3 |
| "Unnecessary movement" penalty | Left out | Not clearly measurable, which the plan allows |
| 22 m span, 15 m hoist height, 20-foot containers | 24 m span, 22.7 m hoist height, 40-foot containers | Matches the team's Blender models at real size |
| Spreader free to rotate | Rotation locked, swing only | Keeps the load stable |
