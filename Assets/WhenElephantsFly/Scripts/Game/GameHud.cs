using System.Globalization;
using UnityEngine;
using WhenElephantsFly.Flight;

namespace WhenElephantsFly.Game
{
    /// <summary>
    /// The game interface: level and world (top left), stars collected (top centre), score (top right),
    /// one contextual hint at a time (bottom), a short non-blocking level-complete card, and the finale.
    /// Soft translucent surfaces and restrained motion; the flight card (bottom left) stays as it is.
    /// The coach decides when a hint helps: at first contact with a skill, and when the player struggles.
    /// </summary>
    public class GameHud : MonoBehaviour
    {
        public GameDirector game;
        public ElephantFlight flight;
        public FlightInputHub hub;
        public FlightHud flightHud;
        public bool show = true;

        [Header("Coach")]
        [Tooltip("Seconds on one objective without getting closer before a hint about how to reach it.")]
        public float struggleSeconds = 14;
        public float hintSeconds = 5.5f;

        // Messages for tests and the recorder.
        public string CurrentHint => hintUntil > Time.unscaledTime ? hint : "";
        public string LastHint { get; private set; } = "";

        string hint = ""; float hintUntil, hintShownAt;
        bool offeredReturn;
        Texture2D chevron;
        float bannerAt = -100, finaleAt = -100, bumpAt = -100, recoverAt = -100, collectAt = -100, levelAt = -100;
        string bannerTitle, bannerName, bannerLine, bannerPoints, bannerNext, collectText = "";
        int finaleScore;
        Texture2D panel, star, white, ringIcon;
        GUIStyle small, label, big, number, title, line, panelStyle, scoreStyle;
        // coach state
        float groundTime, bestDistance = float.MaxValue, bestAt;
        bool tookOffOnce, saidGateway, saidFollow;
        GameCollectible coachedSpot;

        // ---------------- messages from the game ----------------

        public void Toast(string text, float seconds)
        {
            if (flightHud) flightHud.Toast(text, seconds);
            else Hint(text, seconds);
        }

        public void LevelStarted(int index, GameLevel level)
        {
            levelAt = Time.unscaledTime;
            saidGateway = false; coachedSpot = null; bestDistance = float.MaxValue; bestAt = Time.time;
            if (index > 0) Hint(level.objective, 5);
        }

        public void Collected(GameCollectible c, bool special)
        {
            collectAt = Time.unscaledTime;
            collectText = c.bonus ? $"+{game.levels.bonusPoints} bonus" : c.IsGate ? $"+{game.levels.requiredPoints}   gate!" : special ? $"+{game.levels.requiredPoints}   through!" : $"+{game.levels.requiredPoints}";
            bestDistance = float.MaxValue; bestAt = Time.time;
        }

        public void LevelComplete(int index, GameLevel level, int got, int total, int points, int bonusPoints, string next)
        {
            bannerAt = Time.unscaledTime;
            bannerTitle = "LEVEL COMPLETE";
            bannerName = level.name;
            bannerLine = game.GatesTotal > 0 ? $"{game.StarsCollected}/{game.StarsTotal} stars   //   {game.GatesCompleted}/{game.GatesTotal} gates" : $"{got}/{total} discoveries collected";
            bannerPoints = $"+{points} points" + (bonusPoints > 0 ? $"   +{bonusPoints} bonus" : "");
            bannerNext = next != null ? "Next destination: " + next : "";
        }

        public void Finale(int score) { finaleAt = Time.unscaledTime; finaleScore = score; }
        public void Bump() { bumpAt = Time.unscaledTime; }
        public void Recovered(string why)
        {
            recoverAt = Time.unscaledTime;
            Hint(why == "outside" ? "Back inside the dream: follow the light." : "Back to your last circle: follow the light.", 4);
        }

        void Hint(string text, float seconds)
        {
            if (string.IsNullOrEmpty(text)) return;
            hint = text; LastHint = text; hintShownAt = Time.unscaledTime; hintUntil = Time.unscaledTime + seconds;
        }

