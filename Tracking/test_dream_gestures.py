"""Tests for the TrialTeam thumb-gesture addition (dream_gestures.py)."""
import math
import unittest
from types import SimpleNamespace as P

import dream_gestures as g


def hand(thumb_angle_deg, fingers_curled=True, thumb_length=.12):
    """A fake 21-point hand in normalised image coords (y grows downward).
    Wrist at (.5, .6); fingers point up when open, fold back toward the palm when curled."""
    pts = [P(x=.5, y=.6, z=0) for _ in range(21)]
    pts[9] = P(x=.5, y=.5, z=0)                       # middle MCP: hand scale = .1
    for k, (mcp, pip, tip) in enumerate(g.FINGERS):
        x = .46 + k * .027
        pts[mcp] = P(x=x, y=.51, z=0)
        pts[pip] = P(x=x, y=.46, z=0)
        pts[tip] = P(x=x, y=.53 if fingers_curled else .40, z=0)
    pts[g.THUMB_MCP] = P(x=.44, y=.55, z=0)
    a = math.radians(thumb_angle_deg)
    pts[g.THUMB_TIP] = P(x=.44 + math.cos(a) * thumb_length, y=.55 - math.sin(a) * thumb_length, z=0)
    return pts


class ThumbDirectionTests(unittest.TestCase):
    def test_up_and_down(self):
        self.assertEqual(g.thumb_direction(hand(90)), 'up')
        self.assertEqual(g.thumb_direction(hand(-90)), 'down')

    def test_sideways_uses_performers_own_side(self):
        # Unmirrored camera: thumb toward image right is the performer's own left.
        self.assertEqual(g.thumb_direction(hand(0)), 'left')
        self.assertEqual(g.thumb_direction(hand(180)), 'right')

    def test_natural_hitchhiker_thumb_counts_as_sideways(self):
        # A sideways thumb usually tilts upward; it should still turn, not walk.
        self.assertEqual(g.thumb_direction(hand(40)), 'left')
        self.assertEqual(g.thumb_direction(hand(140)), 'right')

    def test_mostly_vertical_thumb_counts_as_up(self):
        self.assertEqual(g.thumb_direction(hand(62)), 'up')

    def test_open_hand_is_not_a_thumb_command(self):
        self.assertIsNone(g.thumb_direction(hand(90, fingers_curled=False)))

    def test_tucked_thumb_fist_is_not_a_thumb_command(self):
        self.assertIsNone(g.thumb_direction(hand(90, thumb_length=.02)))

    def test_too_few_points(self):
        self.assertIsNone(g.thumb_direction(hand(90)[:10]))


@unittest.skipUnless(g.MODEL.exists(), 'gesture model not downloaded')
class RecognizerSmokeTest(unittest.TestCase):
    def test_model_loads_and_reports_stop_without_hands(self):
        import numpy as np
        import mediapipe as mp
        from mediapipe.tasks import python
        from mediapipe.tasks.python import vision
        control = g.ThumbControl(vision, python)
        try:
            image = mp.Image(image_format=mp.ImageFormat.SRGB, data=np.zeros((240, 320, 3), np.uint8))
            for t in range(4):
                state, hands = control.update(image, 1000 + t * 33)
            self.assertEqual(state['travel'], 0)
            self.assertEqual(state['turn'], 0)
            self.assertEqual(hands, [])
        finally:
            control.close()


if __name__ == '__main__':
    unittest.main()


class FlightPacketTests(unittest.TestCase):
    def body(self):
        pts = [P(x=.5, y=.5, z=0, visibility=.9, presence=.95) for _ in range(33)]
        pts[11] = P(x=.6, y=.4, z=0, visibility=.9, presence=.95)   # own left shoulder (image right)
        pts[12] = P(x=.4, y=.4, z=0, visibility=.8, presence=.95)
        return pts

    def test_layout_and_values(self):
        import json
        world = [P(x=i * .01, y=-i * .01, z=.1) for i in range(33)]
        data = json.loads(g.flight_packet(self.body(), world, [True, False], 16 / 9, 1234))
        self.assertEqual(data['version'], 1)
        self.assertEqual(data['t'], 1234)
        self.assertEqual(len(data['p']), 4 * len(g.FLIGHT_LANDMARKS))
        self.assertEqual(len(data['w']), 3 * len(g.FLIGHT_LANDMARKS))
        self.assertEqual(data['p'][4:8], [.6, .4, 0, .9])          # second landmark = own left shoulder
        self.assertEqual(data['open'], [1, 0])
        self.assertAlmostEqual(data['aspect'], 1.7778, places=3)

    def test_missing_body(self):
        import json
        data = json.loads(g.flight_packet(None, None, [False, False], 1.5, 5))
        self.assertEqual(data['p'], [])
        self.assertEqual(data['w'], [])


class FlightZoneTests(unittest.TestCase):
    def person(self, x, width=.1, visibility=.9):
        pts = [P(x=x, y=.5, z=0, visibility=visibility, presence=.95) for _ in range(33)]
        pts[11] = P(x=x + width / 2, y=.4, z=0, visibility=visibility, presence=.95)
        pts[12] = P(x=x - width / 2, y=.4, z=0, visibility=visibility, presence=.95)
        return pts

    def test_left_and_right_thirds_turn_centre_flaps(self):
        poses = [self.person(.85), self.person(.5), self.person(.15)]
        self.assertEqual(g.zone_people(poses), (2, 1, 0))

    def test_empty_zones_and_invisible_people(self):
        self.assertEqual(g.zone_people([self.person(.5)]), (None, 0, None))
        self.assertEqual(g.zone_people([self.person(.1, visibility=.2)]), (None, None, None))

    def test_nearest_person_wins_a_shared_zone(self):
        poses = [self.person(.8, width=.08), self.person(.9, width=.15)]
        self.assertEqual(g.zone_people(poses), (None, None, 1))

    def test_packet_carries_steerer_without_flapper(self):
        import json
        data = json.loads(g.flight_packet(None, None, [False, False], 1.5, 5, steer=self.person(.15), zones=True,
                                          right=self.person(.85)))
        self.assertEqual(data['p'], [])
        self.assertEqual(len(data['s']), 4 * len(g.FLIGHT_LANDMARKS))
        self.assertEqual(len(data['r']), 4 * len(g.FLIGHT_LANDMARKS))
        self.assertEqual(data['zones'], 1)
