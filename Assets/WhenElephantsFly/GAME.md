# When Elephants Fly: the game

The dream world is played as six levels in one connected world: no loading screens. Each level has stars to
collect by flying through them, and Glow (the luminous ball) leads the way. When a level's stars are all collected,
a golden gateway opens toward the next world: fly through it to start the next level. How the flying itself works
is in `FLIGHT.md`.

Each level is **one smooth flight line**, like a roller-coaster track, with the circles sitting on it. The line runs
on from one level into the next level's gateway, so finishing a level flows straight on.

| # | Level | Teaches | Circles | The line |
| --- | --- | --- | --- | --- |
| 1 | The Impossible Playground | Take-off, gliding, gentle turns | 8 | Take off straight through the first, biggest circle (16 m after take-off), then one long, gentle loop round the inflatables. Almost no height change. |
| 2 | The Gummy Wonderland | Steering left and right | 6 | A gentle slalom east past the gummy meadow, a wide swing north over the sea, a little more height |
| 3 | The Parisian Donut | Precision | 5 | Sweep into the street, straight down it, through the donut, out past the last façades |
| 4 | The Flying Bakery | Moving obstacles, longer curves | 4 | Climb round the beignet balloon (it drifts), circles that bob and slide, then down to the sea |
| 5 | The Fried-Egg Sunset | Height with the voice | 7 | A wave along the sunset shore: every crest and trough is a change of note |
| 6 | The Great Sugar Storm | Everything together | 10 | A climbing spiral beside the sugar mountain, up through the storm, the last and widest circle above the clouds |

Each circle holds a star (one pass collects both), so the counter shows circles.

## How the line is designed

`GameCourse` (editor) lays anchor points through each world, draws a smooth curve through them and relaxes it until
it is clear of scenery for the elephant's body plus a margin, at least 6 m above the floor, and within the level's
comfort limits. Those limits come from the elephant's measured flight: 10 m/s cruise, about 11.5 m turning radius at
full tilt, 5 m/s climb and 4 m/s descent.

| Level | Tightest turn | Steepest | Openings (radius) | Gaps between circles |
| --- | --- | --- | --- | --- |
| 1 | 17 m once, just after take-off and flown slowly; otherwise ≥ 34 m | 2° | 6.6–7.6 m | 40–58 m |
| 2 | 32 m | 9° | 7.2 m | 26–44 m |
| 3 | 31 m | 10° | 4.2–5.2 m, plus the donut (2.2 m) | 21–30 m |
| 4 | 30 m | 13° | 6.8 m | 28–64 m |
| 5 | 50 m | 18° | 6.8 m | 30–42 m |
| 6 | 37 m | 15° | 6.4 m, the last 9.4 m | 46–58 m |

Circles are only placed:
- where the line is straight or gently curved for the 20 m before them (no sharp turn into a circle);
- where the frame clears scenery and the way through is free;
- square to the line;
- in view of the circle before (within 38° of the way you are flying, nothing in between).

*Game › Regenerate Level Layout* rebuilds the line and the circles and prints these figures. Rebuild World upgrades
an older layout automatically. In the Scene view, *Game Course (editor preview)* shows every level's line and circles.

## Finding the way

- **Glow** flies the line a little ahead of you (further at speed, closer when slow) and through each circle's centre,
  leaving a ribbon of light. It never cuts through scenery: the line was checked. It waits when you fall behind.
- **The trail:** a luminous line with pulses travelling forward runs from just ahead of the elephant to the next
  circle, showing how to approach it, not just where it is.
- **The circles:** the next one glows, pulses and has a soft aura. The one after is softer, later ones are dim. Done
  ones turn a quiet pale pearl, stop being obstacles and lose their glow.
- **Off screen:** when the next circle is out of view, a small ring and arrow at the edge of the screen point to it.

## Passing a circle, assistance and missing one

- **Passing** counts when the elephant's centre crosses the opening, with a forgiving margin beyond its edge: 2.6 m in
  level 1, 1.5–2.2 m later, 1.2 m for the donut. Slightly off-centre is a pass; flying past the outside is not.
- **Flight assistance** (`GameDirector.assistStrength`, 0–2, default 1; each level scales it from 1.2 in level 1 to
  0.75 in level 6):
  - On the approach to the next circle (the last ~30 m, roughly facing it), it gently eases the elephant toward the
    line through the centre, sideways and in height, turns it a little toward the circle's axis, eases off excess speed
    and steadies the final metres. The frame never blocks the final pass.
  - Elsewhere it smooths small heading errors along Glow's way.
  - It backs off when you tilt firmly away on purpose, and never flies the route for you.
  - The donut keeps a stronger pull, because its 2 m hole is beyond what camera control can aim.
