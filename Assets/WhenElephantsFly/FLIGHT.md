# When Elephants Fly: embodied flight

This document covers how the player flies the elephant with their arms, posture, hands and voice. The levels, stars and scoring built on top of it are in `GAME.md`. Everything lives in
`Assets/WhenElephantsFly`. The DigiPhant scene, DigiPhant scripts and `Assets/Elephant` are not modified.
The tracking bridge gains one extra UDP packet; its existing protocol is unchanged.

## Playing

1. Start the camera bridge as usual. Three players stand side by side, one in each third of the camera preview
   (the bridge draws the zones):
   - **left third, the left turner:** leans to their left to turn left;
   - **centre, the flapper and singer:** arms, flapping, gliding and the palm brake, and hums into the microphone;
   - **right third, the right turner:** leans to their right to turn right.

   `DigiPhantStarter/Tracking/bridge.py` sends one extra packet on base port + 4 (5059) with the flapper's arm,
   shoulder and hip landmarks, their open palms, and both turners' landmarks. If two people share a zone, the one
   nearest the camera counts.
2. Press Play in `Scenes/WhenElephantsFly`.

| Your body | The elephant |
| --- | --- |
| Flap both arms repeatedly | Ears unfold and flap. The body bounces, and after about 3 strokes of effort the feet leave the ground. In the air, flapping drives it forward and fights gravity: full-effort strokes hold altitude (lift pulses on each downstroke), weaker ones slowly sink |
| Arms held out like an aeroplane | Ears spread, glide: gravity pulls it down a shallow slope, diving gains speed and speed gives lift; from a standstill it drops until the ears catch air |
| Left turner: lean your upper body to your left · Right turner: lean to your right | Bank and turn left / right (leaning the other way does nothing; both leaning cancel out); the ears answer asymmetrically. Measured as the hip→shoulder angle; if a turner's hips are out of frame, their shoulder tilt is used |
| Both open palms in front at shoulder height, held briefly | Brake to a hover; the ears make small stabilising strokes |
| Hum high / middle / low (your own calibrated notes) | Rise / hold altitude / descend. Without flapping gravity always wins, so the middle note only holds altitude while flapping |
| Hum low near solid ground | Land: the elephant slows, stretches its legs, folds its ears and touches down |

Keyboard (simulated player, no camera or microphone needed):

- **Space** flap
- **G** glide
- **A / D** tilt
- **W / S** lean
- **B** palms
- **↑** hum high, **N** hum middle, **↓** hum low

Other keys:

- **F2** details
- **F5** start/stop recording
- **V** guided voice calibration (quiet, then low / middle / high notes; saved per machine)
- **Shift+G** flight assist on/off (off by default)
- **H** hide the card
- **Tab** DigiPhant panel (unchanged)

## From a human body to an elephant body

The player's arm is mapped joint by joint onto the ear, continuously, without triggering canned animations:

| Human | Elephant ear | How |
| --- | --- | --- |
| Shoulder: upper-arm elevation (0° hanging … 90° horizontal … 180° up) | Ear root raise (hanging → level → up) | `raise = (elevation − 90°) × gain`, clamped |
| Elbow bend | Middle third of the ear folds down and sweeps back | `fold = elbow × elbowFold`, spread over the middle bones |
| Wrist (forearm relative to the upper arm) | Outer third / tip | `tip = wrist × wristGain` |
| Stroke speed | Feathering (the leading edge dips on the downstroke) | twist ∝ raise velocity |
| Turners' lean | Banking: inner ear lower, outer ear higher | asymmetric raise and sweep |

Each ear is a chain of 8 bones skinning a 4 m membrane, so the span is about twice the body length. The membrane has a rounded
planform, an elliptical (rounded-edge) section, a slight cup, grey skin outside and pink veined skin inside. Every bone
follows its target through a damped spring whose frequency falls from the root (6 Hz) to the tip (2.6 Hz). This gives
the procedural delay toward the tips: they lag, overshoot slightly and flutter with airspeed (fabric-like).
Constraints keep the ears out of the torso and off the floor. Standing, each ear is folded to a large, natural
elephant-ear size (50 % of its length, 82 % of its width, `restLength` / `restWidth`). It hangs from high on the head,
top edge level with the crown, and stands slightly off the neck and shoulder (`hangDroop` 72°, `hangSweepBack` 12°).
Every few seconds both ears fan gently out and back, as resting elephants do (`idleFan`, `idleFanPeriod`).
The ears unfold to full size as the player raises or flaps their arms.

