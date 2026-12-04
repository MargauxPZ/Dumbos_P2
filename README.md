# When Elephants Fly 🐘

**Team Dumbos**: Fernando Fine, Sonika Yadav, Margaux Plater-Zyberk
TDF DesComp, Project 2: DigiPhant (Digital Twins), Dec 2026

Three people control one flying elephant together using their bodies and voices. MediaPipe tracks the
players through a webcam, a microphone reads the singer's pitch, and the elephant flies through a circus
big top with its ears as wings.

![Inside the big top: the elephant on the ring floor, the first hoops and Glow's trail ahead](docs/images/circus-inside.jpg)

## Links

| What | Where |
| --- | --- |
| 🎬 Performance video | https://youtu.be/7jrBwVkZ3K0 |
| 📓 Project journal (process, diagrams, screenshots, reflections) | [Dumboooo: DigiPhant project journal (Notion)](https://app.notion.com/p/426c86e2c491813591ecc064c7daf3a3) |
| 🎥 First demo flight | https://youtu.be/1H27CWwBsLc |
| Setup record (versions, mappings, calibration, changes, checks) | [`DIGIPHANT_SETUP.md`](DIGIPHANT_SETUP.md) |
| How the flying works (body → elephant mapping, voice, priorities) | [`Assets/WhenElephantsFly/FLIGHT.md`](Assets/WhenElephantsFly/FLIGHT.md) |
| How the worlds are built (scenes, technical decisions) | [`Assets/WhenElephantsFly/README.md`](Assets/WhenElephantsFly/README.md) |
| Design notes and the six reference images | [`docs/`](docs/) |
| Third-party assets and licences | [`Assets/WhenElephantsFly/ThirdParty/CREDITS.md`](Assets/WhenElephantsFly/ThirdParty/CREDITS.md) |

## The performance scene

**`Assets/WhenElephantsFly/Scenes/Circus.unity`** (the big top) is the scene we performed. It has three
players, nine hoops winding up around the king pole, and a landing on the high platform.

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
git clone https://github.com/MargauxPZ/TrialTeam_P2.git
```

```bash
cd TrialTeam_P2 && git lfs pull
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

## Group reflection

**One tested improvement: redesigning the flight paths so the game is playable.**
Our first levels had sculptural gates placed for how they looked. When we played them, people couldn't tell where
to fly, circles came right after sharp turns, and the openings were small for an elephant with ears 10 m wide. We
redesigned each level as one smooth line, checked against what the elephant can physically do (turn radius,
climb angle, speed). We made the circles bigger and visible from the previous one, added Glow's light trail,
and added an optional, gentle flight assistance. We tested this with a deliberately clumsy simulated player (late
reactions, coarse tilts and humming):

- with the new paths and the assistance, it passed **all 40 circles on the first try**;
- with the assistance off, it passed only about 23 and didn't finish 4 levels.

That result is checked automatically in our game tests (84 checks), next to 64 flight checks.

**One remaining limitation: turning was harder than expected (seen in the final presentation).**
During the live performance, steering was the hardest part. Small changes in a turner's body inclination were
enough to make the elephant difficult to steer. At the moment:

- a lean of only 3° from neutral starts a turn;
- 14° already gives a full-strength turn, up to 50° per second.

In practice the turners' natural sway kept triggering turns, and it was hard to make small corrections. Our automated
tests only checked these values with simulated players, not with real bodies. We should have spent more time calibrating two
things with the three of us in front of the camera:

- **how much lean is needed to turn:** a wider dead zone and a longer lean range in `BodyFlightTracker`
  (`sideLeanDeadZone`, `fullSideLean`);
- **how sharply the elephant responds:** a lower maximum turn rate or more smoothing in `ElephantFlight`
  (`maxTurnRate`).

We could also add an in-game step that measures each turner's own comfortable lean range.

## Working on it as a team

- Pull before you start (`git pull`), and close Unity before pulling if someone changed a scene. Scenes don't merge
  well, so tell the others before you edit one.
- The scenes are generated by code (**DigiPhant › When Elephants Fly › Rebuild World / Build Circus Scene**), so
  changes made by hand inside them are lost on rebuild. Change the scripts in `Assets/WhenElephantsFly/Editor/` instead.
- Keyboard flying without a camera: Space flap, G glide, A/D tilt, W/S lean, B brake, ↑/N/↓ hum high/middle/low.
