"""Thumb gestures for "When Elephants Fly" (TrialTeam), added beside the DigiPhant pose bridge.

Uses MediaPipe's Gesture Recognizer (hand landmarks + canned gestures) on the same camera frame
as the pose model, and turns P1's thumb into travel and turning:

    thumb up        -> walk forward (held > RUN_AFTER seconds: run)
    thumb down      -> walk backward
    thumb to the performer's own left / right -> turn left / right
    open palm, fist, no thumb, no hand -> stop

The image is unmirrored, so the performer's own left appears on the image's right.
Results go to Unity as small JSON datagrams on the bridge's base port + 3 (5058 by default);
the DigiPhant pose protocol on base port 5055 is unchanged.

Flight (embodied flying, three players): the camera frame is split into three vertical zones as seen on
the (unmirrored) preview. The person in the left zone leans to turn left, the person in the right zone leans to
turn right, and the centre player flaps and sings (microphone). flight_packet() sends, on base port + 4 (5059),
the flapper's key landmarks (image coordinates with visibility, MediaPipe's metric world coordinates) and open
palms, plus both turners' image landmarks. Unity turns these into ear, flap, brake and steering signals.
"""
import json
import math
import time
from pathlib import Path

MODEL = Path(__file__).parent / 'gesture_recognizer.task'
RUN_AFTER = 1.5          # seconds of continuous thumbs-up before running
HOLD_FRAMES = 3          # a new gesture must persist this many frames (debounce)
WALK, RUN, BACK = .6, 1.0, -.7
SIDEWAYS_RATIO = .8      # sideways when |horizontal| >= 0.8 x |vertical| (about 51 degrees from vertical)

# Hand landmark indices (MediaPipe hand model)
WRIST, THUMB_MCP, THUMB_TIP = 0, 2, 4
FINGERS = ((5, 6, 8), (9, 10, 12), (13, 14, 16), (17, 18, 20))   # (mcp, pip, tip) for index..pinky


def _d(a, b):
    """3D distance (MediaPipe hand z is roughly in the same units as x): robust when the fist turns."""
    return math.sqrt((a.x - b.x) ** 2 + (a.y - b.y) ** 2 + (getattr(a, 'z', 0) - getattr(b, 'z', 0)) ** 2)


def thumb_angle(landmarks):
    """Image-space angle of the thumb (MCP to tip), degrees: 0 = image right, 90 = up."""
    dx = landmarks[THUMB_TIP].x - landmarks[THUMB_MCP].x
    dy = landmarks[THUMB_MCP].y - landmarks[THUMB_TIP].y          # image y grows downward
    return math.degrees(math.atan2(dy, dx))


def thumb_direction(landmarks):
    """Returns 'up', 'down', 'left', 'right' (performer's own left/right) or None.

    Thumb must be extended and at least two of the four fingers curled, so an open hand
    or a fist with the thumb tucked in never counts as a thumb command. A thumb that points
    more sideways than vertically counts as sideways (natural hitch-hiker thumbs tilt upward).
    """
    if len(landmarks) < 21:
        return None
    wrist = landmarks[WRIST]
    scale = _d(wrist, landmarks[9]) or 1e-6
    curled = sum(1 for mcp, pip, tip in FINGERS if _d(landmarks[tip], wrist) < _d(landmarks[pip], wrist) * 1.08)
    thumb_len = _d(landmarks[THUMB_TIP], landmarks[THUMB_MCP])
    thumb_out = _d(landmarks[THUMB_TIP], landmarks[5])
    if curled < 2 or thumb_len < .4 * scale or thumb_out < .5 * scale:
        return None
    dx = landmarks[THUMB_TIP].x - landmarks[THUMB_MCP].x
    dy = landmarks[THUMB_MCP].y - landmarks[THUMB_TIP].y          # image y grows downward
    if abs(dx) >= abs(dy) * SIDEWAYS_RATIO:
        return 'left' if dx > 0 else 'right'   # image right = performer's own left (unmirrored camera)
    return 'up' if dy > 0 else 'down'


