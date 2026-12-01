# Handoff: Dumbo's Flying Circus environment

Branch: `sonika/dumbo-circus` · Written: 2026-11-30 · Base commit: `0cf0788` on `main`

This file is for a teammate, and their coding agent, who will build the flying-circus environment. Part 1 is
setup. Part 2 lists what already exists in the project and how to build without breaking it. Part 3 is the brief
to give the agent, together with Part 2 (or just point the agent at this file).

Nothing for the circus has been built yet. `Assets/DumboCircus/` does not exist.

---

## Part 1: Set up your machine (about 15 minutes)

1. **Unity 6000.6.10f1** (the project's version). Install it through Unity Hub.
2. **Git LFS is required.** Textures, models, audio and the MediaPipe `.task` models (91 files) are stored in
   LFS. Without it, Unity shows missing meshes, pink textures and no sound.
   - With Homebrew: `brew install git-lfs`. Without it: download the macOS arm64 zip from
     https://git-lfs.com, unzip it and run its `install.sh` (or copy the `git-lfs` binary into a folder on your PATH).
   - Then run `git lfs install` once.
3. **Get the branch, with Unity closed:**
   ```sh
   cd TrialTeam_P2            # your existing clone (or: git clone https://github.com/MargauxPZ/TrialTeam_P2.git)
   git fetch origin
   git switch sonika/dumbo-circus
   git lfs pull
   ```
   Check: `Assets/Elephant/Textures/Elephant_D.png` should be about 23 MB, not about 130 bytes.
4. **Tracking:** run `./Tools/setup_tracking.sh`. It clones the course starter into `DigiPhantStarter/`
   (at commit `4e6dab5`), applies the team's tracking patch, creates `DigiPhantStarter/Tracking/.venv` and
   runs the tests. Expect `Ran 21 tests … OK`. Run it **after** `git lfs pull`, because it copies
   `Tracking/gesture_recognizer.task`.
5. Open the project in Unity Hub and wait for the first import to finish. Open
   `Assets/WhenElephantsFly/Scenes/WhenElephantsFly.unity` once to confirm the elephant and world render.

`DIGIPHANT_SETUP.md` has the full setup record, including the versions and checks done on 2026-11-30.

---

## Part 2: What already exists and what to reuse

### Folders: what you may change

| Path | Owner | Rule for the circus work |
| --- | --- | --- |
| `Assets/DumboCircus/` | **Circus work (new)** | Build everything here |
| `Assets/Elephant/` | Vendor elephant rig, animations and prefab (shared) | Read only. Reference it; never edit or re-import it |
| `Assets/DigiPhant/` | Starter receiver, calibration, locomotion and recording (shared). `Runtime/DigiPhantLocomotion.cs` contains a team change | Read only |
| `Assets/WhenElephantsFly/` | Team dream world: flight, voice, ears, game | Read only. Its classes may be *used*, not edited |
| `Assets/SavannahCourse/`, `Assets/StudentWork/` | Starter course and team savannah scene | Read only |
| `Assets/Settings/`, `Packages/`, `ProjectSettings/`, the build scene list | Shared project settings | Don't change without asking the team |
| `Tracking/`, `Tools/`, `DigiPhantStarter/` | Team tracking patch and setup; the instructor clone (git-ignored) | Don't change. A tracking protocol change needs team agreement |

### The team already has flight, voice pitch and ear flapping

`Assets/WhenElephantsFly/FLIGHT.md` documents the system in full. Read it before designing any input or flight
code. The brief below asks the agent to check for existing flight and pitch systems; these are them.

| Need in the brief | Existing component (namespace `WhenElephantsFly.Flight`) |
| --- | --- |
| Flight state machine, physics, collisions, trunk/tail/legs pose | `ElephantFlight` (Grounded, Preparing, TakingOff, Flying, Gliding, Hovering, Landing) |
| Hum high, middle or low to rise, hold or descend (calibrated per player) | `VoicePitchTracker` (YIN on the microphone; audio never stored) |
| Arm flapping, glide, shoulder-tilt banking, lean, open-palm brake | `BodyFlightTracker` (UDP landmarks on port **5059**) |
| Ears as wings | `EarWings` plus the generated ear meshes in `Assets/WhenElephantsFly/Meshes/` |
| Keyboard fallback | `SimulatedFlightInput`: Space flap, G glide, A/D tilt, W/S lean, B palms, ↑/N/↓ hum high/mid/low |
| Choosing the input source per channel (live, keyboard or scripted) | `FlightInputHub` |
| Session data (CSV at 20 Hz, JSONL events, JSON summary) | `FlightRecorder` writes to `Recordings/Flight/` |
| Scripted test flights | `FlightDemo`, and **DigiPhant › When Elephants Fly › Diagnostics › Run Flight Tests (simulated input)** |

Coupling to check before reusing it:

- `ElephantFlight` looks up a `DreamWorldBounds` in the scene (`FindAnyObjectByType`) and has a
  `FlightTerrain terrain` field that uses baked floor heights from `Assets/WhenElephantsFly/Flight Terrain.asset`.
  The circus needs its own bounds and floor. Find out whether `ElephantFlight` works without them, or provide
  equivalents from `Assets/DumboCircus/`. Don't edit `ElephantFlight` itself; if it truly can't be reused,
  stop and ask the team.
- These components are normally wired up by the dream world's builder (`FlightSetup`, `EarWingBuilder`, run by
  **Rebuild World**). The circus builder should do its own equivalent wiring in its own scene. **Never run
  Rebuild World** for the circus: it regenerates the team's dream-world scene.