        // ---------------- coach ----------------

        bool Keys => hub && hub.BodySource == "keyboard";
        string Say(string body, string keys) => Keys ? keys : body;

        void Update() => Coach(Time.deltaTime);

        /// <summary>Decides whether a hint would help right now (public so tests can drive it).</summary>
        public void Coach(float dt)
        {
            if (!game || !flight || game.Level == null) return;
            if (flightHud && flightHud.TutorialActive) return;
            bool busy = Time.unscaledTime < hintUntil;
            if (game.Mode == GameMode.ToGateway)
            {
                if (!saidGateway && !busy && Time.unscaledTime - bannerAt > 4)
                { saidGateway = true; Hint("Follow Glow to the next world.", 5); }
                return;
            }
            if (game.Mode != GameMode.Playing) return;
            var target = game.Objective;
            if (!target.HasValue) return;
            var e = game.ElephantCentre;
            var to = target.Value - e;
            float dist = to.magnitude;

            groundTime = flight.Airborne ? 0 : groundTime + dt;
            if (flight.Airborne && !tookOffOnce) { tookOffOnce = true; if (!saidFollow) { saidFollow = true; Hint("Follow the light.", 4); } return; }
            if (!flight.Airborne && to.y > 3.5f && groundTime > 3 && !busy)
            { Hint(Say("Flap your arms to take off.", "Hold Space to flap and take off."), 5); return; }

            // The objective's own hint, once, when it becomes the target.
            var spot = game.NextRequired;
            if (spot && spot != coachedSpot)
            {
                coachedSpot = spot;
                bestDistance = dist; bestAt = Time.time;
                if (!string.IsNullOrEmpty(spot.spot.hint) && flight.Airborne) { Hint(Adapt(spot.spot.hint), hintSeconds); return; }
            }
            if (dist < bestDistance - 4) { bestDistance = dist; bestAt = Time.time; }
            // Astray for a while (missed or lost): offer the way back, once per episode.
            if (game.Missed || game.Lost)
            {
                if (!offeredReturn && game.AstraySeconds > 7 && !busy)
                {
                    offeredReturn = true;
                    Hint(Say("Follow Glow round, or hover with both palms up for 3 s to return to the last circle.",
                             "Follow Glow round, or hold B for 3 s (or F7) to return to the last circle."), 6.5f);
                }
                return;
            }
            offeredReturn = false;
            if (busy || !flight.Airborne) return;
            // Struggling: not getting closer for a while. Say what to do about where the star is.
            if (Time.time - bestAt < struggleSeconds) return;
            bestAt = Time.time;   // at most one hint per struggle period
            var fwd = Quaternion.Euler(0, flight.Heading, 0) * Vector3.forward;
            var flat = new Vector3(to.x, 0, to.z);
            float bearing = Vector3.SignedAngle(fwd, flat, Vector3.up);
            if (to.y > 5 && flight.VerticalSpeed < .5f) Hint(Say("Hum a higher note to reach the next circle.", "Press ↑ (hum high) to climb to the next circle."), hintSeconds);
            else if (to.y < -5 && flight.VerticalSpeed > -.5f) Hint(Say("Hum a lower note to descend.", "Press ↓ (hum low) to descend."), hintSeconds);
            else if (Mathf.Abs(bearing) > 40)
                Hint(bearing < 0 ? Say("Lower your left shoulder to turn left.", "Press A to turn left.")
                                 : Say("Lower your right shoulder to turn right.", "Press D to turn right."), hintSeconds);
            else if (dist < 25 && flight.Speed > 9) Hint(Say("Show both palms in front of you to slow down.", "Hold B to slow down."), hintSeconds);
            else Hint("Follow the light.", hintSeconds);
        }

