# When Elephants Fly

Hi team! This is our DigiPhant project. You move the elephant with your body through the camera, walk it through
a dream world, and then fly with its ears as wings.

Here's how to get it running on your Mac. Give yourself about half an hour, mostly waiting for downloads.

## Install these first

- **Unity 6000.6.10f1** through Unity Hub (https://unity.com/download). Please use exactly this version,
  otherwise Unity re-imports everything and things break.
- **Git**: type `git --version` in Terminal. If your Mac offers to install developer tools, say yes.
- **Git LFS**, for the textures and models. Download it from https://git-lfs.com, unzip it, then run:
  ```bash
  cd ~/Downloads/git-lfs-3.8.1 && sudo ./install.sh
  ```
  ```bash
  git lfs install
  ```
- **Python 3.12** from https://www.python.org/downloads/, for the camera tracking.

And accept my GitHub invite, otherwise you can't download the project.

## Get the project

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

The last one sets up the camera tracking. It grabs the course starter, adds our changes and installs the Python
stuff. When you see `Tracking is ready`, you're good. If it fails, send me the last few lines.

## Open it

In Unity Hub, click **Add › Add project from disk** and pick the `TrialTeam_P2` folder. The first time it takes a
while to open, don't worry.

The scenes:

- `Assets/WhenElephantsFly/Scenes/WhenElephantsFly.unity` is the dream world with the flying
- `Assets/StudentWork/TrialTeam_Elephant.unity` is the savannah course

Press Play and let Unity use your camera (and your mic, the elephant goes up and down when you hum).

No camera around? You can fly with the keyboard: Space to flap, G to glide, A and D to tilt, W and S to lean,
B to brake, and the up, N and down keys to hum high, middle and low. F1 starts the tutorial. Everything else is in
`Assets/WhenElephantsFly/FLIGHT.md`.

## How we work together

Before you start, grab the latest version:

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

If the push gets refused, someone pushed before you. Just `git pull` and push again.

A few things so we don't step on each other:

- Scenes don't merge well. Tell the group before you edit one, and pull right before you start.
- The dream world scene gets rebuilt from code (**DigiPhant › When Elephants Fly › Rebuild World**), so anything
  you change by hand in it disappears. Change the scripts in `Assets/WhenElephantsFly/Editor/` instead. Let's have
  one person rebuild and push it, and everyone else pulls.
- Close Unity before pulling if someone changed a scene.
- `Library`, `Builds`, `Captures` and `DigiPhantStarter` stay on your computer, Git already ignores them.

## If something's off

- **Pink materials or images that won't open:** the big files didn't download. Run `git lfs pull` in the project folder.
- **`git: 'lfs' is not a git command`:** Git LFS isn't installed yet, see the top.
- **Black camera preview:** run `./Tools/setup_tracking.sh` again and check Unity is allowed to use the camera in
  System Settings › Privacy & Security › Camera.
- **Unity wants to upgrade the project:** say no! It's the wrong Unity version, open it with 6000.6.10f1.

More details on the setup are in `DIGIPHANT_SETUP.md`, and how the dream world and the flying work is in
`Assets/WhenElephantsFly/README.md` and `FLIGHT.md`.

Message me if you get stuck!
