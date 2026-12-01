using System.Collections.Generic;
using UnityEngine;
using WhenElephantsFly.Flight;

namespace WhenElephantsFly.Game
{
    /// <summary>
    /// SIMULATED player for tests and demos: it only looks at Glow (never at the hidden objectives) and turns that
    /// into synthetic body and voice input: flap to take off and cruise, tilt toward Glow, hum higher or lower to
    /// match Glow's height, glide through sharp turns, open palms when overshooting a close target.
    /// Imperfect mode behaves more like a person with body tracking and a voice: it reacts to Glow 0.4 s late, only
    /// adjusts every quarter second, tilts and hums in coarse steps with a slowly wandering error.
    /// </summary>
    public class GameAutopilot
    {
        readonly GameDirector game;
        readonly ElephantFlight flight;
        readonly bool imperfect;
        readonly System.Random rng;
        readonly Queue<(float t, Vector3 p)> seen = new Queue<(float, Vector3)>();
        float flapStart = -1, nextDecision, bank, pitch, bankErr, pitchErr;
        bool glide;

        public GameAutopilot(GameDirector game, ElephantFlight flight, bool imperfect = false, int seed = 7)
        {
            this.game = game; this.flight = flight; this.imperfect = imperfect; rng = new System.Random(seed);
        }

        public FlightIntent Intent(float t) => imperfect ? Human(t) : Precise(t);

        FlightIntent Precise(float t)
        {
            var e = game.ElephantCentre;
            var target = game.glow ? game.glow.transform.position : e + Vector3.forward * 10;
            var to = target - e;
            var flat = new Vector3(to.x, 0, to.z);
            float bearing = flat.sqrMagnitude > .01f ? Mathf.DeltaAngle(flight.Heading, Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg) : 0;
            float dist = to.magnitude;
            bool flap, glide = false, brake = false; float bank = 0; float? pitch = null;
            if (game.Mode == GameMode.Finished) { flap = false; glide = true; pitch = 0; }
            else if (!flight.Airborne) flap = true;
            else
            {
                bank = Mathf.Clamp(bearing / 30, -1, 1);
                pitch = Mathf.Abs(to.y) < 1.2f ? 0 : Mathf.Clamp(to.y / 5, -1, 1);
                flap = Mathf.Abs(bearing) < 70 || flight.Speed < 4;
                glide = !flap;
                brake = dist < 12 && Mathf.Abs(bearing) > 75 && flight.Speed > 5;
                if (brake) flap = false;
            }
            if (flap) { if (flapStart < 0) flapStart = t; } else flapStart = -1;
            return SimulatedFlightInput.Synth(flap ? t - flapStart : -1, 1.3f, 55, 85, glide, bank, 0, brake, pitch);
        }

        float R() => (float)(rng.NextDouble() * 2 - 1);

        FlightIntent Human(float t)
        {
            var glowAt = game.glow ? game.glow.transform.position : game.ElephantCentre + Vector3.forward * 10;
            seen.Enqueue((t, glowAt));
            while (seen.Count > 1 && t - seen.Peek().t > .4f) seen.Dequeue();
            var target = seen.Peek().p;   // what the player saw 0.4 s ago
            if (t >= nextDecision)
            {
                nextDecision = t + .25f;
                bankErr = Mathf.Clamp(bankErr * .85f + R() * .12f, -.3f, .3f);
                pitchErr = Mathf.Clamp(pitchErr * .85f + R() * .12f, -.3f, .3f);
                var e = game.ElephantCentre; var to = target - e; var flat = new Vector3(to.x, 0, to.z);
                float bearing = flat.sqrMagnitude > .01f ? Mathf.DeltaAngle(flight.Heading, Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg) : 0;
                float b = Mathf.Clamp(bearing / 32, -1, 1) + bankErr;
                bank = Mathf.Abs(b) < .15f ? 0 : Mathf.Round(b * 4) / 4;            // coarse steps, a dead zone
                float p = Mathf.Abs(to.y) < 1.5f ? 0 : Mathf.Clamp(to.y / 5, -1, 1);
                pitch = Mathf.Round((p + pitchErr) * 2) / 2;                         // low / middle / high notes
                glide = Mathf.Abs(bearing) > 75;
            }
            if (game.Mode == GameMode.Finished) return SimulatedFlightInput.Synth(-1, 1.25f, 55, 85, true, 0, 0, false, 0);
            bool flap = !glide || !flight.Airborne || flight.Speed < 4;
            if (flap) { if (flapStart < 0) flapStart = t; } else flapStart = -1;
            return SimulatedFlightInput.Synth(flap ? t - flapStart : -1, 1.25f, 55, 85, !flap, flight.Airborne ? bank : 0, 0, false, flight.Airborne ? pitch : (float?)null);
        }
    }
}