- **Not yet supported by tracking:** "closing the hand" for grabbing. The bridge sends open palms (5059) and
  thumb gestures (5058), but no closed fist. Options, best first: (1) map grab and release to existing signals
  (for example, open-palm hold = release, and grab automatically when the trunk is in range); (2) use the thumb
  gesture channel; (3) extend the bridge. Option 3 changes `Tracking/bridge.patch` and needs team agreement.

### Ports (one bridge serves every scene, and only one bridge runs at a time)

| Port | Data |
| --- | --- |
| 5055 / 5056 / 5057 | Starter pose signals, Unity → Python commands, camera preview JPEGs (`DigiPhantStarter/INTEGRATION.md`) |
| 5058 | Team thumb gestures (`dream_gestures.py`) |
| 5059 | Team body-landmark packet for flight (`BodyFlightTracker`) |

### DigiPhant menu items that already exist

Use a new `DigiPhant/Dumbo Circus/…` submenu. Don't run these existing items while doing circus work:
**When Elephants Fly › Rebuild World**, **Game › Regenerate Level Layout**,
**Savannah › Inject / Regenerate Course**, **Create New Template Scene** and **Add Locomotion To Open Scene**
(they write or replace scenes and assets).

### Points where the brief needs adjusting for this project

1. **"Create a backup of the current scene"**: copy scenes into `Assets/DumboCircus/Backups/`. Don't create
   or modify files next to the originals.
2. **"Use the existing working elephant scene as its foundation"**: base the circus scene on a *copy* of
   `Assets/DigiPhant/Scenes/DigiPhant.unity`, as the dream world does. Don't base it on
   `WhenElephantsFly.unity`, which is generated and very large. Then add the flight components from the table above.
3. **"Hand closing to grab"**: see the tracking note above.
4. **Session logger**: write to `Recordings/DumboCircus/` in the editor, or `Application.persistentDataPath` in a
   build. `/Recordings/` is git-ignored. You may reuse `FlightRecorder` and add circus events (checkpoints, grab attempts,
   grabs, releases, falls, zone times) through a separate component.
5. **Original design**: the circus is *inspired by* Dumbo. Keep the elephant, characters, music and logos original.
   Don't recreate Disney's character designs, scenes or branding.
6. **Generated output, not hand edits**: as with the dream world, the circus scene content should come from
   **DigiPhant › Dumbo Circus › Build Environment**. Write the builder so it can run again without
   duplicating objects or touching anything outside the `DumboCircusEnvironment` root.

