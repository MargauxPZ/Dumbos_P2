using UnityEngine;
using WhenElephantsFly.Flight;

namespace WhenElephantsFly.Game
{
    /// <summary>
    /// SIMULATED player for tests and demos: it only looks at Glow (never at the hidden objectives) and turns that
    /// into synthetic body and voice input: flap to take off and cruise, tilt toward Glow, hum higher or lower to
    /// match Glow's height, glide through sharp turns, open palms when overshooting a close target.
    /// </summary>
    public class GameAutopilot
    {
        readonly GameDirector game;
        readonly ElephantFlight flight;
        float flapStart = -1;

        public GameAutopilot(GameDirector game, ElephantFlight flight) { this.game = game; this.flight = flight; }

        public FlightIntent Intent(float t)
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
    }
}
