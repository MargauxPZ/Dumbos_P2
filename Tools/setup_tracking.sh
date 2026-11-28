#!/bin/bash
# Sets up the camera tracking for this project (macOS):
#   1. clones the course starter into DigiPhantStarter/ (at the commit this project was built on),
#   2. adds the team's tracking changes (thumb gestures and flight packet),
#   3. creates the Python environment Unity launches (DigiPhantStarter/Tracking/.venv),
#   4. runs the tracking tests.
# Run from anywhere:  ./Tools/setup_tracking.sh
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
STARTER="$ROOT/DigiPhantStarter"
STARTER_URL="https://github.com/kommanderpi/studentstarter.git"
STARTER_COMMIT="4e6dab5271c618d1c0bfb2022c41c0d37cd8d69f"

echo "== 1/4 Course starter"
if [ ! -d "$STARTER/.git" ]; then
    git clone "$STARTER_URL" "$STARTER"
fi
git -C "$STARTER" fetch --quiet origin || true
git -C "$STARTER" checkout --quiet "$STARTER_COMMIT"

echo "== 2/4 Team tracking changes"
cp "$ROOT/Tracking/dream_gestures.py" "$ROOT/Tracking/test_dream_gestures.py" "$ROOT/Tracking/gesture_recognizer.task" "$STARTER/Tracking/"
if git -C "$STARTER" apply --reverse --check "$ROOT/Tracking/bridge.patch" 2>/dev/null; then
    echo "bridge.py already has the team changes"
else
    git -C "$STARTER" apply "$ROOT/Tracking/bridge.patch"
    echo "bridge.py patched"
fi

echo "== 3/4 Python environment"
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
"$STARTER/Tracking/.venv/bin/python" -m pip install --quiet -r "$STARTER/Tracking/requirements.txt"

echo "== 4/4 Tests"
cd "$STARTER/Tracking"
.venv/bin/python -m unittest discover -p "test_*.py"

echo
echo "Tracking is ready. Open the project in Unity and press Play in Assets/WhenElephantsFly/Scenes/WhenElephantsFly.unity."