### Git workflow for this branch

- Commit only `Assets/DumboCircus/**` (with `.meta` files) and documentation. Check `git status` before each
  commit. If `Assets/Settings/UniversalRenderPipelineGlobalSettings.asset` shows as modified after quitting
  Unity, leave it out (`git restore` it). That's a known side effect of the editor, not circus work.
- Don't commit `Library/`, `Builds/`, `Captures/`, `Recordings/` or `DigiPhantStarter/`. They're already ignored.
- Scenes don't merge well. Only one person should edit or regenerate `Dumbo_FlyingCircus.unity` at a time.
  Pull before you start, and push when you're done.
- Push to `sonika/dumbo-circus` and open a pull request into `main` only when the team agrees.

### Still unchecked as of this handoff

- After the LFS pull on 2026-11-30, no one has yet confirmed in the editor that the team scenes render
  correctly (no pink materials, ears present).
- Play mode with camera tracking, microphone pitch control and the thumb steering re-test.

---

## Part 3: Brief for the coding agent

Paste everything below into the agent, together with Part 2 above.

> **Hard rules (these override the brief where they conflict):**
> - Do not modify, delete, re-import or rebuild anything in `Assets/Elephant/`, `Assets/DigiPhant/`,
>   `Assets/WhenElephantsFly/`, `Assets/SavannahCourse/`, `Assets/StudentWork/`, `Tracking/`, `Tools/` or
>   `DigiPhantStarter/`. Do not change `Packages/`, `ProjectSettings/`, `Assets/Settings/` or the build scene
>   list without asking.
> - Build everything only inside `Assets/DumboCircus/` and its scene
>   `Assets/DumboCircus/Scenes/Dumbo_FlyingCircus.unity`. Put editor tools under the menu
>   `DigiPhant/Dumbo Circus/…`.
> - Never run **DigiPhant › When Elephants Fly › Rebuild World** or the other scene-writing menu items listed in
>   Part 2.
> - Reuse the existing `WhenElephantsFly.Flight` components (flight, voice pitch, body tracking, ears, keyboard
>   fallback, recorder) by reference instead of writing competing controllers. If one can't be reused
>   without editing it, stop and ask.
> - Keep all characters, the elephant's look, music and branding original. The circus is inspired by Dumbo,
>   not a recreation of the Disney film.
> - Report static checks, automated tests and live (camera, microphone, Play mode) observations separately.
>   Never claim a check passed unless it was run.

# DigiPhant — Dumbo's Flying Circus

## 1. Project context

You are working inside my existing Unity DigiPhant project, which uses MediaPipe computer vision to translate human movements into an animated, rigged elephant.

The original project repository is:

https://github.com/kommanderpi/studentstarter

Our interpretation of the project is inspired by Dumbo, the flying circus elephant. Unlike the original obstacle course, which is designed around a quadrupedal elephant walking on the ground, our environment must be designed around an elephant capable of flight.

We are creating a proxy-driven behavioral simulation in which a human learns to inhabit a fictional, anatomically incompatible body.

The primary interaction is that the pitch of the human's singing controls Dumbo's vertical movement.

The environment should allow Dumbo to learn to fly, navigate aerial obstacles, grab suspended trapezes with his trunk, release them, and fly toward the next trapeze.

## 2. Inspect the existing project first

Before implementing anything:

- Locate the Unity project root containing Assets, Packages, and ProjectSettings.
- Inspect the current Unity version and Universal Render Pipeline configuration.
- Read the DigiPhantStarter documentation, including README.md, AGENT_SETUP.md, and INTEGRATION.md.
- Inspect the existing elephant rig, animations, movement controller, camera, MediaPipe integration, and movement boundaries.
- Identify how the elephant's root position and rotation are currently controlled.
- Check whether flight, audio pitch detection, trunk movement, and grabbing have already been implemented.
- Preserve all existing custom scripts, tracking integrations, animations, and controls.
- Create a backup of the current scene.

Create a separate scene called `Dumbo_FlyingCircus.unity` using the existing working elephant scene as its foundation.

