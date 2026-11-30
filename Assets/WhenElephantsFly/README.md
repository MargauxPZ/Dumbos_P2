# When Elephants Fly: dream world

A continuous surreal environment for the DigiPhant elephant, built from the team's six reference images
(`docs/references/`). Design: `docs/design/2026-11-25-dream-world-design.md`.

**Status:** regions 01 (inflatable landscape), 02 (gummy meadow), 03 (Paris street with the impossible donut),
04 (fried-egg sunset over the ocean), 05 (powdered-sugar mountain with the giant hands) and 06 (beignet hot-air
balloons drifting over the whole world), the shared systems, thumb steering, the soundscape, wayfinding and the ending
are built. All six references are in.

**The game:** the world is played as six levels with stars to collect, Glow as a guide, gateways between worlds, a score and saved progress. See `GAME.md`.

## Open and play

1. Open `Assets/WhenElephantsFly/Scenes/WhenElephantsFly.unity`.
2. Press Play. The elephant starts at the centre of a spiral route; the glowing glass river shows the way.
3. Controls:
   - **Tab**: show or hide the DigiPhant control panel (calibration, camera preview, test sliders).
   - **F9**: switch between the Demo and Portfolio render settings.
   - **M**: mute or unmute the music (ambience and effects keep playing).
   - **R**: after reaching the golden ring at the end, start again (or wait 25 s).
   - **Thumbs** (Camera mode, any group size): thumb up walks (held 1.5 s runs), thumb down walks back,
     thumb to your own left or right turns, open hand or fist stops. The bottom-right label shows what is recognised.
   - Movement, tracking, calibration and recording are exactly DigiPhant's, unchanged.

## Rebuilding

The scene is **generated**. **DigiPhant > When Elephants Fly > Rebuild World** recreates it from the untouched
reference scene `Assets/DigiPhant/Scenes/DigiPhant.unity`. Hand edits to the generated scene are lost on rebuild,
so change the builder scripts in `Editor/` instead (or stop using the rebuild once the world is final).

Other menu items:
- **Capture Review Screenshots** renders every viewpoint under *Systems/Viewpoints* to `Captures/<label>/`
  (16:9, 1920 px, supersampled 2×). G-shots use the real gameplay camera with the elephant; C-shots are cinematic.
- **Measure Frame Rate (Play)** walks the elephant along the route with a temporary autopilot and writes
  `Captures/perf-<label>.txt`.

## What is preserved

- `Assets/DigiPhant`, `Assets/Elephant`, `Assets/SavannahCourse` and the team's course scene
  `Assets/StudentWork/TrialTeam_Elephant.unity` are not modified.
- The new scene is a copy of the reference scene, so it contains the same elephant, `DigiPhant Controls`
  (controller, locomotion, camera preview, recording) and MediaPipe bridge launch.
- The only changes to the copied DigiPhant components are settings in this scene:
  `stageRadius` = 50 (through `DreamWorldBounds`) and `followElephant` = off (the new camera follows instead).

## Technical decisions

