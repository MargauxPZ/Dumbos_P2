using DigiPhant;
using UnityEngine;

namespace WhenElephantsFly
{
    /// <summary>
    /// The end of the circuit. A golden glass ring with a column of warm light stands over the last metres of
    /// the route, visible from far away. When the elephant passes through it, the guide bubble flies into
    /// the ring and bursts into light, a resolving chime plays and a short title shows the journey time.
    /// R (or waiting) returns the elephant to the start for the next performer.
    /// </summary>
    public class DreamFinale : MonoBehaviour
    {
        public DreamRoute route;
        public DigiPhantLocomotion locomotion;
        public DreamGuide guide;
        public Transform beam;
        public ParticleSystem burst;
        public AudioSource voice;
        public AudioClip chime;
        [Tooltip("Arrival is counted within this distance of the ring.")]
        public float triggerRadius = 8;
        [Tooltip("Seconds after arrival before the elephant returns to the start (0 = only with R).")]
        public float restartAfter = 25;
        public string title = "You reached the end of the dream";
        public string subtitle = "for now: the Paris street, the ocean and the sugar mountain are on their way";

        bool finished;
        float finishedAt, journeyStart = -1, journeyTime;
        GUIStyle titleStyle, subStyle;

        Transform Elephant => locomotion ? locomotion.travelRoot : null;

        void Update()
        {
            var cam = Camera.main;
            if (beam && cam)
            {
                // Cylindrical billboard: the light column always faces the camera, but stays upright.
                var to = cam.transform.position - beam.position; to.y = 0;
                if (to.sqrMagnitude > .01f) beam.rotation = Quaternion.LookRotation(-to, Vector3.up);
            }
            var elephant = Elephant;
            if (!elephant) return;
            // The game has its own levels and finale: the walking circuit's ending stays decoration.
            if (Game.GameDirector.Active && Game.GameDirector.Active.isActiveAndEnabled) return;
            if (journeyStart < 0 && locomotion.CurrentSpeed != 0) journeyStart = Time.time;
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (finished)
            {
                if ((kb != null && kb.rKey.wasPressedThisFrame) || (restartAfter > 0 && Time.time - finishedAt > restartAfter)) Restart();
                return;
            }
            var flat = elephant.position - transform.position; flat.y = 0;
            bool nearEnd = !route || route.NearestAlong(elephant.position, route.Length, 30) > route.Length - 30;
            if (flat.magnitude < triggerRadius && nearEnd) Finish();
        }

        void Finish()
        {
            finished = true;
            finishedAt = Time.time;
            Debug.Log("DREAM_FINALE arrived at the end of the circuit");
            journeyTime = journeyStart >= 0 ? Time.time - journeyStart : 0;
            if (burst) burst.Play();
            if (voice && chime) voice.PlayOneShot(chime);
            if (guide) guide.FlyInto(transform.position + Vector3.up * 5);
        }

        public void Restart()
        {
            finished = false;
            journeyStart = -1;
            Debug.Log("DREAM_FINALE restart: elephant back at the start");
            if (locomotion) locomotion.ResetPosition();
            if (guide) guide.ShowAgain();
        }

        void OnGUI()
        {
            if (!finished) return;
            float t = Time.time - finishedAt;
            float alpha = Mathf.Clamp01((t - 1.2f) / 1.5f);
            if (alpha <= 0) return;
            if (titleStyle == null)
            {
                titleStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, wordWrap = true };
                subStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = true };
            }
            titleStyle.fontSize = Mathf.Max(24, Screen.height / 18);
            subStyle.fontSize = Mathf.Max(15, Screen.height / 42);
            string time = journeyTime > 0 ? $"Journey {Mathf.FloorToInt(journeyTime / 60)}:{Mathf.FloorToInt(journeyTime % 60):00}   //   " : "";
            string restart = restartAfter > 0 ? $"R to start again (or wait {Mathf.CeilToInt(Mathf.Max(0, restartAfter - t))} s)" : "R to start again";
            var titleRect = new Rect(Screen.width * .1f, Screen.height * .28f, Screen.width * .8f, Screen.height * .14f);
            var subRect = new Rect(Screen.width * .1f, Screen.height * .41f, Screen.width * .8f, Screen.height * .1f);
            Shadowed(titleRect, title, titleStyle, alpha);
            Shadowed(subRect, subtitle + "\n" + time + restart, subStyle, alpha * .95f);
        }

        static void Shadowed(Rect r, string text, GUIStyle style, float alpha)
        {
            GUI.color = new Color(.05f, .02f, .2f, .45f * alpha);
            GUI.Label(new Rect(r.x + 2, r.y + 3, r.width, r.height), text, style);
            GUI.color = new Color(1, .97f, .9f, alpha);
            GUI.Label(r, text, style);
            GUI.color = Color.white;
        }
    }
}