Do not create a replacement elephant or unnecessarily rewrite the existing controller.

## 3. Environment concept

Build a large, surreal, open-air vintage circus environment.

Do not restrict the entire experience to a single circus tent. Instead, imagine a circus landscape containing multiple performance arenas connected by an aerial obstacle course.

The environment should feel like a playground built specifically for an elephant that can fly.

The ground establishes the circus atmosphere, but the actual gameplay occurs primarily in the air.

The world should contain:

- Large striped circus tents.
- Circular performance arenas.
- Tall circus poles and support structures.
- Suspended trapezes.
- Giant aerial hoops.
- Floating or suspended performance platforms.
- Decorative flags and bunting.
- Circus caravans around the perimeter.
- Elevated towers.
- Large theatrical curtains.
- A final grand performance arena.

The environment should be spacious, legible, and intentionally designed around the elephant's scale, turning radius, and flight speed.

Avoid conventional ground-based maze walls.

## 4. Art direction

Create a visually cohesive, stylized 3D environment inspired by vintage European circuses, theatrical stage design, and surreal children's storybooks.

Use the following color palette:

- Circus red: #B7463C
- Warm ivory: #F5E6CB
- Muted gold: #C9A35E
- Deep burgundy: #692D3D
- Dusty teal: #668F91
- Soft sky blue: #C3DBE5
- Warm ground: #DCC5A5

Use smooth, rounded geometry, large recognizable silhouettes, simple materials, and carefully placed decorative elements.

The environment should feel playful, magical, and slightly surreal, not like a realistic amusement park or a collection of unstyled Unity primitives.

Use:

- Striped circus architecture.
- Brass-colored hoops.
- Red and gold trapezes.
- Soft directional lighting.
- Gentle atmospheric fog.
- Subtle clouds.
- Warm spotlights at important destinations.
- Flags moving gently in the wind, if practical.

Keep decorative objects away from the primary flight paths.

Generate assets procedurally using Unity meshes, primitives, and materials wherever possible. Do not depend on paid asset packs or unavailable external assets.

## 5. World layout

Use a large landscape with six interconnected zones.

As an initial layout, assume a world approximately 180 Unity units long, 100 units wide, and 60 units tall.

These dimensions are provisional. Inspect the actual elephant size and flight speed before determining final distances and obstacle dimensions.

Make all important dimensions configurable through the Unity Inspector.

### Zone 1 — The circus entrance

A circular circus arena surrounded by small tents, flags, and caravans.

Place Dumbo on a low, decorated circular pedestal.

This is the starting point and tutorial area.

Provide generous unobstructed space around and above the elephant.

The first destination should be clearly visible in the sky.

### Zone 2 — Learning to fly

Create three oversized aerial hoops at gradually increasing heights.

Arrange them so that Dumbo must learn to ascend, maintain altitude, and descend.

Use a forgiving layout with large openings.

The first hoop should be easy to reach. Subsequent hoops should introduce slightly greater changes in altitude.

Illuminate each hoop when it becomes the active destination.

### Zone 3 — Learning to hang

Build a large circus trapeze structure.

Suspend a horizontal gold or wooden bar from two ropes attached to a tall supporting frame.

Dumbo must fly toward the trapeze and grab it with his trunk.

Create a clearly identifiable attachment point on the bar.

Include:

- A grab detection volume.
- A configurable attachment anchor.
- Visual feedback when Dumbo is within grabbing range.
- A stable hanging state.
- A release event.
- A checkpoint.

The elephant should hang naturally beneath the bar, rather than intersecting it or attaching by its body center.

If the existing rig supports trunk inverse kinematics, use it. Otherwise, implement a simple compatible attachment pose without modifying the original rig asset.

### Zone 4 — The aerial playground

Create a spacious flight obstacle zone with:

- Large hoops at different orientations.
- Staggered aerial platforms.
- Tall circus poles.
- Gaps between suspended curtains.
- One or two slowly moving obstacles.

The player should learn to change direction, control altitude, and navigate three-dimensional space.

Do not make this section too difficult.

