# Demo script (about 5 minutes)

Run `Builds\Windows\PortCraneVR.exe`.

1. **Menu (20 s).** Three levels, saved results, settings. "It is fully offline."
2. **Level 1 briefing and inspection (60 s).** Start. First get into the cabin without inspecting and try to move: the crane refuses and says why. Exit with X. Follow the blue arrow to the three boards, press E, mark each OK.
3. **Enter the cabin (20 s).** Walk to the CRANE ACCESS post, press E. Point out the fade and the working levers.
4. **The lift (90 s).** Hold E to about 9 m. Move over container A1 until the cabin display dot turns green. Let the swing settle, hold Q until it rests, press F.
   Raise to 7 m, push the trolley hard, then let go. "That swing is physics, a joint with a real pendulum, not an animation."
   Press F in the air: refused, minus 10.
5. **Place and park (60 s).** Lower into zone A1, press F. The outline turns green and the distance from centre appears. Drive back to the blue box, stop, press X.
6. **Results (30 s).** Sign the final check board. Show score, placement error, and the advice, which names the unsafe release.
7. **Level 3 (30 s).** Show the flag and wind reading. "Four containers, 25 cm tolerance, wind that pushes the load."

Short on time, or worried about nerves? Run the autopilot command from the README. It plays all three levels by itself.

Likely questions:
- *Is the container parented to the hook?* No. The spreader hangs from a ConfigurableJoint; the container is held by a FixedJoint.
- *How is the score protected from double counting?* One penalty per incident, with a cooldown and, for swing, a lower re-arm angle.
- *Does it hold 72 FPS on Quest?* Not measured unless someone has filled in DEVICE_PROFILING.md.
