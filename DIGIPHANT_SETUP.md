# DigiPhant setup record — TrialTeam_P2

Last updated: 2026-11-25

## Environment

| Item | Value |
| --- | --- |
| OS | macOS 26.5, Apple Silicon (arm64) |
| Unity editor | 6000.6.10f1 (starter reference: 6000.6.0f1; course package verified on 6000.6.3f1) |
| Template / pipeline | Universal 3D (`com.unity.template.urp-blank`), URP 17.6.0 |
| Input | Input System 1.20.1 |
| Python | 3.15.2 from python.org (`/usr/local/bin/python3.15`) |
| Python deps | mediapipe 0.10.35, opencv-contrib-python 4.14.0.94 (supplied pins, unchanged), numpy 2.5.5 |

**Python note:** The course asks for Python 3.12 or 3.14, and 3.15.2 is what's installed. The pinned
packages install on it, `pip check` is clean and all 11 supplied tests pass, so no pins were changed.
If a MediaPipe task added later has no wheel for 3.15, install Python 3.12 or 3.14 from python.org
and rebuild `.venv`.

## Starter and layout

- Starter: https://github.com/kommanderpi/studentstarter.git @ `4e6dab5271c618d1c0bfb2022c41c0d37cd8d69f`
- Clone: `DigiPhantStarter/`, next to `Assets/` (outside Assets)
- Imported, metadata preserved (not regenerated):
  - `Assets/Elephant/` + `.meta`
  - `Assets/DigiPhant/` + `.meta`
  - `Assets/SavannahCourse/` + `.meta`
- Tracking environment: `DigiPhantStarter/Tracking/.venv`
- Launcher paths (`DigiPhantCameraPreview.cs`, `DigiPhantRecording.cs`) resolve
  `../DigiPhantStarter/Tracking/.venv/bin/python` relative to `Assets`. This matches the layout, so the launchers were not changed.

## Scenes

| Scene | Purpose |
| --- | --- |
| `Assets/StudentWork/TrialTeam_Elephant.unity` | **Team working scene.** Copy of the reference scene with the savannah course injected |
| `Assets/StudentWork/TrialTeam_Elephant_BeforeSavannah.unity` | Backup made by the injector just before the course was added |
| `Assets/DigiPhant/Scenes/DigiPhant.unity` | Original reference scene (unchanged, recoverable) |
| `Assets/SavannahCourse/Scenes/SavannahEnvironment.unity` | Environment preview only, with no elephant or tracking |

## Changed files / settings