class ThumbControl:
    def __init__(self, vision, python, model=MODEL, num_hands=2):
        options = vision.GestureRecognizerOptions(
            base_options=python.BaseOptions(model_asset_path=str(model)),
            running_mode=vision.RunningMode.VIDEO, num_hands=num_hands,
            min_hand_detection_confidence=.5, min_hand_presence_confidence=.5, min_tracking_confidence=.5)
        self.recognizer = vision.GestureRecognizer.create_from_options(options)
        self.candidate, self.candidate_frames, self.stable = None, 0, None
        self.up_since = None
        self.last = {'travel': 0.0, 'turn': 0.0, 'gesture': 'none', 'hands': 0}
        self.open_palms = [False, False]   # P1's own left, right

    def close(self):
        self.recognizer.close()

    def update(self, image, timestamp_ms, wrists=None, palm_wrists=None):
        """Run the recognizer; wrists = [(x, y), ...] of P1 in normalised image coords (optional).
        palm_wrists: the flapper's wrists, for the flight brake (defaults to wrists)."""
        result = self.recognizer.recognize_for_video(image, timestamp_ms)
        hands = list(result.hand_landmarks or [])
        names = [g[0].category_name if g else 'None' for g in (result.gestures or [])]
        # Open palms per flapper wrist (person's own left = [0], right = [1]), for the flight brake.
        self.open_palms = [False, False]
        palm_wrists = palm_wrists if palm_wrists is not None else wrists
        if palm_wrists and hands:
            for i, h in enumerate(hands):
                if i < len(names) and names[i] == 'Open_Palm':
                    d = [math.hypot(h[WRIST].x - x, h[WRIST].y - y) for x, y in palm_wrists]
                    side = 0 if d[0] <= d[1] else 1
                    if d[side] < .12:
                        self.open_palms[side] = True
        # Keep only hands that belong to P1 (closest to P1's wrists), when P1 is known.
        if wrists and hands:
            def near(h):
                return min(math.hypot(h[WRIST].x - x, h[WRIST].y - y) for x, y in wrists)
            keep = [i for i, h in enumerate(hands) if near(h) < .12]
            hands = [hands[i] for i in keep]
            names = [names[i] for i in keep if i < len(names)]
        directions = []
        for i, h in enumerate(hands):
            d = thumb_direction(h)
            # The recognizer's own thumb labels confirm up/down when our geometry is unsure.
            if d is None and i < len(names):
                d = {'Thumb_Up': 'up', 'Thumb_Down': 'down'}.get(names[i])
            if d:
                directions.append(d)
        command = '+'.join(sorted(set(directions))) or 'none'
        # Debounce: switch only after HOLD_FRAMES consistent frames (stops flicker).
        if command == self.candidate:
            self.candidate_frames += 1
        else:
            self.candidate, self.candidate_frames = command, 1
        if self.candidate_frames >= HOLD_FRAMES or self.stable is None:
            self.stable = self.candidate
        travel = turn = 0.0
        parts = self.stable.split('+') if self.stable != 'none' else []
        now = time.monotonic()
        if 'up' in parts:
            self.up_since = self.up_since or now
            travel = RUN if now - self.up_since >= RUN_AFTER else WALK
        else:
            self.up_since = None
            if 'down' in parts:
                travel = BACK
        if 'left' in parts:
            turn -= 1.0
        if 'right' in parts:
            turn += 1.0
        angles = [round(thumb_angle(h)) for h in hands if len(h) >= 21]
        self.last = {'travel': travel, 'turn': turn, 'gesture': self.stable, 'hands': len(hands), 'angles': angles}
        return self.last, hands

    def packet(self):
        data = {k: v for k, v in self.last.items() if k != 'angles'}
        return json.dumps(dict(version=1, **data)).encode()


def draw(frame, cv2, hands, state):
    """Overlay hand points and the current thumb command on the preview frame."""
    h, w = frame.shape[:2]
    for lm in hands:
        for p in lm:
            cv2.circle(frame, (int(p.x * w), int(p.y * h)), 3, (255, 255, 255), -1, cv2.LINE_AA)
        tip = lm[THUMB_TIP]
        cv2.circle(frame, (int(tip.x * w), int(tip.y * h)), 7, (60, 200, 255), -1, cv2.LINE_AA)
    words = {'none': 'thumbs: stop', 'up': 'thumb up: forward', 'down': 'thumb down: back',
             'left': 'thumb left: turn left', 'right': 'thumb right: turn right'}
    label = words.get(state['gesture'], 'thumbs: ' + state['gesture'].replace('+', ' + '))
    if state['travel'] >= RUN:
        label = 'thumb up (held): run'
    if state.get('angles'):
        label += '   (thumb ' + ', '.join(f'{a} deg' for a in state['angles']) + ')'
    cv2.putText(frame, label, (12, h - 14), cv2.FONT_HERSHEY_SIMPLEX, .6, (20, 20, 20), 4, cv2.LINE_AA)
    cv2.putText(frame, label, (12, h - 14), cv2.FONT_HERSHEY_SIMPLEX, .6, (60, 200, 255), 2, cv2.LINE_AA)


