# Device profiling

## Quest 3: NOT RUN

No headset was connected. The target (72 FPS for ten minutes in Level 3, CPU and GPU under 13.9 ms) is **unverified**. Windows frame rates below say nothing about Quest.

### How to run it (about 20 minutes)

1. `adb install -r Builds\Quest\PortCraneVR.apk`, then start the game.
2. Open Level 3 from the menu.
3. Start logging: `adb logcat -c` then `adb logcat -s VrApi > quest_level3.txt`. If that stays empty on your headset software, use the Performance HUD of *OVR Metrics Tool*.
4. Play ten minutes: enter the cabin, raise to full height, look across the yard, then carry containers.
5. Fill in the table.

| Measure | Target | Result |
|---|---|---|
| Average FPS | 72 | NOT RUN |
| Lowest 1-second FPS | 72 | NOT RUN |
| CPU frame time | < 13.9 ms | NOT RUN |
| GPU frame time | < 13.9 ms | NOT RUN |
| Dropped frames in 10 minutes | few | NOT RUN |
| Headset OS version, battery, room temperature | | NOT RUN |

If it misses: lower URP *Render Scale* to 0.9 in `Settings/Mobile_RPAsset`, then shorten *Shadow Distance*, then bake the lighting.

### Headset functions to check by hand: all NOT RUN

- [ ] Menu panel readable; trigger presses buttons; *Headset check* shows OK for headset and both controllers
- [ ] Teleport works on the ground; refused on rails, cargo, water and red areas
- [ ] Snap turn is 30°
- [ ] Both levers grip, move the crane, and spring back; a held lever overrides the stick
- [ ] Lock, stop, reset and exit buttons work; vibration on lock, warning and impact
- [ ] Wrist tablet opens with Y and is readable
- [ ] Seated calibration puts the eyes at standing height
- [ ] Hiding a controller for a second in the cabin pauses the game; Resume works after it returns
- [ ] Taking the headset off and on pauses, then resumes
- [ ] Comfort after ten minutes, from at least two people

## Windows

Autopilot run of the built game, 14 December 2026, Intel Iris Xe, 1600x900. Physics ran at 3x speed and screenshots were taken, so treat these as rough.

| Level | Average FPS | Worst frame |
|---|---|---|
| 1 | 101 | 47 ms |
| 2 | 101 | 47 ms |
| 3 | 95 | 43 ms |