- Added the imports above, plus `Assets/StudentWork/` with the two team scenes.
- `TrialTeam_Elephant.unity`: elephant `stageRadius` 15 → 30 (student's choice, so the elephant can reach the whole course).
- No project settings, packages, mappings or tracking files were changed.

## How to run

1. Open `Assets/StudentWork/TrialTeam_Elephant.unity`.
2. Press Play. Unity starts the bridge (Editor only) and shows the camera preview. Allow
   camera access for Unity the first time.
3. Pick the group size and Full body or Seated / upper body, then Camera.
4. Click **Set neutral pose (10 seconds)**, get in position and hold still.
5. Test one control at a time, then travel along the course. Stop Play to stop the bridge.

Standalone camera test (from the project root, with Unity not in Play mode; run it in the
macOS Terminal app because macOS ties camera access to the app that starts the program):

```sh
DigiPhantStarter/Tracking/.venv/bin/python DigiPhantStarter/Tracking/bridge.py --people 1 --upper-body-only
```

- Camera index: 0 (worked in the earlier `~/My project` setup on this Mac; not yet retested here)
- Group size / mappings: reference three-person mapping, unchanged

## Obstacle course

- Injected with **DigiPhant > Savannah > Inject Course into Open Scene** (run headless through
  `SavannahCourseGenerator.InjectFromCommandLine`): layout 4, seed 20261005, course length
  144.28 units (28.45 elephant lengths), 18 trees, 4 decorative landmarks, no colliders or scripts.
- **Movement boundary:** the injector reported that `DigiPhantLocomotion.stageRadius` (15) couldn't
  reach the whole course, which needs 30. On 2026-11-25 the student chose to raise it to **30**, in
  `TrialTeam_Elephant.unity` only. The backup and the reference scene keep 15. Change it in the
  Inspector: select the elephant, then **DigiPhant Locomotion → Stage Radius**. Whether the
  elephant can actually reach the far end of the course is not yet checked in Play mode.

## "When Elephants Fly" dream world (in progress)

- Scene: `Assets/WhenElephantsFly/Scenes/WhenElephantsFly.unity`. It is generated from the untouched reference
  scene by **DigiPhant > When Elephants Fly > Rebuild World**, so hand edits are lost on rebuild.
- Details and technical decisions: `Assets/WhenElephantsFly/README.md`. Design:
  `docs/superpowers/specs/2026-11-25-dream-world-design.md`. References: `docs/references/`.
- Built so far: shared systems (camera, spatial lighting, bounds, route, render settings, panel toggle),
  region 01 (inflatable landscape), region 02 (gummy meadow), region 03 (Paris street and the impossible donut),
  region 04 (fried-egg sunset over the ocean), region 05 (sugar mountain with the giant hands and sieve), thumb steering,
  region 06 (beignet hot-air balloons over the whole world), the soundscape (M mutes music), wayfinding and the ending.
- Frame rate (standalone build, 1920x1080, Demo setting, autopilot through both regions, without MediaPipe running):
  59 fps average before wayfinding; 52.5–55.7 fps with it (95th percentile 23–25 ms) on runs with the Mac otherwise idle.
  One run measured 18 fps while other apps were active, so measure again on the demo machine with tracking running.
- Wayfinding: guide bubble, light current through the lagoon, edge chevron and start hint (see the scene README).
- With the mountain added: off-screen autopilot run, 206/206 m, finale and restart logged. On-screen 1920x1080 runs
  measured 48.4 fps average (95th percentile 24.8 ms) over the first 138 m; the full-length on-screen runs were closed from
  outside before finishing, so frame rate near the mountain at 1080p is not yet measured. Check it in Play.
- With the balloons added (2026-11-26): on-screen 1920x1080 autopilot, 55.2 fps average, 95th percentile 21.7 ms
  (46 fps), 2 of 2207 frames below 30 fps over 177 m; off-screen run 206/206 m with finale and restart logged.
- Known trade-off (decided 2026-11-27: keep): the whole circuit fits within the 50 m walking radius, so Paris and the donut
  can be seen from the start. The team chose to keep them as a landmark that draws players forward.
- With the ocean added: standalone autopilot run, 206/206 m, finale and restart logged, 55.0 fps average (99th percentile 24.4 ms).
- With Paris added: standalone autopilot run, 206/206 m, finale and restart logged, 55.6 fps average (99th percentile 23.7 ms).
- Ending: a golden ring at the end of the 206 m route triggers a finale, and R (or 25 s) restarts. Verified in a standalone
  autopilot run: 206/206 m reached, finale and restart both logged, 58.3 fps average (95th percentile 20 ms).
- In this scene only: `stageRadius` is 50 (set by `DreamWorldBounds`) and DigiPhant's camera follow is off,
  replaced by `DreamCameraRig`. **Tab** toggles the DigiPhant panel; **F9** switches Demo and Portfolio rendering.
- Review screenshots: `Captures/inflatables-review/`. Frame-rate reports: `Captures/perf-*.txt`.
  `Builds/` and `Captures/` are local outputs and should not be committed.

## Thumb steering (team change to the controls)

- Requested by the team: thumbs replace raised-hand travel and shoulder-tilt steering in the dream scene.
- Bridge: `DigiPhantStarter/Tracking/dream_gestures.py` (new) plus about 15 added lines in `bridge.py`
  (`docs/bridge-thumb-gestures.patch`). It runs MediaPipe's Gesture Recognizer (`gesture_recognizer.task`, Apache 2.0)
  on the same frames and sends P1's thumb command to UDP port 5058. The pose protocol on 5055 is unchanged.
  Tests: `test_dream_gestures.py`, plus the original 11 tests (19 in total, all passing).
- Unity: `DigiPhantLocomotion` gained an optional `externalMovement` hook (`docs/locomotion-external-movement.patch`);
  nothing else uses it, so the course and reference scenes behave as before. `DreamThumbControl` (dream scene only) uses it.
- These edits live in the instructor's clone. Keep the two patch files in the team repo so they can be reapplied.
- Live check: forward and back confirmed by the student; sideways turning was loosened after feedback and still needs a live re-test.

## Verification

**Static and automated checks (done 2026-11-25):**
- Starter and `Assets/` copies are byte-identical. All 124 `asset-checksums.json` entries match,
  including `Tracking/pose_landmarker_full.task`.
- `pip check`: clean. `import cv2, mediapipe` works on 3.15.2. Python unittest: 11 tests OK.
- Unity headless import and compile: no `error CS`, exited 0.
- Savannah validations:
  - `SAVANNAH_VALIDATION_OK` (deterministic layout)
  - `SAVANNAH_SCENE_COPY_OK`
  - `SAVANNAH_INJECTION_OK` (same scene path, unchanged student settings, exact backup, repeat/reload passed)
  - `SAVANNAH_BUNDLE_OK` (all dependencies inside `Assets/SavannahCourse`)
- Backup present: `Assets/StudentWork/TrialTeam_Elephant_BeforeSavannah.unity`.

**Not yet verified (needs the editor, a camera and/or performers):**
- Opening the team scene in the editor, and whether materials render (no pink).
- Play mode: Unity-launched bridge, camera permission for Unity, preview, neutral calibration,
  one elephant response, travelling the course and hitting the 15-unit boundary.
- Tracking loss and recovery, and the three-person mapping with real people.
- Recording and MP4 export (RECORDING.md), and the team Git repo (STUDENT_GIT.md).

## Earlier setup

An earlier test integration lives in `~/My project`, made from the tutorial template with Python 3.9.
It has been superseded by this project and can be deleted once you're happy with this one.
