# When Elephants Fly 🐘

**Team Dumbos**: Fernando Fine, Sonika Yadav, Margaux Plater-Zyberk<br>
TDF DesComp, Project 2: DigiPhant (Digital Twins), Dec 2026

**Dumbo takes flight:** in this episode of Dumbo, it takes three to fly. Three players coordinate their
bodies and voices to guide an elephant through the circus. The two side players lean to steer, which MediaPipe
reads through a webcam. The centre player hums into a microphone: humming moves the elephant forward, and higher
or lower notes make it rise or descend. The elephant flies through nine hoops in a big top, with its ears as wings.

![Inside the big top: the elephant on the ring floor, the first hoops and Glow's trail ahead](docs/images/circus-inside.jpg)

## Links

| What | Where |
| --- | --- |
| 🪞 Group reflection | [below](#group-reflection) |
| 🎬 Performance video | https://youtu.be/7jrBwVkZ3K0 |
| 📓 Project journal (process, diagrams, screenshots, reflections) | [Dumboooo: DigiPhant project journal (Notion)](https://app.notion.com/p/426c86e2c491813591ecc064c7daf3a3) |
| 🎥 First demo flight | https://youtu.be/1H27CWwBsLc |
| Setup record (versions, mappings, calibration, changes, checks) | [`DIGIPHANT_SETUP.md`](DIGIPHANT_SETUP.md) |
| How the flying works (body → elephant mapping, voice, priorities) | [`Assets/WhenElephantsFly/FLIGHT.md`](Assets/WhenElephantsFly/FLIGHT.md) |
| How the worlds are built (scenes, technical decisions) | [`Assets/WhenElephantsFly/README.md`](Assets/WhenElephantsFly/README.md) |
| Design notes and the six reference images | [`docs/`](docs/) |
| Third-party assets and licences | [`Assets/WhenElephantsFly/ThirdParty/CREDITS.md`](Assets/WhenElephantsFly/ThirdParty/CREDITS.md) |

## Group reflection

**One tested improvement: an optional flight assist.**
We added a flight assist that helps the elephant line up with the hoops and slows it down as it approaches one,
but never flies for you. We deliberately kept it **off by default**: the challenge was for the three of us to
learn how to fly together, not to rely on the game to correct our movements (Shift+G turns it on).

We tested it with a deliberately clumsy simulated player that reacts late and tilts and hums in coarse steps.
Across the six dream-world levels:

- with the assist on, it passed **all 40 circles on the first try**;
- with the assist off, it passed only about 23 and didn't finish 4 levels.

That comparison is part of our automated game tests (84 checks), alongside 64 simulated flight checks. The assist
came together with a redesign of the flight paths: one smooth line per level, built around what the elephant can
physically do, with bigger hoops and a glowing trail to follow.

**One remaining limitation: turning was harder than expected (seen in the final presentation).**
During the live performance, steering was the hardest part. Small changes in a turner's body inclination were
enough to make the elephant difficult to steer. At the moment:

- a lean of only 3° from neutral starts a turn;
- 14° already gives a full-strength turn, up to 50° per second.

Our automated tests only checked these values with simulated players, not with real bodies. We should have spent more time calibrating two
things with the three of us in front of the camera:

- **how much lean is needed to turn:** a wider dead zone and a longer lean range in `BodyFlightTracker`
  (`sideLeanDeadZone`, `fullSideLean`);
- **how sharply the elephant responds:** a lower maximum turn rate or more smoothing in `ElephantFlight`
  (`maxTurnRate`).

We could also add an in-game step that measures each turner's own comfortable lean range.

## The performance scene

**`Assets/WhenElephantsFly/Scenes/Circus.unity`** (the big top) is the scene we performed live with three
players at our final presentation. It has one continuous flight path around the centre pole with nine hoops.
A hoop disappears once you fly through it and the score updates, and you finish by landing on the raised platform.

How we played it:

| Player | Where | Input | Elephant |
| --- | --- | --- | --- |
| Left player | left camera zone | full-body lean to the left (arms still) | banks and turns left |
| Centre player | centre, microphone | hums (pitch, not volume; no pose tracking) | humming moves it forward, high notes make it rise and low notes make it descend |
| Right player | right camera zone | full-body lean to the right (arms still) | banks and turns right |

The players get feedback from the camera zones, the voice and veer bars, the elephant's motion and Glow's
trail of light. No audio is recorded; only the flight telemetry is saved (CSV + events). For the centre player
we used **voice flight** (Shift+Tab window). In the project's other mode, the centre player also flaps their arms
to fly forward (see `FLIGHT.md`).

| The whole tent | The elephant in its circus costume |
| --- | --- |
| ![The line of hoops winds round the king pole up to the platform](docs/images/circus-tent.jpg) | ![The baby elephant with its felt hat and ruffled collar](docs/images/circus-costume.jpg) |

We also built `Assets/WhenElephantsFly/Scenes/WhenElephantsFly.unity` along the way: the dream world with six levels.

| Flying in the dream world | The six flight lines from above |
| --- | --- |
| ![The candy elephant in flight with its flock of birds](docs/images/dream-world-flight.jpg) | ![Each level's flight line in its colour, with the circles on it](docs/images/course-map.jpg) |

## How it works, in diagrams

**System:** three players → camera and mic → Python bridge (MediaPipe) → UDP → Unity. Our two worst bugs both
happened at a hand-off between two of these stages.

![System architecture](docs/images/diagram-system.jpg)

**Flight states:** the seven states of the elephant and the body movements that move it between them. Take-off
needs about 3 strokes of effort (so there are no accidental launches), and losing tracking settles into a calm glide.

![Flight state machine](docs/images/diagram-flight-states.jpg)

**The navigation problem** (behind the tested improvement in the reflection below): what we saw, why it
happened, what we changed, and what the game does after a missed circle.

![Navigation problem breakdown](docs/images/diagram-navigation.jpg)

**Testing:** the automated checks grew with each version, and the clumsy simulated player's results with and
without the flight assistance.

![Testing chart](docs/images/chart-testing.jpg)

## What's in this repository

| Path | Contents |
| --- | --- |
| `Assets/WhenElephantsFly/` | Our scenes, scripts (flight, ears, voice, game), editor tools that generate the worlds, materials, meshes, audio, with `.meta` files |
| `Assets/DigiPhant/` | The course's DigiPhant scripts, **3 of them adapted** (camera preview, controller, locomotion; see `DIGIPHANT_SETUP.md`) |
| `Assets/SavannahCourse/`, `Assets/StudentWork/` | The course's savannah course and our first team scene |
| `Tracking/` | Our tracking changes: `bridge.patch` (applies to the starter's `bridge.py`), `dream_gestures.py` (zones, flight packet, thumbs), tests, `requirements.txt` |
| `Tools/` | `setup_tracking.sh` (rebuilds what's left out of the repo), `mic_bridge.py` (optional mic → Unity bridge) |
| `Packages/`, `ProjectSettings/` | Unity 6000.6.10f1, URP 17.6.0, Input System 1.20.1 |

**Not in the repository, on purpose:** Unity's `Library/`, `Temp/` and `Logs/` folders, builds,
captures, recordings, `.venv`, the supplied elephant model and textures (`Assets/Elephant`), the MediaPipe
models, and the starter clone. The setup script restores the elephant and models from a pinned version of the
starter.

## Rebuild the project from a fresh clone (macOS)

You need Unity 6000.6.10f1 (Unity Hub), Git and [Git LFS](https://git-lfs.com), and Python 3.12–3.15
from python.org.

```bash
git clone https://github.com/MargauxPZ/Dumbos_P2.git
```

```bash
cd Dumbos_P2 && git lfs pull
```

```bash
./Tools/setup_tracking.sh
```

The script:
1. Clones the [course starter](https://github.com/kommanderpi/studentstarter) into `DigiPhantStarter/` at
   commit `4e6dab5` and restores `Assets/Elephant` + `Elephant.meta` from it, keeping the original metadata.
2. Patches the starter's `bridge.py` with our tracking changes and downloads MediaPipe's gesture model. It checks
   the model's checksum.
3. Creates `DigiPhantStarter/Tracking/.venv` and runs the tracking tests.

Our adapted DigiPhant scripts in `Assets/DigiPhant` are never overwritten. Then, in Unity Hub, choose **Add ›
Add project from disk**, open `Assets/WhenElephantsFly/Scenes/Circus.unity` and press Play. The full how-to-play
guide is in `DIGIPHANT_SETUP.md`.

**Teammates:** run `./Tools/setup_tracking.sh` once after pulling. The elephant model is no longer stored in
Git, so this step brings it back.

## Working on it as a team

- Pull before you start (`git pull`), and close Unity before pulling if someone changed a scene. Scenes don't merge
  well, so tell the others before you edit one.
- The scenes are generated by code (**DigiPhant › When Elephants Fly › Rebuild World / Build Circus Scene**), so
  changes made by hand inside them are lost on rebuild. Change the scripts in `Assets/WhenElephantsFly/Editor/` instead.
- Keyboard flying without a camera: Space flap, G glide, A/D tilt, W/S lean, B brake, ↑/N/↓ hum high/middle/low.