| Topic | Decision | Why |
| --- | --- | --- |
| Scene-local rendering | `DreamRenderSettings` switches to `Settings/Dream Demo RP` or `Dream Portfolio RP` while this scene is loaded and restores the project's asset afterwards | The dream world needs the opaque texture (glass refraction), wider ambient occlusion and different shadows. Other scenes must keep their rendering. |
| Light | `SpatialLighting` blends `LightingZone` moods by the elephant's **position**, not time | The player can roam back and forth (and later fly anywhere), and each place keeps its own light. One baked lightmap can't follow a moving sun, so lighting uses trilight ambient, a reflection probe and real-time sun shadows. |
| Camera | `DreamCameraRig` on the main camera: damped heading follow, look-ahead, gentle look-up in `RevealZone`s (cancelled when turning), and a pull-in when large scenery blocks the view. Separate walking and flying framing presets. | Cinematic but never steals control. Ready for flight: switch `mode` and feed `verticalSpeed`. |
| Bounds | `DreamWorldBounds` holds walk radius (copied into DigiPhant's `stageRadius`), flight radius, ceiling and clearance | One configurable place for world limits, now and for flight. |
| Colliders | Hills, rings and tubes have mesh colliders | DigiPhant walking moves the transform directly, so colliders never block the elephant. They let the camera avoid scenery now, and flight use them later. Bubbles and the glass river have none. |
| Route | `DreamRoute`: Archimedean spiral about 203 m long, Chaikin-smoothed and resampled every metre | About 3 minutes at walk and run speeds inside the 50 m radius. Regions and screenshots are placed by distance along it. |
| Start area | Nothing (except route features) inside 11 m of the start below 7 m height | The spiral winds around the start, so without this the inside of the first loop crowds the camera behind the elephant. |
| Inflatables | URP Complex Lit with clear coat: a soft base under a hard glossy skin; vinyl seam normal maps on rings and tubes | Reads as glossy flexible vinyl, not hard plastic. |
| Checker hills | Cube-sphere "quilted pillow" meshes with procedural quilted checker textures and normal maps | Checks curve over the surface like welded panels, with no pinching at the poles. |
| Bubbles and glass | Custom `Iridescent Glass` shader: thin-film interference, Fresnel reflection from the probe, sharp highlight, optional cheap refraction | Soap-bubble iridescence that URP doesn't provide, at a low cost per pixel. |
| Ambient occlusion | Copied renderers with SSAO radius 1.2–1.6 m (template: 0.3 m), high-quality blur | Contact shading at this world's scale, without grain. |
| Thumb steering | The bridge runs MediaPipe's **Gesture Recognizer** beside the Pose Landmarker and sends P1's thumb command on port 5058 (`DigiPhantStarter/Tracking/dream_gestures.py`). `DreamThumbControl` feeds it to locomotion through a small optional hook (`externalMovement`). | Thumbs replace raised-hand travel and shoulder steering, as the team asked. Without the gesture model, pose controls take over again. Patches: `Tracking/bridge.patch`, `docs/locomotion-external-movement.patch`. |
| Gummy candy | Custom `Gummy` shader: faked translucency (light edges, deep cores), backlight transmission, wrapped diffuse, world-scaled sugar grains with sparkles | Gel-like candy without transparency sorting or subsurface cost. |
| Organic shapes | `DreamSdf`: signed-distance modelling with surface-nets extraction for gummy bears (with faces) and sugar roses | Soft silhouettes that primitives can't give. |
| Lagoon reflections | The floor is cut away under the lagoon; a `Sky Mirror` surface far below mirrors the sky, and mirrored copies of the candies stand under the rippling, refracting water | Sharp, wobbling reflections like reference 02 without rendering the scene twice. Copies are shaded as the real object is lit (`_Mirrored`). |
| Cloud sky | The `Dream Sky` shader blends the cobalt gradient into a CC0 cloudy-sky HDRI by place (`cloudBlend` in each zone's mood) | Realistic clouds over the meadow only, fading back to cobalt over the inflatables. |
| Sound | `Tools/dream_audio.py` composes and synthesises everything (no third-party audio). `DreamSoundscape` plays three music layers in the same key, tempo and loop length (pad everywhere, music box over the inflatables, glass harp over the meadow) plus ambience, each following the lighting zones; bubbles pop and gummies land with 3D effects | Music changes with the place, like the light, and always stays in time. |
| Glass river | Its course is the route smoothed over 12 m (the route turns tighter than the river's half-width just after the start, which used to fold the inner bank back on itself). It rises out of the mattress behind the start and parts and slips under the lagoon at the meadow, so it never shows a cut end. After everything is placed, `KeepBanksClear` slides anything touching the banks clear of them, and the walk-through ring picks the nearest pose whose feet stand clear of both banks. Check with *DigiPhant > When Elephants Fly > Diagnostics > River Bank Overlaps* (expects 0). | No clipping or cut-off geometry anywhere along the first stretch, where players look most closely. |
| Regenerated meshes | `DreamMeshes.StoreInPlace` writes a rebuilt mesh into its existing asset through the Mesh API, keeping the GUID so prefabs stay linked. | `EditorUtility.CopySerialized` left the GPU copy stale in a running editor, so meshes rebuilt from the menu drew nothing until Unity restarted. |
| Ears as wings | `EarWingBuilder` replaces the original ear flaps (in this scene's mesh copy) with two 4 m skinned membranes on 8-bone chains under the head bone; `EarWings` poses them procedurally from the player's arms (shoulder → root, elbow → middle, wrist → tip) with springs that lag toward the tip. Standing, they fold to a large, natural size, hang from high on the head just off the neck, and fan gently now and then; they unfold when the player raises their arms. | The ears become the wings (span ≈ 2 × body) without modifying `Assets/Elephant`. See FLIGHT.md. |
| Embodied flight | `ElephantFlight` (state machine and physics), `BodyFlightTracker` (MediaPipe landmarks), `VoicePitchTracker` (YIN pitch), tutorial, HUD, effects, recorder. Full description, controls, mapping and testing status are in **FLIGHT.md**. | Arms = ears and propulsion, shoulder tilt = steering, lean = speed, palms = brake, voice pitch = altitude. |
| Wayfinding | `DreamGuide`: a warm guide bubble with a light trail floats 18 m ahead along the route (it tracks progress locally, so it never jumps to the spiral's next loop) and waits, pulsing faster, when the elephant strays more than 9 m. Its halo shines through scenery; a rounded chevron at the screen edge points to it when it is out of view; "Follow the glowing bubble" shows for 7 s at the start. A gold light current (`Path Glow`) continues the glass river through the lagoon and beyond, with pulses travelling forward. | Players and demo audiences always know where to go, using the world's own motifs (bubbles, the river) rather than menus. |
| Paris street | `ParisRegion`: a straight street leaves the route's tangent at 128 m; a generated Haussmann façade kit (rusticated ground floor, window bays with stone surrounds, continuous wrought-iron balconies on floors 2 and 5, cornice, zinc mansard with dormers) lines it, one mesh per material per building. The route turns into a side street around the donut; buildings never intrude on the route or the main street, which keeps the vista to a lattice Eiffel Tower (real scale, 560 m away, softened by haze). Stone and pavement are CC0 Poly Haven textures. | Reference 03's composition (donut wedged across a believable street, the tower beyond) with the route still walkable. |
| The donut | Plump, slightly irregular torus with generated fried-dough textures (golden faces, pale ring, pores), a glossy pink glaze shell over the front only with a wavy, dripping edge that tucks under the dough, and about 750 individual sprinkles (48-triangle meshes, one per colour). | Reads as real pastry at an absurd scale; the hole stays open for future flight. |
| Fried-egg sunset | `OceanRegion`: the route leaves the Paris side street at 158 m onto a pale sloping beach; an ocean wedge (sea side only, so the meadow lagoon keeps its mirror) runs to the horizon. A 460 m fried egg (irregular domed white, lacy crispy edge, glossy yolk) sits 950 m away on the horizon behind three layers of generated sunset cloud. The scene light comes from the egg, so the water's broad glint term draws the golden path toward it. The egg uses a self-lit `Sun Surface` shader. | Reference 05's illusion: a sunset at first glance, an egg the closer you look. URP strips the emission keyword on batch import, hence the custom shader. |
| Mood blending | `SpatialLighting.sharpness` (3): zone weights are raised to a power before mixing, so each region keeps its own mood and only borders blend | Without it, overlapping zones mixed into a lavender average, and the inflatables' haze fogged the egg out. |
| Sugar mountain | `MountainRegion`: a 240 m volcanic cone 430 m beyond the route's end, rising from the sea through a horizontal cloud sea (`Cloud Sea` shader; it fades over the shore so it never becomes a ceiling) with a cloud collar. The `Sugar Mountain` shader blends CC0 dark rock into sparkling sugar above a ragged line and on gentle slopes. High above, two giant hands, sculpted as signed-distance fields (palm, thumb pad, jointed fingers, knuckles) with a skin variant of the Gummy shader and forearms rising into the sky, hold a wire-mesh sieve (`Wire Mesh` shader). `DreamSieveTapper` taps the rim and jiggles the sieve, pulsing a falling sugar stream and puffs on the summit. On the shore, `DreamSnowfall` makes sugar fall like snow from about 185 m. A reveal zone tilts the camera up at the end, and a high-altitude lighting zone gives clear daylight up near the hands. | Reference 06: snow at ground level, its source revealed by looking up (and later by flying). Free photoreal hand models need a login to download, so the hands are sculpted; a sourced model could replace them. |
| Beignet balloons | `BalloonRegion`: nine giant jam-filled beignets fly as hot-air balloons all round the world (14–16 m per unit, envelopes about 35 m wide). The envelope is a lathed fried-dough dome tapering through puffed gores to a skirt, with a generated 2048×1024 pastry texture painted in its own coordinates: deep golden-brown, a pale band below a seam, gore creases with faint load tapes, pores, powdered sugar on the dome thinning to speckles, and a creamy crumb lip round a torn, ragged opening. Glossy raspberry jam (signed-distance lumps plus a drip, Gummy shader in deep red) bulges out of it. Eight ropes hang a woven wicker basket with two passengers. A near/far LOD keeps the cost down. `DreamBalloonDrift` turns every balloon round the world at the same slow rate (so they never meet), with wander, bob, sway and a basket that swings a beat behind; balloons keep their torn side roughly toward the player and rise to clear the sugar mountain. The hero balloon hangs straight ahead of the first view. A balloon-altitude lighting zone (80–160 m) gives clear sunlight for stills and later flight without touching ground moods. | Reference 04 at dream scale, visible from every region. The `Pastry` shader thins distance fog on the balloons (scaling the fog factor, which is the correct way in URP's exponential modes), so they stay golden above the hazy land. The mountain's cloud sea now clears over the balloons' flying area (within about 280–380 m of the start) so no balloon is sliced by it. Colliders on envelope and basket for future flight. |
| Ending | `DreamFinale`: a golden glass ring with a camera-facing column of light (`Beam Glow`) stands over the last metres of the route, visible from the meadow. Passing through it triggers the guide bubble flying into the ring, a burst of light, the composed finale chime and a title with the journey time; R (or 25 s) returns the elephant to the start. | The circuit has a reachable, satisfying end for demos and a clean hand-over between performers. It becomes the foot of the sugar mountain later. |
| Animation | `DreamMotion` (bob, sway, breathe, spin, each with its own phase) and `BubbleField` (drift, wobble, occasional pop and regrow) | Subtle, never in sync, cheap. |

## Third-party assets

See `ThirdParty/CREDITS.md`: the CC0 cloudy-sky HDRI (Poly Haven) and the MediaPipe Gesture Recognizer model
(Apache 2.0, in `DigiPhantStarter/Tracking/`). Every other mesh, texture, shader and sound is generated by this project.

## Known issues

- Screenshots: the first frame after Unity starts can bind the wrong material data in batch rendering;
  the capture tool renders throw-away frames first.
- The scene is regenerated on rebuild (see above).