**The candy elephant.** On Rebuild World the scene's elephant is restyled as a soft blue-grey gummy baby elephant in a circus costume (`CandyElephant`):
- **Body and ears:** the `Gummy Character` shader. It gives a gel colour that deepens with thickness, light shining through, a glow along thin edges and a soft rim, and keeps the original texture as detail so the eyes and wrinkles read.
- **Ears:** big, round and floppy (they stay large at rest), more translucent than the body, with a blush-pink inner side.
- **Eyes:** big cartoon eyes (white, blue iris, pupil, two catch-lights), on the eye bones.
- **Costume:** a little floppy yellow felt hat with a pom-pom on the crown and a red-and-yellow ruffled collar at the narrowest part of the neck, both fitted to the posed mesh; `CostumeWobble` gives them cartoon follow-through.
- **Original asset:** `Assets/Elephant` is not touched.
- **Gummy feel:** `CandyJiggle` gives a soft squash on take-off, landing and each stroke.
- **Flock:** `FlightBirds` is a small flock (7 birds) that keeps the elephant company, driven by the flight states:
  - it rises from below at take-off and flies with the elephant while flying, gliding and hovering;
  - the birds orbit the sides, ride above or trail behind, swapping places now and then;
  - they stretch out with speed and draw in when hovering;
  - they peel away and fade on landing;
  - they have no colliders and keep out of the camera's line to the elephant.

The elephant stays a quadruped. In the air its legs dangle and trail with speed, then reach for the ground before
touchdown. The trunk and tail sway. The body pitches with climb and lean, rolls with banking, and bounces with each
downstroke.

### Why these signals

- **Flapping** is detected from turning points of the mean arm elevation, with hysteresis (a stroke must travel
  ≥ 28°). It counts only if both arms move the same way most of the time, so alternating, walking-style swings are not
  flaps. A single raised-arm pose never takes off: take-off needs accumulated effort and at least 3 cycles.
- **Three zones.** The bridge picks one person per third of the unmirrored frame by shoulder centre. In zones mode
  (`zones: 1` in the packet) only the two turners steer (each in their own direction only), and forward/back lean is ignored (no speed control from the body),
  so the flapper's posture never turns the elephant.
- **Sideways lean** (each turner) is the image-plane angle of the hip→shoulder line, against that turner's calibrated neutral
  (`fullSideLean`, `sideLeanDeadZone`). Without visible hips it falls back to shoulder tilt.
- **Shoulder tilt** (single-player packets without zones) uses the 2D image (the most stable monocular cue). Landmark sides are the person's own
  (MediaPipe on the unmirrored frame), so left and right are correct even when a preview is mirrored.
- **Forward/back lean** uses MediaPipe's metric world landmarks: the angle of the hip→shoulder vector in depth,
  relative to the calibrated neutral pose. When the hips are not visible it falls back to the apparent shoulder width
  (leaning toward the camera makes the shoulders look wider). Both are monocular estimates; see "Live testing" below.
- **Brake** requires the Gesture Recognizer's `Open_Palm` on both hands, wrists near shoulder height, hands in front
  (elbows bent, not spread like a glide), no flapping, held 0.35 s, with a 0.25 s release.
- All arm angles pass through one-euro filters, and every channel has a dead zone. Raw coordinates never move the elephant.

### Voice

YIN pitch detection (fundamental frequency, not loudness) runs on the latest ≈46 ms microphone window.
The level only decides whether a voice is present: it must be above the calibrated ambient noise × 2.5, so soft
humming works. Unreliable estimates are rejected by:

- a confidence filter;
- isolated octave jumps against a running median (a sustained jump is accepted as real);
- a limit of 36 semitones per second;
- smoothing.

Pitch is normalised in semitones against **this player's** low, middle and high notes, so −1 is their low note,
0 their middle and +1 their high. A dead zone around the middle note (±0.25) adds no climb or descent (so it holds altitude while flapping;
gliding still drifts down). Outside it the push is proportional: the further from the middle note, the faster the climb or descent,
reaching full strength at the calibrated high / low note. While the player sings, flapping always holds altitude, so the pitch alone sets
how fast the elephant rises or sinks. After the voice stops,
an 0.8 s grace period holds altitude while the player breathes; then voice control hands back to flapping or gliding.
Silence never causes a crash: a cushion of air levels the elephant off above the floor unless it hums low to land. Audio is never stored: only the pitch estimate and its confidence are logged.