ZONES = ('LEFT: lean left', 'FLAP + VOICE: arms, hum', 'RIGHT: lean right')
LEFT_ZONE, FLAP_ZONE, RIGHT_ZONE = 0, 1, 2


def zone_people(poses, min_visibility=.5):
    """Picks the left turner (left third of the frame), the flapper (centre) and the right turner (right third)
    from all detected poses. Zones are by shoulder centre in the unmirrored image, as the preview shows it. If
    several people share a zone, the one nearest the camera (widest shoulders) wins.
    Returns (left_index, flap_index, right_index), None where a zone is empty."""
    best = [None, None, None]
    for index, lm in enumerate(poses):
        ls, rs = lm[11], lm[12]
        if min(_vis(ls), _vis(rs)) < min_visibility:
            continue
        x = (ls.x + rs.x) / 2
        zone = 0 if x < 1 / 3 else 1 if x < 2 / 3 else 2
        width = math.hypot(ls.x - rs.x, ls.y - rs.y)
        if best[zone] is None or width > best[zone][0]:
            best[zone] = (width, index)
    pick = [b[1] if b else None for b in best]
    return pick[LEFT_ZONE], pick[FLAP_ZONE], pick[RIGHT_ZONE]


def _vis(lm):
    return min(getattr(lm, 'visibility', 1.0) or 0.0, getattr(lm, 'presence', 1.0) or 0.0)


def draw_dividers(frame, cv2):
    """Red lines between the three flight zones."""
    h, w = frame.shape[:2]
    for k in (1, 2):
        x = round(w * k / 3)
        cv2.line(frame, (x, 0), (x, h), (40, 40, 230), 2, cv2.LINE_AA)


def draw_zones(frame, cv2, occupied=(False, False, False), top=0):
    """Zone dividers and labels on the preview frame (green label = someone is tracked there).
    Text is sized from the frame, so it stays legible after Unity's preview is downscaled to 320 px."""
    draw_dividers(frame, cv2)
    h, w = frame.shape[:2]
    pad = max(4, round(w / 100))
    font = cv2.FONT_HERSHEY_SIMPLEX
    for k, label in enumerate(ZONES):
        color = (100, 230, 100) if occupied[k] else (230, 230, 230)
        left, room = round(w * k / 3) + pad, w / 3 - 2 * pad
        y = top + pad
        for text, cap in zip(label.split(': '), (h / 300, h / 520)):
            (tw, th), _ = cv2.getTextSize(text, font, 1, 1)
            scale = min(cap, room / max(tw, 1))
            thick = max(1, round(scale * 2))
            y += round(th * scale) + pad
            cv2.putText(frame, text, (left, y), font, scale, (20, 20, 20), thick + 3, cv2.LINE_AA)
            cv2.putText(frame, text, (left, y), font, scale, color, thick, cv2.LINE_AA)


# Pose landmark indices sent for flight: nose, shoulders, elbows, wrists, hips (person's own left first).
FLIGHT_LANDMARKS = (0, 11, 12, 13, 14, 15, 16, 23, 24)


def flight_packet(landmarks, world, open_palms, aspect, timestamp_ms, steer=None, zones=False, right=None):
    """Flight landmarks as JSON bytes. landmarks: the flapper's normalised image landmarks; world: their metric
    world landmarks (or None); aspect: image width / height; steer / right: the left / right turners' image
    landmarks (zones mode). zones=True tells Unity that steering comes only from 's' (turns left) and 'r' (turns
    right). Missing data is sent as empty arrays."""
    def image(lms):
        out = []
        for i in FLIGHT_LANDMARKS:
            lm = lms[i]
            out += [round(lm.x, 5), round(lm.y, 5), round(getattr(lm, 'z', 0.0), 5), round(_vis(lm), 3)]
        return out
    s = image(steer) if steer is not None else []
    r = image(right) if right is not None else []
    if landmarks is None:
        return json.dumps({'version': 1, 't': timestamp_ms, 'aspect': aspect, 'p': [], 'w': [], 'open': [0, 0],
                           's': s, 'r': r, 'zones': int(zones)}).encode()
    p = image(landmarks)
    w = []
    if world is not None:
        for i in FLIGHT_LANDMARKS:
            lm = world[i]
            w += [round(lm.x, 5), round(lm.y, 5), round(lm.z, 5)]
    packet = {'version': 1, 't': timestamp_ms, 'aspect': round(aspect, 4), 'p': p, 'w': w,
              'open': [1 if open_palms[0] else 0, 1 if open_palms[1] else 0], 's': s, 'r': r, 'zones': int(zones)}
    return json.dumps(packet, allow_nan=False).encode()
