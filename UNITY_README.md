# SpeechBubble – Unity environment (Quest 3)

Environment: wall of shapes, target cue, speech input, and the glue to Fabiola's `BubbleRaySelector`.


## Setup

Quest Link (headset on PC) only runs on Windows.

 Mouse: aim, click = confirm. Keys: T technique A/B, N next layout, C recenter, R/B/G/Y colors, 1-4 circle/square/triangle/donut, Backspace clear.
With the headset later: install Meta XR Core SDK, add the Camera Rig (Building Blocks), Quest Link, Play.
The ray follows the right controller, **left trigger confirms** (no Meta SDK type is needed to compile).

## Files
- `StudyEnvironment`: objects on a sphere (radius 2 m) around the head, each with its own angular size, grey background, white home disc, black cue ring on the target, loads `StreamingAssets/layouts.json` (random placeholder if missing).
- `ShapeFactory`, `StudyObject`: 4 colors x 4 shapes, states Normal / Captured / Dimmed. Each object gets a sphere collider and the `Selectable` made by Fabiola.
- `SpeechReceiver`: UDP 127.0.0.1:5005, one plain word per datagram, same code path as the keyboard.
- `DemoRig`: creates `BubbleRaySelector`, gives it the speech filter, logs each selection.
- `BubbleRay/`: Fabiola's `Selectable` and `BubbleRaySelector` with 5 marked edits (`// INTEGRATION`). The same edits as a patch: `bubbleray_integration.patch` (`git apply` in the repo root). `BubbleDemo.cs` is not needed.



All distractors have the same ID as the target, so they get bigger and sparser away from the home (self-similar layout, equations 3 and 13-16 of the paper).
`tools/fitts_layouts.py` implements it, checks it, and writes `layouts.json` (10 sparse + 10 crowded). Preview: `tools/fitts_layouts_preview.png`.
Default values (placeholders for the pilot): ID = 4, A = 24 deg (target 1.6 deg wide), rho = 0.15 (sparse) and 0.6 (crowded), as in the paper's range.
On top of the paper, each distractor gets one of the 15 color/shape combinations that differ from the target, spread evenly:
saying the target's color OR its shape keeps about 20 % of the distractors (checked in the script), so the filter divides the density by about 5.

## Open points
- Distance: angular 
- Does a new spoken word replace the previous filter or combine with it? `SpeechReceiver.combineWords` (default: replace).
- Vosk returns a word only after a short silence, so B has a delay that counts in its selection time. Measure it in the pilot.
- Fitts parameters (ID, A, rho) are placeholders. 
- Objects smaller than 0.5 deg are not drawn (`MIN_SIZE`, the paper stops at 1 pixel). Check in the headset that colors are still readable.
- The trial still has to start from the home spot (rest the ray on it about 0.5 s, then show the trial). That belongs to the trial manager.

