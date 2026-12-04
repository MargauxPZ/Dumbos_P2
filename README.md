# When Elephants Fly 🐘

**Team Dumbos**: Fernando Fine, Sonika Yadav, Margaux Plater-Zyberk<br>
TDF DesComp, Project 2: DigiPhant (Digital Twins), Dec 2026

Our version of Dumbo needs three people to get off the ground. The two players on the sides steer by leaning
(a webcam and MediaPipe pick that up), and the one in the middle hums into a mic: keep humming and the elephant
keeps going, go higher or lower and it climbs or drops. Together you have to get it through nine hoops inside a
circus tent, flapping its ears like wings.

![Inside the big top: the elephant on the ring floor, the first hoops and Glow's trail ahead](docs/images/circus-inside.jpg)

## Links

| What | Where |
| --- | --- |
| 🪞 Group reflection | [below](#group-reflection) |
| 🎬 Performance video | https://youtu.be/7jrBwVkZ3K0 |
| 📁 Team Drive folder (recording + who-drives-what mapping) | [Dumbos_P2 on Google Drive](https://drive.google.com/drive/folders/1F6TLF3TquU8UzcGE0Xzlx6XcSxeiIXAh) |
| 📓 Project journal (process, diagrams, screenshots, reflections) | [Dumboooo: DigiPhant project journal (Notion)](https://app.notion.com/p/426c86e2c491813591ecc064c7daf3a3) |
| 🎥 First demo flight | https://youtu.be/1H27CWwBsLc |
| Setup record (versions, mappings, calibration, changes, checks) | [`DIGIPHANT_SETUP.md`](DIGIPHANT_SETUP.md) |
| How the flying works (body → elephant mapping, voice, priorities) | [`Assets/WhenElephantsFly/FLIGHT.md`](Assets/WhenElephantsFly/FLIGHT.md) |
| How the worlds are built (scenes, technical decisions) | [`Assets/WhenElephantsFly/README.md`](Assets/WhenElephantsFly/README.md) |
| Design notes and the six reference images | [`docs/`](docs/) |
| Third-party assets and licences | [`Assets/WhenElephantsFly/ThirdParty/CREDITS.md`](Assets/WhenElephantsFly/ThirdParty/CREDITS.md) |

## Group reflection

### Tested improvement: a flight assist (that we mostly kept off)

We built an optional assist that nudges the elephant toward the middle of the next hoop and slows it down a bit
on the way in. It never takes over the flying. We left it switched off by default on purpose, because the fun of
the game is the three of us figuring out how to fly together, and we didn't want the game quietly fixing our
mistakes. You can turn it on with Shift+G.

To see whether it actually helped, we let a "clumsy" simulated player fly the six dream-world levels: it reacts
late and steers and hums in rough steps, a bit like a real person would. With the assist it got through all 40
circles on the first try. Without it, only about 23, and it didn't finish 4 of the levels. This comparison runs as
part of our game tests (84 checks, plus 64 flight checks). Along with the assist we also reworked the paths
themselves: one smooth line per level that the elephant can physically follow, bigger hoops, and a glowing
trail to show the way.

### Remaining limitation: turning

Steering turned out to be the hardest part when we played it for real. The elephant reacts to really small
changes in how the side players lean, so it was easy to oversteer and hard to fly straight. Right now a 3° lean
is enough to start a turn and 14° is already a full turn (up to 50° per second), and we had only ever checked
those numbers with simulated players. Looking back, we should have spent more time with the three of us in front
of the camera, tuning how far you need to lean before anything happens (`sideLeanDeadZone` and `fullSideLean` in
`BodyFlightTracker`) and how fast the elephant swings round (`maxTurnRate` in `ElephantFlight`). A quick in-game
step that measures each player's own lean range would probably help too.

## The performance scene

We performed in **`Assets/WhenElephantsFly/Scenes/Circus.unity`**, the big top, with all three of us playing
live. The flight path winds around the centre pole through nine hoops. Each hoop vanishes when you get through it
and your score goes up, and to finish you have to land on the platform at the top.

How we split the controls:

| Player | Where | What they do | What the elephant does |
| --- | --- | --- | --- |
| Left | left part of the camera image | leans their whole body to the left, arms down | turns left |
| Middle | in front of the mic (not tracked by the camera) | hums, and it's the pitch that counts, not the volume | flies forward while they hum, climbs on higher notes, drops on lower ones |
| Right | right part of the camera image | leans their whole body to the right, arms down | turns right |

While playing you can see the camera zones, little bars for the voice and the steering, and Glow's trail of
light showing where to go. We never record any audio, only the flight data (a CSV file and a list of events).
The humming-only setup is the "voice flight" option in the Shift+Tab window. The project also has a mode where
the middle player flaps their arms to fly, which is described in `FLIGHT.md`.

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
