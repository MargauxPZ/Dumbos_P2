# DigiPhant setup record: Dumbos_P2 (Team Dumbos)

Last updated: 2026-12-04

## Environment

| Item | Value |
| --- | --- |
| OS | macOS 26.5, Apple Silicon (arm64) |
| Unity editor | 6000.6.10f1 (starter reference: 6000.6.0f1) |
| Template / pipeline | Universal 3D, URP 17.6.0 |
| Input | Input System 1.20.1 |
| Python | 3.15.2 from python.org (the course asks for 3.12 or 3.14; the pinned packages install and all tests pass on 3.15) |
| Python deps | mediapipe 0.10.35, opencv-contrib-python 4.14.0.94 (the starter's pins, unchanged), plus what they pull in: numpy 2.5.5, sounddevice 0.5.6. Listed in `Tracking/requirements.txt` |

## Starter, layout and what's left out of Git

- Starter: https://github.com/kommanderpi/studentstarter.git @ `4e6dab5271c618d1c0bfb2022c41c0d37cd8d69f`
- Cloned as `DigiPhantStarter/` next to `Assets/` (git-ignored).
- Python environment: `DigiPhantStarter/Tracking/.venv` (git-ignored). Unity's launcher resolves
  `../DigiPhantStarter/Tracking/.venv/bin/python` relative to `Assets`.
- Imported from the starter with their original `.meta` files: `Assets/DigiPhant/` (tracked, 3 scripts adapted),
  `Assets/SavannahCourse/` (tracked, unchanged), `Assets/Elephant/` (**not tracked**, restored by the script).
- Pose model: the starter's `Tracking/pose_landmarker_full.task`, used in place inside the clone, not copied.
- Gesture model: MediaPipe's `gesture_recognizer.task` (float16 v1, Apache 2.0) is **not tracked**. The script
  downloads it from Google's model storage into `DigiPhantStarter/Tracking/` and checks its SHA-256
  (`97952348…0482`).

### Rebuild from a fresh clone

```bash
git clone https://github.com/MargauxPZ/Dumbos_P2.git && cd Dumbos_P2 && git lfs pull
```

```bash
./Tools/setup_tracking.sh
```

`Tools/setup_tracking.sh` does five things:
1. Clones the starter and checks out the commit above.
2. Copies `Elephant/` + `Elephant.meta` into `Assets/` if they're missing. It keeps the original GUIDs, so every
   reference in our scenes resolves.
3. Resets the starter's `bridge.py`, applies `Tracking/bridge.patch`, copies `dream_gestures.py` and its tests,
   and downloads the gesture model.
4. Builds the `.venv` from `Tracking/requirements.txt`.
5. Runs all tracking tests.

The script never touches the tracked, adapted `Assets/DigiPhant` scripts or our scenes. It's safe to run again
after a pull.

## Scene, launch and players

| Item | Value |
| --- | --- |
| Performance scene | `Assets/WhenElephantsFly/Scenes/Circus.unity` (the big top) |
| Other scenes | `Assets/WhenElephantsFly/Scenes/WhenElephantsFly.unity` (dream world, 6 levels), `Assets/StudentWork/TrialTeam_Elephant.unity` (first savannah setup) |
| Launch | Press Play in the editor. On macOS the bridge opens in a **Terminal** window (`launchThroughTerminal`), because Terminal can ask for camera access and Unity Hub can't |
| Bridge command | `.venv/bin/python -u bridge.py --no-window --people 3 --camera 0 --port 5055` |
| Camera index | 0 (built-in camera) |
| Group size | 3 (`performerCount: 3`), full body (`upperBodyOnly: 0`) |
| Ports | 5055 pose (unchanged), 5058 thumbs (dream world only), 5059 flight packet, 5060 optional mic bridge |

### Mappings: three players, one elephant

The bridge splits the unmirrored camera image into three vertical zones. If two people share a zone, the one
nearest the camera (widest shoulders) counts.

**As performed at the final presentation (voice flight on):**

| Player | Zone | Input → elephant |
| --- | --- | --- |
| Left player | left third | full-body lean to your left, arms still → bank and turn left (leaning the other way does nothing) |
| Centre player | centre, microphone (no pose tracking) | hum → the ears flap and the elephant flies forward · higher notes → rise · lower notes → descend · hum low near the platform → land |
| Right player | right third | full-body lean to your right, arms still → bank and turn right |

To set this up, open the Shift+Tab window and turn on **voice flight**. The setting is saved per computer. In
voice flight, a pitch above your middle note flaps the ears, faster the higher it goes; below the middle note the
ears glide and the elephant descends.

**The project's other mode (arms):** the centre player also flaps both arms. Flapping makes the ears flap, takes
off after about 3 strokes and gives forward speed and lift. Arms held out → glide. Both open palms at shoulder
height → brake to a hover. Humming still controls height.

If both turners lean at once, the turns cancel out. Priorities when inputs combine, in order:
1. collisions;
2. brake;
3. a confident voice;
4. the turners' steering;
5. the arms.

Missing input settles into a calm glide. Full details are in `Assets/WhenElephantsFly/FLIGHT.md`.


### Calibration, stop / restart, recovery

1. **Camera:** press Play, open the DigiPhant panel with **Tab**, choose **Camera**, group size 3, full body. Then
   **Set neutral pose (10 seconds)** with all three players standing still in their zones.
2. **Voice:** press **V** and follow the steps: stay quiet, then hum your low, middle and high notes. This is saved
   per computer, so do it once per machine and singer. Only the pitch number is used: **no audio is recorded or
   stored**.
3. **Mic problems:** **Shift+Tab** opens the mic debug window. It shows input levels, permission, a test tone and the
   likely cause. If macOS denies Unity the microphone, run the bridge and tick **From Bridge** on the
   VoicePitchTracker:

   ```bash
   DigiPhantStarter/Tracking/.venv/bin/python Tools/mic_bridge.py
   ```

4. **Stop:** stop Play. This also stops the bridge and closes its Terminal window. **Restart:** press Play again.
   **R** restarts after the finale. The circus always starts on the floor and doesn't save progress.
5. **Tracking loss:** if a player leaves the frame, their input fades out and the elephant settles into a calm glide.
   A cushion of air keeps it from crashing. When they step back into their zone, control comes back by itself. If
   people swap places, set the neutral pose again.
6. **Other keys:** **M** mutes the music, **Shift+G** turns flight assistance on or off (off by default), **F5**
   starts or stops the research recording (flight CSV + events in `Recordings/Flight`), and **H** hides the card.

### Recording the performance

We used the starter's recorder, unchanged (`DigiPhantRecording.cs`, `Tracking/encode_recording.py`; see the
starter's `RECORDING.md`):
1. In the DigiPhant panel, click **Record performance**.
2. Perform, then click **Stop recording and save**.
3. The video is written to `Recordings/<date-time-id>/performance.mp4`.

Recordings are git-ignored. The final video is linked in `README.md`.

## Changed files and why

| File | Change | Why |
| --- | --- | --- |
| `Assets/DigiPhant/Runtime/DigiPhantCameraPreview.cs` | On macOS the bridge runs in a Terminal window, and Unity watches it and reports if it stops | Unity Hub can't ask for camera access, so a bridge started by Unity was killed on the spot |
| `Assets/DigiPhant/Runtime/DigiPhantController.cs` | Static `MachineVision` master switch | Turns all camera tracking off for keyboard or simulated play |
| `Assets/DigiPhant/Runtime/DigiPhantLocomotion.cs` | Optional `externalMovement` hook (null by default, so other scenes behave as before) | Thumb-gesture walking in the dream world. Also kept as `docs/locomotion-external-movement.patch` |
| starter `Tracking/bridge.py` | `Tracking/bridge.patch`: zones, flight packet on port 5059, thumbs on 5058; pose protocol on 5055 unchanged | Three-player flight needs each player's landmarks, plus metric world landmarks for the flapper |
| `Tracking/dream_gestures.py` (new) | Zone assignment, flight packet, thumb gestures (MediaPipe Gesture Recognizer) | Same |
| `Tools/mic_bridge.py` (new) | Streams the mic to Unity over localhost UDP; nothing stored | When macOS denies Unity the microphone |
| `Assets/WhenElephantsFly/**` (new) | Worlds, circus, flight, ears, voice, game, tests | Our project |
| `TrialTeam_Elephant.unity` | `stageRadius` 15 → 30 | So the elephant can reach the whole savannah course |

No `ProjectSettings` or package changes beyond the URP template. All third-party assets are free and listed with
their licences in `Assets/WhenElephantsFly/ThirdParty/CREDITS.md`.

## Verification

**Automated (simulated input, no camera or microphone), 2026-12-04:**
- Unity flight tests: **64/64 pass**. Game tests: **84/84 pass** (all 6 dream-world levels completed by following Glow;
  the clumsy simulated player passes 40/40 circles with assistance, ~23 without).
- Tracking (Python unittest): the starter's tests plus `test_dream_gestures.py` pass.
- Fresh-clone rebuild (2026-12-04): cloned this repository into a separate folder, ran `./Tools/setup_tracking.sh`
  (starter cloned at the pinned commit, `Assets/Elephant` restored byte-identical to the starter, gesture model
  downloaded and checksum-matched, 25/25 tracking tests OK; running the script a second time also works). Then
  imported the project in Unity 6000.6.10f1 in batch mode with no compile errors:
  - `Circus.unity`: 0 missing scripts, all 124 asset references resolve, the elephant's skinned meshes are present;
  - `TrialTeam_Elephant.unity`: all references resolve;
  - flight tests 64/64 and game tests 84/84 pass in that fresh copy.

**Live (with people):**
- Final presentation: the circus was played live by the three of us (two side players leaning, the centre player
  humming). Turning was harder than expected (see Known limitations). This wasn't a logged, measured session.
- The camera bridge starts from Unity in Terminal and loads the pose and hand models on the M1 GPU (2026-12-03,
  after fixing a Terminal set to "Open using Rosetta").
- Forward and back thumb walking was confirmed in the dream world. Sideways turning was loosened afterwards and not
  re-tested.

## Known limitations

- **Turning was hard to control in the final presentation.** Small changes in a turner's inclination steered
  the elephant too much. A 3° lean starts a turn (`sideLeanDeadZone`), 14° is a full turn (`fullSideLean`), and the
  maximum turn rate is 50°/s (`maxTurnRate`). These values need calibrating with the real players: a wider dead zone,
  a longer lean range, and a gentler turn response.
- Live input isn't measured: the game was demonstrated live, but lean reading and pitch tracking haven't been
  checked against real players in a logged session. All automated checks use simulated input.
- The voice can be confused by loud music through the speakers. Keep the music low (it's at 0.35), mute it with M,
  or use headphones.
- macOS permissions depend on the app that launches each part: camera → Terminal, mic → Unity or the mic bridge.
  If Terminal is set to "Open using Rosetta", the bridge's arm64 packages fail to load. Untick it and quit Terminal
  completely.
- In the secondary dream-world scene, one decorative mesh (the Eiffel Tower's reflection in a puddle) isn't in the
  repository, so in a fresh clone it shows as empty until the world is rebuilt (**DigiPhant › When Elephants Fly ›
  Rebuild World**). The performance scene isn't affected.
- A one-off "ear NaN" error froze the ears in an early session until Play was restarted. It hasn't been reproduced.
- Frame rate was measured with the autopilot (≈55 fps at 1080p) but not on the performance machine with tracking
  running.