Obstacles must be designed for a flying elephant, including its ears, trunk, and full body dimensions.

### Zone 5 — The flying trapeze maze

This is the main gameplay experience.

Create a sequence of approximately five trapezes suspended from different tall circus structures.

Arrange them in a three-dimensional zigzag pattern, with changes in both horizontal distance and altitude.

Do not place them in a straight line.

The elephant must:

1. Fly toward a trapeze.
2. Grab it with its trunk.
3. Hang or swing from it.
4. Release it.
5. Fly toward the next trapeze.
6. Grab the next trapeze.

Introduce increasing difficulty through distance, height, and direction changes.

Initially, trapezes should be stationary or use predictable, gentle scripted swinging.

Avoid complex rope physics if it introduces instability.

The trapezes should be mandatory checkpoints, preventing the player from bypassing the intended interaction by flying directly to the finish.

Ensure there is enough room beneath every trapeze for the elephant's entire hanging body.

### Zone 6 — The grand finale

Create a large, visually dramatic circular performance arena at the end of the course.

Include a final elevated landing platform, a large golden hoop, surrounding circus architecture, flags, and theatrical spotlights.

When Dumbo completes all mandatory checkpoints and reaches the final platform:

- Activate the spotlights.
- Trigger a simple celebratory particle effect.
- Record the completion event.
- Allow the player to remain in the environment or restart.

## 6. Spatial design principles

The environment is an aerial maze, not a walking obstacle course.

Design the route across all three axes.

Use the following principles:

- Increase difficulty gradually.
- Make the next destination visible from the current checkpoint.
- Alternate between ascending, descending, straight flight, and turning.
- Provide generous recovery spaces.
- Use lighting and architecture as wayfinding.
- Keep the world boundaries subtle.
- Allow players to explore, but require sequential interaction with the main checkpoints.
- Avoid narrow passages until the player has learned basic flight control.
- Do not overcrowd the environment.

The circus structures should provide a sense of scale and orientation while the elephant is flying.

## 7. Interaction integration

Preserve the existing MediaPipe and elephant control system.

Our intended interaction vocabulary is:

| Human input | Elephant behavior |
|---|---|
| Higher vocal pitch | Ascend |
| Lower vocal pitch | Descend |
| Calibrated middle vocal pitch | Maintain altitude |
| Arms extended or flapping | Enable flight or animate ears |
| Body leaning left/right | Change flight direction |
| Closing the hand | Curl trunk and grab nearby trapeze |
| Opening the hand | Release trapeze |

Inspect the existing controls before implementing these mappings.

If these interactions are not yet implemented, create a clean interface for the environment to communicate with the flight and grabbing systems.

Do not invent conflicting movement controllers.

Separate environment generation from input interpretation.

Provide a configurable keyboard testing mode so that we can navigate and test the environment without MediaPipe or microphone input.

The keyboard mode should be explicitly identified as a development fallback and should not replace the actual human-proxy interaction.

## 8. Environment feedback

The world should communicate through its objects rather than relying heavily on UI.

Implement four visual states for interactive obstacles:

- Inactive: muted lighting.
- Active: warm illuminated material.
- Within interaction range: subtle pulse or stronger highlight.
- Completed: soft gold or teal confirmation.

Use a spotlight, glowing hoop, or subtle directional marker to indicate the next objective.

For the trapezes, make the grabbing point visually identifiable.

Provide minimal optional debug UI showing:

- Current altitude.
- Detected pitch, if available.
- Current flight state.
- Current checkpoint.
- Whether a trapeze can be grabbed.
- Whether Dumbo is attached.

Keep debug UI hidden by default in presentation mode.

## 9. Camera

Preserve the existing working camera wherever possible.

For aerial navigation, the camera should provide a comfortable third-person view behind and slightly above Dumbo.

Ensure the player can see:

- The elephant's body.
- The elephant's trunk.
- The upcoming obstacle.
- The surrounding aerial space.

Adjust camera distance to accommodate the elephant's full wingspan or ear span.

Avoid sudden camera rotations and disorienting transitions.

