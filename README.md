Heyaa.

📓 **Our project journal (what we built, day by day, problems + screenshots):**
[Dumboooo: DigiPhant project journal on Notion](https://app.notion.com/p/426c86e2c491813591ecc064c7daf3a3)

## I'd recommend u to install these first

- **) I have been using unity 6000.6.10f1)**
- then: **Git**: type `git --version` in Terminal. If your Mac offers to install developer tools, say yes.
- **Git LFS**, for the textures and models. Download it from https://git-lfs.com, unzip it, then run:
  ```bash
  cd ~/Downloads/git-lfs-3.8.1 && sudo ./install.sh
  ```
  ```bash
  git lfs install
  ```

## now get the project

In Terminal, go to wherever you keep your projects and run:

```bash
git clone https://github.com/MargauxPZ/TrialTeam_P2.git
```

```bash
cd TrialTeam_P2
```

```bash
./Tools/setup_tracking.sh
```

## Open it

In Unity Hub, click **Add › Add project from disk** and pick the `TrialTeam_P2` folder. The first time it takes a
while to open...

The scenes:

- `Assets/WhenElephantsFly/Scenes/WhenElephantsFly.unity` is the dream world with the flying
- `Assets/StudentWork/TrialTeam_Elephant.unity` is the savannah course

Press Play and let Unity use your camera (and you can try already with ur mic, the elephant goes up and down when you hum..supposed to).

if you want to try without the camera u can fly with the keyboard: Space to flap, G to glide, A and D to tilt, W and S to lean,
B to brake, and the up, N and down keys to hum high, middle and low. F1 starts the tutorial. Everything else is in
`Assets/WhenElephantsFly/FLIGHT.md`.

## pls check always for the latest vers.

```bash
git pull
```

When something works, send it up:

```bash
git add -A
```

```bash
git commit -m "what you changed"
```

```bash
git push
```

Also..a few thing:

- Scenes don't merge well... pls say before you edit one, and pull right before you start
- The dream world scene gets rebuilt from code (**DigiPhant › When Elephants Fly › Rebuild World**), so anything
  you change by hand in it disappears. Change the scripts in `Assets/WhenElephantsFly/Editor/` instead. Let's have
  one person rebuild and push it, and everyone else pulls. + close unity before pulling if someone changed a scene pls


& more dets on the setup are in `DIGIPHANT_SETUP.md`, and how the dream world and the flying work is in
`Assets/WhenElephantsFly/README.md` and `FLIGHT.md`