        /// <summary>Level hints are written for the body; with the keyboard, name the key instead.</summary>
        string Adapt(string text)
        {
            if (!Keys) return text;
            if (text.Contains("glide")) return "Hold G to glide.";
            if (text.Contains("higher")) return "Press ↑ (hum high) to climb.";
            if (text.Contains("lower note")) return "Press ↓ (hum low) to descend.";
            if (text.Contains("palms")) return "Hold B to slow down.";
            if (text.Contains("shoulder") || text.Contains("Tilt")) return "Press A or D to turn.";
            if (text.Contains("Flap")) return "Hold Space to flap.";
            return text;
        }

        // ---------------- drawing ----------------

        void Styles()
        {
            if (panel) return;
            panel = Rounded(64, 18, new Color(1f, 1f, 1f, .66f));
            white = Texture2D.whiteTexture;
            star = StarTexture(64);
            ringIcon = RingTexture(64);
            var ink = new Color(.08f, .12f, .26f);   // deep ink blue: legible on every level, not lilac
            small = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, normal = { textColor = new Color(.30f, .38f, .55f) } };
            label = new GUIStyle(GUI.skin.label) { fontSize = 19, normal = { textColor = ink } };
            number = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = ink } };
            line = new GUIStyle(GUI.skin.label) { fontSize = 19, alignment = TextAnchor.MiddleCenter, wordWrap = true, normal = { textColor = ink } };
            title = new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = ink } };
            big = new GUIStyle(title) { fontSize = 54 };
            scoreStyle = new GUIStyle(number) { alignment = TextAnchor.MiddleRight };
            panelStyle = new GUIStyle { normal = { background = panel }, border = new RectOffset(20, 20, 20, 20) };
        }

        void OnGUI()
        {
            if (!show || !game || game.Level == null) return;
            Styles();
            float w = Screen.width, h = Screen.height, now = Time.unscaledTime;
            var level = game.Level;
            var accent = level.accent;
            float s = Mathf.Clamp(h / 1080f, .75f, 1.6f);
            var m = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1));
            w /= s; h /= s;

            // Top left: level and world (gentle slide-in on a new level).
            float slide = Mathf.SmoothStep(0, 1, Mathf.Clamp01((now - levelAt) / .6f));
            var tl = new Rect(22 - (1 - slide) * 40, 20, 320, 64);
            Panel(tl, .95f * slide);
            GUI.color = new Color(accent.r, accent.g, accent.b, slide);
            GUI.DrawTexture(new Rect(tl.x + 14, tl.y + 14, 4, 36), white);
            GUI.color = new Color(1, 1, 1, slide);
            GUI.Label(new Rect(tl.x + 28, tl.y + 9, 290, 18), $"LEVEL {game.LevelIndex + 1:00}", small);
            GUI.Label(new Rect(tl.x + 28, tl.y + 27, 290, 28), level.name, label);

            // Top centre: required collected / total.
            if (game.Mode == GameMode.Playing || now - collectAt < 2)
            {
                float pop = 1 + Mathf.Max(0, 1 - (now - collectAt) / .45f) * .25f;
                bool gates = game.GatesTotal > 0;
                bool circlesOnly = gates && game.StarsTotal == game.GatesTotal;   // every star sits in a circle: one counter
                if (circlesOnly) gates = false;
                float pw = gates ? 300 : 164;
                var tc = new Rect(w / 2 - pw / 2, 18, pw, 50);
                Panel(tc, 1);
                GUI.color = circlesOnly ? accent : new Color(1, .82f, .3f);
                float st = 30 * pop;
                GUI.DrawTexture(new Rect(tc.x + 22 - (st - 30) / 2, tc.y + 10 - (st - 30) / 2, st, st), circlesOnly ? ringIcon : star);
                GUI.color = Color.white;
                GUI.Label(new Rect(tc.x + 50, tc.y, 100, tc.height), $"{game.StarsCollected} / {game.StarsTotal}", number);
                if (gates)
                {
                    GUI.color = accent;
                    GUI.DrawTexture(new Rect(tc.x + 162, tc.y + 10, 30, 30), ringIcon);
                    GUI.color = Color.white;
                    GUI.Label(new Rect(tc.x + 190, tc.y, 100, tc.height), $"{game.GatesCompleted} / {game.GatesTotal}", number);
                }
                if (now - collectAt < 1.6f)
                {
                    float k = (now - collectAt) / 1.6f;
                    GUI.color = new Color(1, 1, 1, 1 - k * k);
                    GUI.Label(new Rect(tc.x - 40, tc.yMax + 4 - k * 10, tc.width + 80, 28), collectText, line);
                    GUI.color = Color.white;
                }
            }

            // Top right: total score.
            var tr = new Rect(w - 22 - 190, 20, 190, 64);
            Panel(tr, .95f);
            GUI.Label(new Rect(tr.x + 18, tr.y + 9, 160, 18), "SCORE", small);
            GUI.Label(new Rect(tr.x + 10, tr.y + 22, tr.width - 26, 36), game.Score.ToString("#,0", CultureInfo.InvariantCulture), scoreStyle);

            // Bottom: one contextual hint (above the flight card's height, centred).
            if (now < hintUntil && !(flightHud && flightHud.TutorialActive))
            {
                float a = Mathf.Clamp01((now - hintShownAt) / .35f) * Mathf.Clamp01((hintUntil - now) / .6f);
                var size = line.CalcSize(new GUIContent(hint));
                float hw = Mathf.Min(size.x + 56, w * .7f);
                var hr = new Rect(w / 2 - hw / 2, h - 132, hw, 46);
                Panel(hr, a);
                GUI.color = new Color(1, 1, 1, a);
                GUI.Label(hr, hint, line);
                GUI.color = Color.white;
            }

            // Level complete: brief, centred high, never blocking.
            float bt = now - bannerAt;
            if (bt < 5.5f && game.Mode != GameMode.Finished)
            {
                float a = Mathf.Clamp01(bt / .4f) * Mathf.Clamp01((5.5f - bt) / .8f);
                var br = new Rect(w / 2 - 230, h * .2f, 460, 178);
                Panel(br, a);
                GUI.color = new Color(1, 1, 1, a);
                GUI.Label(new Rect(br.x, br.y + 12, br.width, 36), bannerTitle, title);
                GUI.Label(new Rect(br.x, br.y + 50, br.width, 28), bannerName, line);
                GUI.Label(new Rect(br.x, br.y + 80, br.width, 26), bannerLine, line);
                GUI.Label(new Rect(br.x, br.y + 106, br.width, 30), bannerPoints, number);
                if (!string.IsNullOrEmpty(bannerNext)) GUI.Label(new Rect(br.x, br.y + 140, br.width, 26), bannerNext, line);
                GUI.color = Color.white;
            }

            // Finale.
            if (game.Mode == GameMode.Finished)
            {
                float ft = now - finaleAt;
                float a = Mathf.Clamp01((ft - 1.5f) / 2f);
                if (a > 0)
                {
                    var fr = new Rect(w / 2 - 330, h * .17f, 660, 270);
                    Panel(fr, a * .9f);
                    GUI.color = new Color(1, 1, 1, a);
                    GUI.Label(new Rect(fr.x, fr.y + 18, fr.width, 70), "WHEN ELEPHANTS FLY", big);
                    GUI.Label(new Rect(fr.x, fr.y + 92, fr.width, 30), "You made the impossible possible.", line);
                    GUI.Label(new Rect(fr.x, fr.y + 130, fr.width, 28), $"{game.Progress.unlocked}/{game.LevelCount} worlds completed", line);
                    GUI.Label(new Rect(fr.x, fr.y + 162, fr.width, 40), $"Total score  {finaleScore.ToString("#,0", CultureInfo.InvariantCulture)}", number);
                    GUI.Label(new Rect(fr.x, fr.y + 214, fr.width, 28), "R  start again     //     1–6  revisit a world", line);
                    GUI.color = Color.white;
                }
            }

            GUI.matrix = m;
            w = Screen.width; h = Screen.height;
            NextCircleArrow(accent);
            // Bump: a gentle pink flash at the edges. Recovery: a soft white fade.
            float bump = Mathf.Clamp01(1 - (now - bumpAt) / .45f);
            if (bump > 0) { GUI.color = new Color(1, .55f, .25f, bump * .16f); GUI.DrawTexture(new Rect(0, 0, w, h), white); }
            float rec = Mathf.Clamp01(1 - (now - recoverAt) / .9f);
            if (rec > 0) { GUI.color = new Color(1, .98f, 1, rec * .85f); GUI.DrawTexture(new Rect(0, 0, w, h), white); }
            GUI.color = Color.white;
        }

        /// <summary>The next circle (or gateway) is off screen: a small ring and arrow at the edge, pointing to it.</summary>
        void NextCircleArrow(Color accent)
        {
            var cam = Camera.main;
            var target = game.Objective;
            if (!cam || !target.HasValue || game.Mode == GameMode.Finished) return;
            var vp = cam.WorldToViewportPoint(target.Value);
            if (vp.z > 0 && vp.x > .03f && vp.x < .97f && vp.y > .05f && vp.y < .95f) return;
            if (!chevron) chevron = DreamGuide.MakeChevron();
            var rect = cam.pixelRect;
            var dir = new Vector2(vp.x - .5f, vp.y - .5f);
            if (vp.z < 0) dir = -dir;
            if (dir.sqrMagnitude < 1e-4f) dir = Vector2.down;
            dir.Normalize();
            float x = rect.x + rect.width * (.5f + dir.x * .4f), y = Screen.height - (rect.y + rect.height * (.5f + dir.y * .38f));
            float size = Mathf.Max(30, Screen.height / 22f);
            float pulse = 1 + Mathf.Sin(Time.unscaledTime * 4) * .08f;
            GUI.color = new Color(accent.r, accent.g, accent.b, .95f);
            GUI.DrawTexture(new Rect(x - size * .6f * pulse, y - size * .6f * pulse, size * 1.2f * pulse, size * 1.2f * pulse), ringIcon);
            var mm = GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(-dir.y, dir.x) * Mathf.Rad2Deg, new Vector2(x, y));
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(x + size * .55f, y - size * .4f, size * .8f, size * .8f), chevron);
            GUI.matrix = mm;
            GUI.color = Color.white;
        }

        void Panel(Rect r, float alpha)
        {
            if (alpha <= 0) return;
            GUI.color = new Color(1, 1, 1, alpha);
            if (Event.current.type == EventType.Repaint) panelStyle.Draw(r, false, false, false, false);
            GUI.color = Color.white;
        }

        static Texture2D Rounded(int n, int radius, Color c)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = Mathf.Max(radius - x - .5f, x + .5f - (n - radius), 0), dy = Mathf.Max(radius - y - .5f, y + .5f - (n - radius), 0);
                    float a = Mathf.Clamp01(radius - Mathf.Sqrt(dx * dx + dy * dy) + .5f);
                    t.SetPixel(x, y, new Color(c.r, c.g, c.b, c.a * a));
                }
            t.Apply();
            return t;
        }

        static Texture2D RingTexture(int n)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = new Vector2(x / (n - 1f) * 2 - 1, y / (n - 1f) * 2 - 1).magnitude;
                    float a = Mathf.Clamp01((.16f - Mathf.Abs(d - .72f)) / .06f);
                    t.SetPixel(x, y, new Color(1, 1, 1, a));
                }
            t.Apply();
            return t;
        }

        static Texture2D StarTexture(int n)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = Mathf.Abs(x / (n - 1f) * 2 - 1), v = Mathf.Abs(y / (n - 1f) * 2 - 1);
                    // Four-pointed star: a concave diamond (astroid-like), soft edge.
                    float d = Mathf.Pow(u, .55f) + Mathf.Pow(v, .55f);
                    float a = Mathf.Clamp01((1.02f - d) / .08f);
                    t.SetPixel(x, y, new Color(1, 1, 1, a));
                }
            t.Apply();
            return t;
        }
    }
}
