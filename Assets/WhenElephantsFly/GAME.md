# When Elephants Fly: the game

The dream world is played as six levels in one connected world: no loading screens. Each level has stars to
collect by flying through them, and Glow (the luminous ball) leads the way. When a level's stars are all collected,
a golden gateway opens toward the next world: fly through it to start the next level. How the flying itself works
is in `FLIGHT.md`.

| # | Level | Teaches | Stars | Gates | The course |
| --- | --- | --- | --- | --- | --- |
| 1 | The Impossible Playground | Take-off, gliding, climbing with the voice | 5 | 4 | Through the floating ring, then a ladder in the sky: a cobalt ring, a tangerine glide tunnel, a chrome star |
| 2 | The Gummy Wonderland | Steering left and right | 7 | 5 | Wobbling jelly rings over the bear clusters; bears near the route hop |
| 3 | The Parisian Donut | Precision between the façades | 8 | 2 | A stone arch at the street's entrance, the donut's hole, a ring after it, then out over the rooftops |
| 4 | The Flying Bakery | Moving around the beignet balloons | 10 | 7 | Bobbing dough and raspberry rings between drifting balloons |
| 5 | The Fried-Egg Sunset | Altitude with the voice | 10 | 10 | A gentle wave of glass rings and gold arches over the sea toward the sun |
| 6 | The Great Sugar Storm | Everything together | 12 | 10 | Icy gateways, spinning star gates and a steel spiral up the mountain; the last, widest gateway above the clouds |

Gates are part of the score. A **gate** counts when the elephant's centre crosses its opening: flying past the
outside or brushing the frame doesn't count.
- **Completing one:** it bursts with colour, chimes and turns lit gold, and stays visible.
- **Framing a star:** a gate round a star scores both in one pass.
- **Missing one:** it stays the objective, and Glow loops you round for another try.
- **Unlocking the next level:** you need all the stars and all the gates.

Glow flies the route ahead of you through each opening's centre. When the next opening is higher, lower or round a
corner, Glow goes there first. Every route is checked: Glow never cuts through scenery.

- **Stars** are worth 100 points each, and **pearls** (optional bonus) 50. A star counts once: flying through it
  again does nothing. Points are never taken away.
- **Openings** (the ring, the donut): line up and fly straight through. When the elephant is already lined up,
  the game gently steers it onto the axis and folds the ears, because camera control is too coarse for a 2 m hole.
- **Bumps** are soft: a pink flash and a little slowdown. Five bumps in 10 s (stuck), or 6 s at the edge of the
  flight area, sends the elephant back to the last star, keeping all points.
- **Hints** appear only when they help: at the first time a skill is needed, and when the elephant isn't getting
  closer to the next star (go higher or lower, turn, slow down). With the keyboard, hints name the keys instead.
- **Progress is saved** locally (`when-elephants-fly-progress.json` in the app's data folder) and resumed when Play
  starts.

## Keys

| Key | Does |
| --- | --- |
| 1–6 | Replay a level you've unlocked |
| F6 | New game (forget progress) |
| F7 | Back to the last star |
| R | After the finale: start again (levels stay unlocked) |

The flight keys (Space, G, A/D, W/S, B, ↑/N/↓, F1, F2, F5, H, M, Tab, F9) work as before.

### How the course was sized

The elephant's measured limits set the course:

| Limit | Value | Rule it sets |
| --- | --- | --- |
| Speed | 10 m/s cruise, 18 with lean | |
| Turning | 50°/s, about 11.5 m turning radius | at least about 18 m between objectives |
| Climb and descent | 5 and 4 m/s, at most 1 m up per 2 m forward | gates tilt at most 20°; none on near-vertical climbs |
| Body | a 1.6 m sphere for collisions | |
| Ears | 4 m each, about 10 m span; they fold while threading an opening | openings are 4.2 m (street) to 6.8 m (final) in radius |

Every gate is checked: its frame clear of scenery, a free passage through it, above the floor, and not across the
flight line to an earlier objective. Completed gates stop being obstacles.

## Changing the levels

The six layouts live in **`Game Levels.asset`** (next to this file). Select it to edit positions, hints, gateways
and per-level options in the Inspector. **Rebuild World keeps it.**

- *DigiPhant › When Elephants Fly › Game › Validate Level Layout* checks every star: clear of scenery, above the
  floor, inside the flight area.
- *Game › Regenerate Level Layout* recreates the layout, stars and gates, from the world's landmarks (rings, donut,
  balloons, mountain). This overwrites your edits.
- The whole course is visible in the Scene view under *Game Course (editor preview)*. It's rebuilt with the world and
  removed when Play starts.

## Code

| Script | Role |
| --- | --- |
| `GameDirector` | Levels, collecting, score, gateways, checkpoints and recovery, finale, saving |
| `GameLevelSet`, `GameProgress` | Level data (the asset) and saved progress |
| `GameCollectible`, `GameGateway`, `GameFx` | Stars and pearls, gateways, procedural meshes, chimes and particles |
| `DreamGuide` | Glow: its game mode leads toward the next star or gateway, rises and dips to show the height, steps around scenery, waits and pulses, celebrates |
| `GameHud` | Level and world (top left), stars (top centre), score (top right), hints (bottom), level-complete card, finale |
| `GameAutopilot` | Simulated player that follows Glow only (tests and demos) |
| `GameSetup` (editor) | Adds the game on Rebuild World, creates the materials, generates and validates the layout |

## Testing status

**Simulated input (no camera, no microphone):**

- *Game › Run Game Tests (simulated input)* runs 30 checks:
  - no duplicate points, no skipping levels, locked replays;
  - recovery keeps points, saving and loading;
  - the layout check;
  - a full playthrough in which the autopilot sees only Glow.

  Last run: every star and gate collected by the autopilot, which follows only Glow, in 5.4 min of flight. The
  built player did the same in the real play loop at 59 fps.
- *Game › Play with Autopilot (simulated input)* plays it in the editor (nothing is saved).
- A built player with `-dreamGameDemo` (and optionally `-gameSpeed 3`) does the same. It completed all six levels
  in the real play loop with no errors.

**Not yet tested:**

- with a person, live camera and microphone;
- the on-screen interface, which hasn't been looked at in Play.

Check level 2's bears and level 3's narrow street first, where the simulated player bumped most.
