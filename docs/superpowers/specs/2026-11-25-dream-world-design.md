# "When Elephants Fly": dream-world environment design

Date: 2026-11-25 · Project: `~/Projects/Digital Twin/TrialTeam_P2` · Team: TrialTeam
Status: revised after builder check and the student's answers; awaiting approval

## Intent

Turn the elephant's surroundings into one continuous surreal dream world, built from six
reference images (`docs/references/01…06`). In this world, familiar objects (inflatables, gummy
bears, a donut, beignets, a fried egg, a sugar sieve) appear at impossible scales inside
convincing settings. The guiding idea is: *the higher you fly, the more unreasonable the world
becomes.*

**Why:** this is the world of the team's final experience, in which an elephant eventually flies
with oversized ears, controlled by arm movements, body gestures and vocal pitch. It has to work
as a **live, playable demo** first and provide **portfolio stills** second. A walk through the
current ground route should take about **3 minutes**.

**Priority order (the student's):** (1) a fully functional, visually polished game; (2) fidelity to
the six references' artistic direction; (3) beautiful stills. When time is short, **cut the number
of objects, never their quality**. The six signature elements come before any decoration.

## Goals

- One continuous, freely explorable world in which all six references coexist and reveal
  themselves in order: inflatables → gummy meadow → Paris street with donut → ocean and
  fried-egg sunset → powdered-sugar mountain, with beignet balloons drifting overhead throughout.
- The six **signature elements** at reference quality: (1) inflatable landscape, (2) translucent
  gummy bears, (3) giant donut in a Paris street, (4) beignet hot-air balloon, (5) fried-egg sun
  over the ocean, (6) hands and sieve over the sugar mountain.
- **Reusable prefabs** for each element and its variants, so the world can grow without new art.
- Beautiful **during actual play** from the gameplay camera, not only from set viewpoints.
- **Spatial lighting:** bright midday near the start, warming gradually to golden sunset toward
  the ocean and mountain. It's driven by the elephant's **position**, not by time, so the
  player can roam back and forth (and later fly anywhere) and the light always matches the place.
- **Gameplay camera** (new scene only): follows the elephant's heading with cinematic framing,
  eases its tilt upward near reveal points, and never takes control from the player.
- **Interface:** the DigiPhant control panel is hidden during play, with a key that toggles it
  for debugging, calibration and showing the computer vision. A minimal custom game interface
  comes later and is not part of this phase.
- **Two quality settings:** *Demo* (default; smooth on the M1 laptop driving a 16:9 external display
  or projector, with the bridge running) and *Portfolio* (more expensive, for stills).
- **Stills, 16:9 landscape:** cinematic environment shots without the elephant, and third-person
  gameplay shots showing the elephant's scale. A capture tool writes 2× resolution screenshots.
- Subtle, material-appropriate animation: bobbing inflatables, drifting and occasionally popping
  bubbles, bouncing gummies, drifting and swaying balloons with baskets that respond, moving water
  and clouds, falling powder, gently tapping hands.
- Layout prepared for flight: large openings (rings, the donut hole), objects at several heights,
  open gliding space, clearance for oversized ears, natural landing areas, and vertical reveals that
  reward altitude. Colliders are authored but inactive until flight exists.

## Non-goals

- No changes to the elephant model or rig, MediaPipe bridge, receiver, mappings, calibration,
  or locomotion and controller code. No flight, gesture or voice controls in this phase.
- No changes to `TrialTeam_Elephant.unity` (the instructor's course scene), its backup, or the
  reference scene.
- No custom game interface yet; only the panel toggle.
- Not every reference detail reproduced. Coherence and immersion come before completeness.

## Anti-goals (a failure even if it technically works)

- Generic, low-poly or flat-coloured primitive objects, or unfinished procedural geometry
  presented as final. If an element can't reach the standard, it is reported as needing an asset,
  not shipped as a placeholder.
- Everything looking like the same plastic: pastries must read as pastry, buildings as stone,
  gummies as translucent, inflatables as glossy and flexible.
- Visual themes or objects not found in the six references.
- A frame rate or camera behaviour that makes tracking-driven control feel laggy or disorienting.
- Lighting zones that feel like separate levels. Excessive bloom, or repetitive, busy animation.

## Constraints

- Unity 6000.6.10f1, URP 17.6.0, Apple M1 GPU, 8 GB shared memory, demo shown on a 16:9 external
  display or projector, with the editor, the MediaPipe bridge and possibly the recorder running.
- Walking stays at the starting height (`destination.y = startPosition.y` in locomotion), and
  nothing physically blocks it. Movement is clamped to `stageRadius` around the start. The new
  scene uses **about 50** (approved). These limits are temporary; flight comes later.
- The DigiPhant controller sets `Camera.main.rect` each frame and draws its panel only when
  `showControls` is true. The new camera must stay `Camera.main`, and the panel toggle
  flips `showControls` from a separate script (no DigiPhant code changes).
- URP has no built-in volumetric clouds, ocean or subsurface scattering. These are approximated
  with Shader Graph, an HDRI or cloud textures, light probes and reflection probes.
- Downloaded assets must be free, with a licence that allows a public Git repo and portfolio use
  (CC0 preferred; CC-BY with credit). Each is listed and approved by the student before download.
- `Assets/Elephant`, `Assets/DigiPhant` and `Assets/SavannahCourse` stay unchanged.

## Approaches considered

| | Approach | Trade-off | Decision |
| --- | --- | --- | --- |
| A | **One continuous world, signature elements finished to reference quality, lighter connective areas, Demo and Portfolio settings** | Quality goes where it's seen; one world; one demo that runs | **Chosen** |
| B | Whole world finished everywhere | Several times the work, harder to keep fast on an M1 | Rejected |
| C | Six separate scenes | Best per-image quality, least work | Rejected: the brief forbids disconnected scenes |

## Layout

A spiral route of about 200 units inside a circle of radius about 50, starting near the centre.
Every region is also open to the sides and above, for free roaming now and flight later.

| Route time | Region | Light | On foot | Held for flight |
| --- | --- | --- | --- | --- |
| 0:00–0:40 | **Inflatables** (ref 01): saturated cobalt surroundings, blue and lavender and green and yellow checker hills, glossy rings and tubes, the iridescent glass river (the visual path guide), bubbles, pink stars, oversized spheres | Bright, cool midday | Walk through a giant ground ring along the river | Rings and spheres at height |
| 0:40–1:15 | **Gummy meadow** (ref 02): translucent pink, orange, blue and yellow bears with minimal faces, candy rosettes, a reflective pool, droplets | Bright midday, backlight through the gummies | Pool edge; some bears bounce, some still | Big cumulus clouds |
| 1:15–1:50 | **Paris street** (ref 03): Haussmann facades, the giant pink-glazed donut jammed across the street, Eiffel Tower in the distance | Late afternoon | Wide side passage around the donut | Donut hole as a flight passage framing the tower |
| 1:50–2:30 | **Ocean edge** (ref 05): open shore, ocean, fried-egg sun on the horizon partly behind clouds, golden reflection path | Golden sunset | Along the shore | Egg up close reveals the joke |
| 2:30–3:00 | **Sugar mountain** (ref 06): realistic peak in clouds, powdered sugar falling like snow | Clear, high light above the cloud layer | End at the foot, in the falling powder | Hands and sieve high above; full reveal by altitude |
| throughout | **Beignet balloons** (ref 04) | as the area | Drift overhead | Aerial obstacles |

**Walking floor:** a wide, open floor follows the glass river and continues as paths through each
region. Solid scenery (street walls, donut, hills) sits at its edges. Passing through soft things
(bubbles, small gummies, rosettes) is acceptable.

## Build approach (calls made by the builder, approved in conversation)

- **New scene** `Assets/WhenElephantsFly/Scenes/WhenElephantsFly.unity`, copied from the team
  elephant scene so the elephant, tracking, controls and recorder come with it. Remove the
  savannah course and old stage objects from the copy only, and set `stageRadius` ≈ 50.
- **Folders:** `Assets/WhenElephantsFly/{Scenes,Prefabs/<Element>,Materials,Shaders,Textures,Models,Scripts,Settings,ThirdParty}`,
  with `ThirdParty/CREDITS.md` listing each sourced asset and its licence.
- **Generated in Unity (code and Shader Graph):**
  - Inflatable rings and tubes (swept meshes with seams and pinches), checker hills, the glass river.
  - Bubbles: thin-film iridescence shader.
  - Gummy bears and rosettes: translucent wrap-light shader with sugar sparkle.
  - Donut: torus with displaced icing and instanced sprinkles.
  - Beignet envelope with ropes and basket rigging.
  - Fried egg: irregular white, yolk, crispy rim.
  - Ocean: water shader reflecting the sky through probes.
  - Mountain terrain, the sieve, powder particles.
- **Sourced assets** (each confirmed in the plan): human hands, Parisian facades, the Eiffel Tower,
  pastry and wicker textures, a sky HDRI or cloud textures, and rock and snow textures.
- **Spatial lighting:** a set of lighting zones with blend radii. A small script samples the
  zone weights at the elephant's position (later, the flying camera's) and blends sun direction,
  colour and intensity, ambient and fog colour, sky tint, and the URP volume (exposure and colour
  grading). Baked GI is replaced by light probes and reflection probes, because one baked
  lightmap can't follow a moving sun.
- **Camera:** a new rig made `Camera.main`, with DigiPhant's `followElephant` turned off.
  - It follows the elephant's heading with damped yaw, a slight look-ahead in the direction of
    travel, and a wider field of view than today.
  - Reveal volumes ease the pitch gently upward (capped, eased in and out, cancelled by turning).
  - It is built as an orbit-and-follow rig ready for later flight (pitch range, altitude framing).
- **Panel toggle:** a key (Tab) flips `DigiPhantController.showControls`. It starts hidden.
- **Animation:** small, separate behaviour scripts (bob, drift, bounce, pop, sway, tap), each
  with its own phase and amplitude so nothing repeats in sync.
- **Performance (Demo):** a real-time sun shadow with a limited distance, probe lighting,
  GPU instancing, LODs and culling, a cap on transparent objects on screen, capped particles,
  and render scale tuned for a 1920×1080 output. Target: a steady **30+ fps** in Play mode
  with the bridge running.
- **Portfolio:** a URP asset and volume preset with more shadow cascades and resolution, ambient
  occlusion and more particles, plus an editor tool that captures 2× 16:9 screenshots from the
  gameplay camera or from saved cinematic camera positions (elephant hidden).

## Build order (incremental; each step ends playable)

1. Scene shell: new scene copy, gameplay camera, panel toggle, spatial lighting framework, sky, walking floor and glass river.
2. Signature 1: inflatable landscape (start area).
3. Signature 2: gummy meadow.
4. Signature 3: donut in the Paris street (needs sourced facades and tower).
5. Signature 5: ocean and fried-egg sun.
6. Signature 6: sugar mountain with hands and sieve (needs sourced hands).
7. Signature 4: beignet balloons across the world.
8. Animation pass, performance pass (Demo), Portfolio setting and capture tool.

After each signature: gameplay and cinematic screenshots compared with its reference, a
frame-rate check, and a short report to the student.

## Verification

- Screenshots (gameplay with the elephant, and cinematic without) for each region, compared
  side by side with its reference. Anything primitive or generic is refined or reported as
  needing an asset.
- Frame rate in Play mode with the bridge running, in the Demo setting, at 1920×1080.
- A 3-minute walk test (keyboard or test sliders if no performer is present): the full route is reachable.
- Lighting check: walking back and forth between regions gives smooth, matching transitions.
- The elephant, tracking, course scene and reference scene are unchanged (file diff).

## Left to the builder

Exact placement and scale within each region, mesh resolution, shader details, specific asset
choices among approved candidates, camera tuning values, zone blend distances, and the
cinematic camera positions, all judged against the references.