### Priorities when inputs combine

1. Collisions and ground contact: soft bump and slide, then reduced steering for 0.8 s; the floor is never crossed.
2. A confirmed brake overrides propulsion.
3. Confident voice decides vertical movement.
4. The turners' leans steer.
5. Arms drive the ears and propulsion.
6. Missing or unreliable input settles into a calm glide. Ears stay spread, the elephant levels off 3.5 m above
   landable ground, and it hovers 2.2 m over water.

Landing only happens on purpose (a low note near landable ground). Water, the lagoon and slopes steeper than about 37°
are not landable. Near the edge of the 380 m flight area the elephant turns gently back; the ceiling is 420 m, high
enough to see the giant hands and sieve.

## Components

| Component | Role |
| --- | --- |
| `ElephantFlight` (on Elephant Travel) | State machine (Grounded, Preparing, TakingOff, Flying, Gliding, Hovering, Landing), physics, collisions, body pose, legs, trunk, tail |
| `EarWings` (on the elephant model) | Procedural ear rig: mapping, springs, floor and body constraints |
| `BodyFlightTracker` | UDP landmarks → arm angles, flap, glide, bank, lean, brake (configurable thresholds, calibration) |
| `VoicePitchTracker` | Microphone → YIN → calibrated pitch → vertical command |
| `SimulatedFlightInput` | Keyboard player, and `Synth()` for scripted tests |
| `FlightInputHub` | Chooses the source per channel (live, keyboard or scripted) and labels it |
| `FlightHud` | Corner readout (flap, voice and veer bars), toasts, details (F2) |
| `FlightEffects` | Wind trails from the ear tips, take-off sparkles, landing dust |
| `FlightRecorder` | Research data (below) |
| `FlightTerrain` (`Flight Terrain.asset`) | Baked floor heights and landability on a 2 m grid |
| `FlightDemo` | Scripted autopilot for play-loop checks (`-dreamFlightDemo`) |

All thresholds and sensitivities are Inspector fields on these components (Systems ▸ Flight, and Elephant Travel).
The builder (`EarWingBuilder`, `FlightSetup`) regenerates everything on **Rebuild World**. Change defaults in code,
or tweak in Play mode and copy the values back.

## Research data

`Recordings/Flight/` (next to `Assets` in the editor; the app's data folder in a build), one set per session:

- `flight_<stamp>.csv`, sampled at 20 Hz:
  - time, flight state, position, heading, altitude, floor and landability;
  - horizontal speed, vertical speed, bank, take-off charge;
  - body source, tracking, flap effort, rate and cycles, glide, bank, lean, brake, gesture;
  - both arms' elevation, elbow and wrist angles, raw shoulder tilt and torso lean (degrees), hips visible;
  - voice source, voice, normalised pitch, vertical command, pitch (Hz), raw pitch, confidence, RMS level;
  - collision count;
  - optionally P1's raw 2D landmarks (`includeRawLandmarks`).
- `flight_<stamp>_events.jsonl`: take-offs, landings, collisions, tracking lost or regained, state changes.
- `flight_<stamp>_summary.json`: duration, airborne time, take-offs, landings, collisions, interruptions; `audioStored: false`.

## Testing status

**Simulated input** (no camera, no microphone):

- *DigiPhant ▸ When Elephants Fly ▸ Diagnostics ▸ Run Flight Tests* runs 52 checks:
  - YIN accuracy on synthetic voices;
  - the voice pipeline (calibration, dead zone, soft humming, octave glitches, breathing grace);
  - the body tracker on synthetic MediaPipe landmark streams (flap rate and cycles, walking swings rejected,
    a single raised pose rejected, glide, tilt, lean, palms, tracking loss);
  - a scripted flight in the real scene (take-off, climb, level glide, turns, speed, brake and hover, vertical hover,
    silent glide, flying home, landing, second take-off; no sudden altitude steps);
  - research files.
- A test player with `-dreamFlightDemo` runs the same kind of script through the real Play loop.

**Live tracking (MediaPipe camera and microphone): not yet tested with a person.** Check these first:

- the sign and size of forward/back lean from world landmarks, and the shoulder-width fallback;
- the brake hand positions;
- flap detection for different arm styles and speeds;
- pitch detection with each player's voice and the room's noise.

Tune `BodyFlightTracker` and `VoicePitchTracker` in the Inspector during that session.