Optionally create a separate overview camera showing the entire circus environment from an elevated isometric perspective.

## 10. Simulation data

The assignment requires us to generate new data through interactions with the virtual environment.

Implement a lightweight session logger that records:

- Timestamp.
- Elephant world position.
- Altitude.
- Flight direction and velocity.
- Detected vocal pitch, when available.
- Flight state.
- Checkpoint reached.
- Trapeze grab attempts.
- Successful grabs.
- Release events.
- Collisions.
- Falls or recovery events.
- Time spent completing each zone.

Save session data as CSV or JSON under an appropriate writable persistent-data directory.

Record unavailable input signals as unavailable rather than inventing data.

Do not record raw microphone audio or camera video unless explicitly requested.

The purpose is to examine how the human learns to operate a fictional elephant body and where the translation between human movement and elephant behavior succeeds or fails.

## 11. Technical implementation

Build the environment using modular, reusable Unity components.

Suggested organization:

Assets/DumboCircus/
- Scenes/
- Scripts/
- Editor/
- Prefabs/
- Materials/
- Meshes/
- Documentation/

Suggested components, adapting names to existing project conventions:

- CircusEnvironmentBuilder
- CircusCourseManager
- AerialCheckpoint
- TrapezeInteraction
- TrapezeAttachmentAnchor
- AerialObstacle
- CircusVisualFeedback
- FlightInputBridge
- CircusSessionLogger
- RecoveryCheckpoint

Create a Unity Editor tool accessible through:

`DigiPhant > Dumbo Circus > Build Environment`

The editor tool should generate the entire circus layout, materials, architecture, obstacles, checkpoints, and supporting decorative objects.

Place generated objects under a clearly named scene root called `DumboCircusEnvironment`.

The generation process must be repeatable without duplicating objects or destroying unrelated scene content.

Expose settings for:

- World scale.
- Number of trapezes.
- Trapeze spacing.
- Minimum and maximum obstacle altitude.
- Hoop diameter.
- Obstacle difficulty.
- Grab radius.
- Platform dimensions.
- Lighting.
- Decorative density.
- Recovery boundaries.

Reuse meshes and materials wherever possible to maintain good performance.

## 12. Reliability and recovery

The final presentation will involve a live demonstration, so reliability is more important than complicated physics.

Implement:

- Stable, predictable trapeze attachment.
- Recovery to the last successful checkpoint if Dumbo falls outside the playable environment.
- A restart function.
- Generous initial interaction tolerances.
- A configurable flight test mode.
- Appropriate obstacle colliders.
- Clear checkpoint progression.

Ensure the elephant does not become trapped inside decorations, platforms, or circus structures.

Keep the scene compatible with the existing Unity project and render pipeline.

## 13. Execution instructions

Do not stop after proposing a plan or providing code snippets.

Actually implement the environment inside the existing Unity project.

Proceed in this order:

1. Inspect the existing project and identify integration constraints.
2. Back up the working scene.
3. Create the separate Dumbo circus scene.
4. Implement the modular environment generator.
5. Generate the complete circus landscape.
6. Build the six gameplay zones.
7. Implement checkpoints and trapeze interaction anchors.
8. Connect compatible existing flight and input systems.
9. Add visual feedback, recovery, and session logging.
10. Compile and resolve errors.
11. Run available scene validation and Play Mode tests.
12. Refine spacing and obstacle dimensions based on the actual elephant rig.

If you cannot interact directly with the Unity Editor, create the necessary Editor scripts and give me the exact menu action to execute.

Do not claim that a scene or feature has been tested unless it has actually been tested.

At the end, report:

- Which Unity scene to open.
- Which files were created or modified.
- Which existing systems were preserved.
- What is functional.
- What remains unimplemented.
- How to regenerate the environment.
- How to test the entire course using keyboard controls.
- How to test using MediaPipe and vocal pitch.
- Any limitations that could affect the live demonstration.

The final result should be a playable, visually cohesive, three-dimensional flying circus, not a conventional obstacle course decorated with circus assets.
