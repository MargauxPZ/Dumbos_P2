# TrialTeam P2: When Elephants Fly

A Unity project built on the course's DigiPhant starter. You control an elephant with your body through the
camera, travel through a dream world and fly using the elephant's ears as wings.

These steps are for **macOS**. Setup takes about 30 minutes, most of it downloads.

## 1. Install the tools (once)

1. **Accept the GitHub invitation** to this repository. It arrives by email, or appears at github.com/notifications.
2. **Unity Hub** from https://unity.com/download, then in Unity Hub install **Unity 6000.6.10f1**.
   It must be this exact version: a different one re-imports the whole project and can break it.
3. **Git**: open Terminal and run `git --version`. If macOS offers to install the developer tools, accept.
4. **Git LFS** (stores the textures and models): download it from https://git-lfs.com, unzip it,
   then in Terminal:
   ```bash
   cd ~/Downloads/git-lfs-3.8.1 && sudo ./install.sh
   ```
   Then, in any folder:
   ```bash
   git lfs install
   ```
5. **Python 3.12** from https://www.python.org/downloads/ (needed for the camera tracking).

## 2. Get the project (once)

In Terminal, go to the folder where you keep projects, then:

```bash
git clone https://github.com/MargauxPZ/TrialTeam_P2.git
```

```bash
cd TrialTeam_P2
```

Set up the camera tracking (this downloads the course starter and installs the Python packages):

```bash
./Tools/setup_tracking.sh
```

It ends with `Tracking is ready`. If it stops with an error, send the last lines to the team.

## 3. Open it in Unity

1. In Unity Hub: **Add › Add project from disk** and choose the `TrialTeam_P2` folder.
2. Open it. The first import takes several minutes. That's normal.
3. Open a scene from the Project window:
   - `Assets/WhenElephantsFly/Scenes/WhenElephantsFly.unity`: the dream world and flight;
   - `Assets/StudentWork/TrialTeam_Elephant.unity`: the savannah course.
4. Press **Play**. The first time, allow Unity to use the camera (and the microphone, for humming in flight).

**No camera handy?** In the dream world you can fly with the keyboard: **Space** flap, **G** glide, **A / D** tilt,
**W / S** lean, **B** brake, **↑ / N / ↓** hum high, middle, low. **F1** runs the tutorial. All controls are in
`Assets/WhenElephantsFly/FLIGHT.md`.

## 4. Working together

Every time you start:

```bash
git pull
```

When you've finished something that works, save it and share it:

```bash
git add -A
```

```bash
git commit -m "Short description of what you changed"
```

```bash
git push
```

If `git push` is refused because someone pushed first, run `git pull`, then `git push` again.

**Team rules:**

- **Scenes are hard to merge.** Before editing a scene, tell the team, and pull just before you start. Two people
  editing the same scene at the same time means one of you loses their changes.
- **The dream world scene is generated.** `WhenElephantsFly.unity` is rebuilt by
  **DigiPhant › When Elephants Fly › Rebuild World**, which overwrites any hand edits. Change it through the scripts in
  `Assets/WhenElephantsFly/Editor/`. Only one person runs Rebuild World and commits the result; everyone else pulls.
- **Don't commit** `Library`, `Temp`, `Logs`, `Builds`, `Captures` or `DigiPhantStarter`. They're ignored already;
  if they ever show up in `git status`, ask before committing.
- **Close Unity before `git pull`** if someone changed scenes, so Unity reloads them cleanly.

## Where things are

| Folder | What's in it |
| --- | --- |
| `Assets/WhenElephantsFly/` | The dream world and flight: scripts, editor tools, `README.md` and `FLIGHT.md` |
| `Assets/StudentWork/` | The team's savannah course scene |
| `Assets/DigiPhant/`, `Assets/Elephant/`, `Assets/SavannahCourse/` | From the course starter |
| `Tracking/` | The team's camera tracking additions (copied into the starter by the setup script) |
| `docs/` | Design notes and reference images |
| `DIGIPHANT_SETUP.md` | Detailed setup record and checks |

## Problems

| You see | Fix |
| --- | --- |
| Pink materials, or tiny `.png` files that won't open | The large files didn't download. In the project folder, run `git lfs pull` |
| `git: 'lfs' is not a git command` | Git LFS isn't installed (step 1.4) |
| Camera preview stays black | Run `./Tools/setup_tracking.sh` again; allow camera access in System Settings › Privacy & Security › Camera |
| Unity asks to upgrade the project | Wrong Unity version: close it without upgrading and open it with 6000.6.10f1 |
