#!/bin/bash
# Rebuilds everything this repository leaves out on purpose (macOS):
#   1. clones the course starter into DigiPhantStarter/ at the commit this project was built on,
#   2. restores the supplied elephant (Assets/Elephant + Elephant.meta, original metadata) from it,
#   3. adds the team's tracking changes (zones, flight packet, thumb gestures) and the gesture model,
#   4. creates the Python environment Unity launches (DigiPhantStarter/Tracking/.venv),
#   5. runs the tracking tests.
# Safe to run again after every pull:  ./Tools/setup_tracking.sh
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
STARTER="$ROOT/DigiPhantStarter"
STARTER_URL="https://github.com/kommanderpi/studentstarter.git"
STARTER_COMMIT="4e6dab5271c618d1c0bfb2022c41c0d37cd8d69f"
GESTURE_URL="https://storage.googleapis.com/mediapipe-models/gesture_recognizer/gesture_recognizer/float16/1/gesture_recognizer.task"
GESTURE_SHA256="97952348cf6a6a4915c2ea1496b4b37ebabc50cbbf80571435643c455f2b0482"

echo "== 1/5 Course starter ($STARTER_COMMIT)"
if [ ! -d "$STARTER/.git" ]; then
    git clone "$STARTER_URL" "$STARTER"
fi
git -C "$STARTER" fetch --quiet origin || true
# Reset bridge.py to the starter's version so the team patch always applies cleanly (other files are untouched).
git -C "$STARTER" checkout --quiet "$STARTER_COMMIT" -- Tracking/bridge.py 2>/dev/null || true
git -C "$STARTER" checkout --quiet "$STARTER_COMMIT"

echo "== 2/5 Supplied elephant"
if [ -d "$ROOT/Assets/Elephant" ] && [ -f "$ROOT/Assets/Elephant.meta" ]; then
    echo "Assets/Elephant already present (left as it is)"
else
    rm -rf "$ROOT/Assets/Elephant"
    cp -R "$STARTER/Elephant" "$ROOT/Assets/Elephant"
    cp "$STARTER/Elephant.meta" "$ROOT/Assets/Elephant.meta"
    echo "restored Assets/Elephant and Elephant.meta from the starter (original .meta files kept)"
fi

echo "== 3/5 Team tracking changes"
cp "$ROOT/Tracking/dream_gestures.py" "$ROOT/Tracking/test_dream_gestures.py" "$STARTER/Tracking/"
git -C "$STARTER" apply "$ROOT/Tracking/bridge.patch"
echo "bridge.py patched"
MODEL="$STARTER/Tracking/gesture_recognizer.task"
if [ ! -f "$MODEL" ] || [ "$(shasum -a 256 "$MODEL" | cut -d' ' -f1)" != "$GESTURE_SHA256" ]; then
    echo "downloading MediaPipe's gesture recognizer model (8 MB, Apache 2.0)"
    curl -fL --silent --show-error -o "$MODEL" "$GESTURE_URL"
fi
if [ "$(shasum -a 256 "$MODEL" | cut -d' ' -f1)" != "$GESTURE_SHA256" ]; then
    echo "gesture_recognizer.task does not match the expected checksum" >&2
    exit 1
fi

echo "== 4/5 Python environment"
PY=""
for candidate in python3.12 python3.14 python3.15 python3.13 python3; do
    if command -v "$candidate" >/dev/null 2>&1; then PY="$candidate"; break; fi
done
if [ -z "$PY" ]; then
    echo "No Python 3 found. Install Python 3.12 from https://www.python.org/downloads/ and run this again." >&2
    exit 1
fi
echo "using $($PY --version)"
if [ ! -x "$STARTER/Tracking/.venv/bin/python" ]; then
    "$PY" -m venv "$STARTER/Tracking/.venv"
fi
"$STARTER/Tracking/.venv/bin/python" -m pip install --quiet --upgrade pip
"$STARTER/Tracking/.venv/bin/python" -m pip install --quiet -r "$ROOT/Tracking/requirements.txt"

echo "== 5/5 Tests"
cd "$STARTER/Tracking"
.venv/bin/python -m unittest discover -p "test_*.py"

echo
echo "Ready. Open the project in Unity and press Play in Assets/WhenElephantsFly/Scenes/Circus.unity."