- **Missing a circle:** it stays the objective, and the next one is not lit up. Glow shows a wide return loop: carry
  on a little, turn round with a 24 m radius on whichever side is clear, and come back lined up 40 m before the
  circle. Points are never lost.
- **Lost** (more than 24 m from the line for 2 s): Glow comes back to you and shows a gentle curve back onto the line.
- **Back to the last circle:** if you'd rather not loop round, hover with both palms up for 3 s while missed or lost,
  or press F7. A hint offers this after a few seconds astray.
- **Recovery:** five bumps in 10 s, or 6 s at the edge of the flight area, still returns you to the last circle. You
  come back on the line just past it, facing along it, with the next circle in view.

The rest is unchanged:
- **Bonus pearls:** 100 points per circle and 50 per optional pearl, placed a little above or beside the line.
- **Hints** appear at first contact with a skill and when you struggle.
- **Saving:** progress is saved locally and resumed when Play starts.

## Keys

| Key | Does |
| --- | --- |
| 1–6 | Replay a level you've unlocked |
| F6 | New game (forget progress) |
| F7 | Back to the last star |
| R | After the finale: start again (levels stay unlocked) |

The flight keys (Space, G, A/D, W/S, B, ↑/N/↓, F1, F2, F5, H, M, Tab, F9) work as before.

## Changing the levels

The six layouts live in **`Game Levels.asset`** (next to this file): each level's flight line, circles, pearls,
gateway, assist strength and pass forgiveness. Select it to edit in the Inspector; Rebuild World keeps it, unless the
layout generator has changed (`layoutVersion`). To redesign a line, edit the anchor points in `Editor/GameCourse.cs`
and run *Regenerate Level Layout*.

- *DigiPhant › When Elephants Fly › Game › Validate Level Layout* checks every circle and pearl: clear of scenery,
  above the floor, inside the flight area.
- *Game › Regenerate Level Layout* recreates the lines, circles and pearls, and overwrites your edits.
- *Game › Capture Course Pictures* saves the map of all lines from above, each level's approach view and a missed
  circle's return loop to `Captures/course/`.

## Code

| Script | Role |
| --- | --- |
| `GameDirector` | Levels, collecting, score, gateways, progress along the line, missed and lost, assistance, the trail, checkpoints and recovery, finale, saving |
| `GameLevelSet`, `GameProgress` | Level data (the asset) and saved progress |
| `GameRoute`, `GameDubins` | The flight line (distances along it, nearest point, curvature); return loops that never turn too tightly |
| `GameCourse` (editor) | Designs the lines and places the circles; measures them against the elephant's limits |
| `GameCollectible`, `GameGateway`, `GameFx` | Stars and pearls, gateways, procedural meshes, chimes and particles |
| `DreamGuide` | Glow: flies the line ahead of the elephant through each circle's centre, with a ribbon of light; waits, comes back when you're lost, celebrates |
| `GameHud` | Level and world (top left), circles (top centre), score (top right), hints (bottom), the off-screen arrow, level-complete card, finale |
| `GameAutopilot` | Simulated player that follows Glow only (tests and demos), precise or deliberately imperfect |
| `GameSetup` (editor) | Adds the game on Rebuild World, creates the materials, generates and validates the layout |

## Testing status

**Simulated input (no camera, no microphone):** *Game › Run Game Tests (simulated input)* runs 84 checks.

- **The course,** per level, against the comfort limits above:
  - the line is clear for the body all the way;
  - no turn tighter than the level allows, and no sharp turn into a circle;
  - climbs and descents within the limit;
  - gaps between circles neither too short nor too long;
  - each circle in view of the one before;
  - openings of the right size, and the first circle right after take-off.
- **The rules:**
  - no duplicate points, no skipping levels;
  - recovery keeps points and comes back on the line;
  - a slightly off-centre pass counts, flying past the outside doesn't;
  - the circle hierarchy (done, current, next, later);
  - saving.
- **Missing and getting lost:**
  - a miss keeps the circle as the objective, without lighting up the next;
  - Glow's return loop never turns tighter than 24 m and doesn't begin with an about-turn;
  - following Glow round completes the circle;
  - hovering returns to the last circle;
  - when lost, Glow comes back and leads to the next circle.
- **A deliberately imperfect simulated player** (reacts 0.4 s late, tilts and hums in coarse steps, with a wandering
  error) flew every level with and without assistance:
  - **with assistance:** 40/40 circles on the first try, no misses, no bumps;
  - **without:** 23/40, four levels not finished within 5 minutes.
- **A precise Glow-following player** flew the whole game in 3.3 min: every circle, no miss, no bump, no recovery.

**Not yet tested:**
- with a person, live camera and microphone;
- the on-screen interface and the off-screen arrow, seen only in the built player's recording.

Check level 1's bend after take-off first, and the donut.
