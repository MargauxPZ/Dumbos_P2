using System;
using DigiPhant;
using UnityEngine;

namespace WhenElephantsFly.Flight
{
    /// <summary>
    /// Flight for the dream elephant: a state machine (Grounded → Preparing → TakingOff → Flying / Gliding /
    /// Hovering → Landing → Grounded) with smoothed, inertial motion, driven by a <see cref="FlightIntent"/>.
    ///
    /// Control channels stay separate: arms → ears and propulsion, shoulder tilt → turning, torso lean → speed,
    /// open palms → braking, voice pitch → vertical movement. Priorities (highest first): collision recovery and
    /// ground contact, confirmed brake, confident voice, steering, arm propulsion; when inputs are missing the
    /// elephant settles into a gentle, level-ish glide (never a sudden drop).
    ///
    /// On the ground DigiPhant locomotion still walks the elephant (thumb gestures); this component only keeps
    /// its feet on the terrain. In the air it owns the travel root (position and heading) and the body pose.
    /// Runs after DigiPhant's LateUpdate (which evaluates the gait animation) and before the ears and camera.
    /// Every step is deterministic given (dt, intent), so tests can drive it in edit mode via <see cref="Step"/>.
    /// </summary>
    [DefaultExecutionOrder(400)]
    public class ElephantFlight : MonoBehaviour
    {
        [Header("Links (set by the builder)")]
        public DigiPhantLocomotion locomotion;
        public Transform travel;
        [Tooltip("The animated model's motion root: banked, pitched and bounced for flight.")]
        public Transform body;
        public EarWings ears;
        public DreamCameraRig cameraRig;
        public FlightTerrain terrain;
        public FlightInputHub input;
        [Tooltip("Legs: upper bone, lower bone, foot (front left, front right, hind left, hind right).")]
        public Transform[] legUpper = new Transform[4], legLower = new Transform[4], legFoot = new Transform[4];
        public Transform[] trunk = new Transform[0], tail = new Transform[0];

        [Header("Take-off")]
        [Tooltip("Off while the tutorial teaches flapping, so practice strokes do not launch the elephant.")]
        public bool allowTakeoff = true;
        [Tooltip("Complete flap cycles needed before the feet can leave the ground.")]
        [Min(1)] public int flapCyclesToTakeOff = 1;
        [Tooltip("Take-off effort gained per second of full flapping (1 = ready).")]
        [Min(.05f)] public float takeoffChargeRate = 3;
        [Min(0)] public float takeoffChargeDecay = .35f;
        [Tooltip("Flap level that counts as 'starting to flap' on the ground.")]
        [Range(0, 1)] public float prepareThreshold = .15f;
        [Min(1)] public float takeoffHeight = 3;
        [Min(.5f)] public float takeoffClimb = 6;

        [Header("Speed")]
        [Min(0)] public float minFlapSpeed = 4;
        [Min(1)] public float cruiseSpeed = 10;
        [Min(1)] public float maxSpeed = 18;
        [Tooltip("Forward lean multiplies the target speed by (1 + gain × lean).")]
        [Range(0, 1.5f)] public float leanSpeedGain = .6f;
        [Min(.1f)] public float acceleration = 3.5f;
        [Min(.1f)] public float deceleration = 2.5f;
        [Tooltip("Speed lost per second while gliding (momentum is mostly kept).")]
        [Min(0)] public float glideDrag = .12f;
        [Tooltip("Speed lost per second when neither flapping nor gliding.")]
        [Min(0)] public float coastDrag = .6f;
        [Min(.1f)] public float brakeDeceleration = 5;

        [Header("Vertical (forces)")]
        [Tooltip("Downward pull, m/s² (lighter than Earth's so a dream elephant floats a little).")]
        [Min(0)] public float gravity = 7;
        [Tooltip("Share of gravity carried by spread ears at cruise speed (lift grows with airspeed squared).")]
        [Range(0, 1.2f)] public float glideLift = .7f;
        [Tooltip("Share of gravity carried at cruise speed with the arms resting (ears half spread).")]
        [Range(0, 1.2f)] public float restLift = .45f;
        [Tooltip("Air resistance on vertical motion with the ears spread, per second (sets the steady sink rate).")]
        [Min(.05f)] public float earDrag = 1.1f;
        [Tooltip("Air resistance on vertical motion with the arms resting, per second.")]
        [Min(.05f)] public float restDrag = .7f;
        [Tooltip("How much height lost turns into airspeed (and climbing without flapping costs airspeed).")]
        [Range(0, 1)] public float diveExchange = .2f;
        [Tooltip("Lift swing with each stroke: more on the downstroke, less on the upstroke (0 = smooth).")]
        [Range(0, 1)] public float strokeLift = .6f;
        [Tooltip("Upward push of a full high note, m/s².")]
        [Min(.1f)] public float climbThrust = 7;
        [Tooltip("Downward push of a full low note, m/s².")]
        [Min(.1f)] public float diveThrust = 5;
        [Tooltip("Strongest upward push from the cushion of air above the floor, m/s².")]
        [Min(.1f)] public float groundEffect = 10;
        [Tooltip("Descent speed at the start of a landing approach, m/s.")]
        [Min(.1f)] public float descendSpeed = 4;
        [Tooltip("Limits how fast the vertical speed can change during take-off and landing (m/s²).")]
        [Min(.1f)] public float verticalAcceleration = 3.5f;
        [Tooltip("Without a deliberate low note the elephant levels off this far above the floor (forgiving).")]
        [Min(0)] public float cruiseClearance = 3.5f;
        [Tooltip("Lowest hover height over water or other non-landable floor.")]
        [Min(.5f)] public float waterClearance = 2.2f;

        [Header("Turning")]
        [Range(5, 120)] public float maxTurnRate = 50;
        [Range(5, 120)] public float hoverTurnRate = 32;
        [Range(0, 60)] public float maxBankAngle = 26;
        [Min(.01f)] public float bankSmoothTime = .35f;

        [Header("Landing")]
        [Tooltip("A low note below this (−1..0) asks to land when close to the floor.")]
        [Range(-1, 0)] public float landingPitch = -.3f;
        [Min(.5f)] public float landingHeight = 4;
        [Min(.1f)] public float touchdownSpeed = 1;
        [Tooltip("Horizontal speed decay during the final approach, per second.")]
        [Min(0)] public float landingBraking = 1.1f;

        [Header("Collisions")]
        [Min(.2f)] public float bodyRadius = 1.6f;
        [Tooltip("Height of the body sphere above the feet.")]
        public float bodyCentre = 2.2f;
        [Tooltip("Speed kept after hitting something (0..1). Low values are forgiving: a soft bump, not a crash.")]
        [Range(0, 1)] public float bumpKeep = .45f;
        [Min(0)] public float recoverySeconds = .8f;
        public LayerMask obstacleLayers = ~0;

        [Header("Body motion")]
        [Tooltip("Body pitch per m/s of vertical speed (nose up when climbing), degrees.")]
        [Range(0, 6)] public float climbPitch = 2.2f;
        [Range(0, 20)] public float leanPitch = 7;
        [Tooltip("Body bounce per degree/second of ear downstroke.")]
        [Range(0, .01f)] public float flapBounce = .0035f;
        [Tooltip("Pivot of the body's rotation above the feet.")]
        public float bodyPivotHeight = 2.2f;
        [Range(0, 60)] public float legDangle = 1;
        [Range(0, 40)] public float trunkSway = 9;

        public FlightState State { get; private set; } = FlightState.Grounded;
        public float Speed { get; private set; }
        public float VerticalSpeed { get; private set; }
        public float Heading { get; private set; }
        public float Floor { get; private set; }
        public bool FloorLandable { get; private set; }
        public float Altitude => position.y - Floor;
        public float TakeoffCharge { get; private set; }
        public float Bank { get; private set; }
        public float StateTime { get; private set; }
        public bool Airborne => State != FlightState.Grounded && State != FlightState.Preparing;
        public int Takeoffs { get; private set; }
        public int Landings { get; private set; }
        public int Collisions { get; private set; }
        public FlightIntent LastIntent { get; private set; } = FlightIntent.Idle;
        /// <summary>(kind, detail): "state", "takeoff", "landed", "collision", "boundary", "water".</summary>
        public event Action<string, string> Event;

        Vector3 position;
        int lastFlapBeats;
        float bankVelocity, deploy, airWeight, bob, pitch, roll, recovery, lastVy, lastArmElevation = 90;
        Vector3 bodyRestPosition; Quaternion bodyRestRotation; bool haveRest;
        Func<Vector2?> innerMovement, wrapper;
        bool warnedWater, onProp;
        float time;
        DreamWorldBounds bounds;

        void OnEnable()
        {
            if (!travel && locomotion) travel = locomotion.travelRoot;
            if (travel) { position = travel.position; Heading = travel.eulerAngles.y; }
            bounds = DreamWorldBounds.Active ? DreamWorldBounds.Active : FindAnyObjectByType<DreamWorldBounds>();
            // Landing far from the start must not make walking snap back: walking is limited by the flight area.
            if (locomotion && bounds) locomotion.stageRadius = bounds.flightRadius;
            CaptureRest();
        }

        void CaptureRest()
        {
            if (!body || haveRest) return;
            bodyRestPosition = body.localPosition; bodyRestRotation = body.localRotation; haveRest = true;
        }

        void Update()
        {
            // Airborne, the walking gait must stand still: wrap whatever drives locomotion (thumbs, poses).
            if (!locomotion) return;
            if (wrapper == null) wrapper = () => Airborne || State == FlightState.Preparing ? new Vector2(0, 0) : innerMovement?.Invoke();
            if (locomotion.externalMovement != wrapper) { innerMovement = locomotion.externalMovement; locomotion.externalMovement = wrapper; }
        }

        void LateUpdate()
        {
            if (!Application.isPlaying) return;
            Step(Time.deltaTime, input ? input.Current : FlightIntent.Idle);
        }

        /// <summary>Advance the flight by dt seconds with this frame's intent, and pose the elephant.</summary>
        public void Step(float dt, FlightIntent intent)
        {
            if (!travel) return;
            CaptureRest();
            if (!bounds) bounds = DreamWorldBounds.Active ? DreamWorldBounds.Active : FindAnyObjectByType<DreamWorldBounds>();
            dt = Mathf.Clamp(dt, 0, .05f);
            time += dt;
            StateTime += dt;
            // Missing tracking while airborne: hold the ears out in a calm glide rather than letting them hang.
            if (!intent.tracking && Airborne)
            {
                intent.left = intent.right = new ArmPose { elevation = 90, elbow = 5, wrist = 0 };
                if (intent.flap < .05f) intent.glide = Mathf.Max(intent.glide, 1);
            }
            LastIntent = intent;

            if (!Airborne)
            {
                // Walking belongs to DigiPhant locomotion: follow it across, but keep our own height (locomotion pins
                // the travel root to its start height, which would drop an elephant that landed on a platform).
                position = new Vector3(travel.position.x, position.y, travel.position.z);
                Heading = travel.eulerAngles.y;
                Speed = 0;
            }
            // On the ground, props only count if the elephant landed on one (walking never climbs onto props).
            Floor = Airborne || onProp ? FloorAt(position, out bool landable) : TerrainFloor(position, out landable);
            FloorLandable = landable;
            if (!Airborne && onProp && Floor <= TerrainFloor(position, out _) + .05f) onProp = false;

            switch (State)
            {
                case FlightState.Grounded:
                case FlightState.Preparing: Ground(dt, intent); break;
                case FlightState.TakingOff: TakeOff(dt, intent); break;
                case FlightState.Landing: Land(dt, intent); break;
                default: Fly(dt, intent); break;
            }
            ApplyPose(dt, intent);
        }

        // ---------------- states ----------------

        void Ground(float dt, FlightIntent intent)
        {
            // Follow the floor; step down softly (e.g. walking off a hill top), never pop up through it.
            position.y = position.y > Floor ? Mathf.MoveTowards(position.y, Floor, 4 * dt) : Floor;
            VerticalSpeed = 0;
            bool flapping = intent.flap >= prepareThreshold;
            if (flapping)
            {
                float effort = intent.flap * Mathf.Lerp(.7f, 1.2f, Mathf.InverseLerp(.4f, 1.6f, intent.flapRate));
                TakeoffCharge = Mathf.Min(1, TakeoffCharge + effort * takeoffChargeRate * dt);
                if (State == FlightState.Grounded) SetState(FlightState.Preparing);
            }
            else
            {
                TakeoffCharge = Mathf.Max(0, TakeoffCharge - takeoffChargeDecay * dt);
                if (State == FlightState.Preparing && TakeoffCharge <= 0) SetState(FlightState.Grounded);
            }
            // A single raised-arm pose never takes off: it needs a full stroke; then the launch is immediate.
            if (State == FlightState.Preparing && TakeoffCharge >= 1 && intent.flapCycles >= flapCyclesToTakeOff && !intent.brake && allowTakeoff)
            {
                if (locomotion) locomotion.StopMotion();
                Speed = Mathf.Max(Speed, minFlapSpeed);
                VerticalSpeed = takeoffClimb;
                Takeoffs++;
                SetState(FlightState.TakingOff);
                Event?.Invoke("takeoff", $"{position.x:F1},{position.y:F1},{position.z:F1}");
            }
        }

        void TakeOff(float dt, FlightIntent intent)
        {
            VerticalSpeed = Mathf.MoveTowards(VerticalSpeed, takeoffClimb, verticalAcceleration * dt);
            float target = Mathf.Lerp(minFlapSpeed, cruiseSpeed, intent.flap) * .7f;
            Speed = Mathf.MoveTowards(Speed, target, acceleration * dt);
            Steer(dt, intent);
            Move(dt);
            if (Altitude >= takeoffHeight) SetState(FlightState.Flying);
        }

        void Fly(float dt, FlightIntent intent)
        {
            // ---- which airborne state ----
            FlightState next;
            if (intent.brake) next = Speed < .6f ? FlightState.Hovering : State == FlightState.Hovering ? FlightState.Hovering : FlightState.Flying;
            else if (intent.glide > .5f && intent.flap < .25f) next = FlightState.Gliding;
            // Steering by tilting moves the arms, which can briefly break glide detection: stay gliding while the arms are still out.
            else if (State == FlightState.Gliding && intent.flap < .25f && Mathf.Min(intent.left.elevation, intent.right.elevation) > 50) next = FlightState.Gliding;
            else next = FlightState.Flying;
            if (State == FlightState.Hovering && intent.brake) next = FlightState.Hovering;
            if (next != State) SetState(next);

            // ---- horizontal (brake overrides propulsion) ----
            float flapPower = intent.flap * Mathf.Lerp(.65f, 1, Mathf.InverseLerp(.3f, 1.5f, intent.flapRate));
            if (intent.brake)
                Speed = Mathf.MoveTowards(Speed, 0, brakeDeceleration * dt);
            else if (intent.flap > .1f)
            {
                float target = Mathf.Lerp(minFlapSpeed, cruiseSpeed, flapPower) * (1 + leanSpeedGain * intent.lean);
                Speed = Mathf.MoveTowards(Speed, Mathf.Clamp(target, 0, maxSpeed), (target > Speed ? acceleration : deceleration) * dt);
            }
            else if (State == FlightState.Gliding)
            {
                Speed = Mathf.Max(0, Speed - glideDrag * dt + intent.lean * (intent.lean > 0 ? .8f : 1.6f) * dt);
            }
            else Speed = Mathf.Max(0, Speed - (coastDrag - intent.lean * .4f) * dt);
            Speed = Mathf.Clamp(Speed, 0, maxSpeed);

            // ---- vertical: gravity against lift. Ears lift with airspeed², flapping makes up the shortfall,
            // vertical air drag sets a steady sink, and the voice pushes up or down on top. ----
            bool spread = State == FlightState.Gliding || intent.flap > .1f;
            float armElevation = (intent.left.elevation + intent.right.elevation) * .5f;
            float elevationRate = dt > 0 ? (armElevation - lastArmElevation) / dt : 0;
            lastArmElevation = armElevation;
            float lift;
            if (State == FlightState.Hovering || intent.brake) lift = gravity;          // palms out: the ears beat to hold a hover
            else
            {
                float air = Mathf.Pow(Mathf.Min(Speed / cruiseSpeed, 1.3f), 2);
                lift = gravity * (spread ? glideLift : restLift) * air;
                if (intent.flap > .1f)
                {
                    // Full effort holds altitude; weaker strokes slowly sink. While singing, flapping always holds
                    // altitude so the pitch alone sets climb / dive, in proportion (no step at the dead-zone edge).
                    float flapLift = Mathf.Max(0, gravity - lift) * (intent.voice ? 1 : Mathf.Clamp01(flapPower));
                    flapLift *= 1 + strokeLift * Mathf.Clamp(-elevationRate / 400, -1, 1);   // lift on the downstroke
                    lift += flapLift;
                }
            }
            float vAccel = lift - gravity - VerticalSpeed * (spread || intent.brake ? earDrag : restDrag);
            if (intent.voice) vAccel += intent.vertical >= 0 ? intent.vertical * climbThrust : intent.vertical * diveThrust;
            VerticalSpeed += vAccel * dt;

            // Trading height for speed: diving speeds the elephant up, climbing without flapping slows it down.
            if (!intent.brake && intent.flap <= .1f && State != FlightState.Hovering)
                Speed = Mathf.Clamp(Speed - VerticalSpeed * gravity * diveExchange / Mathf.Max(Speed, 4) * dt, 0, maxSpeed);

            bool askingDown = intent.voice && intent.pitch <= landingPitch && intent.vertical < 0;
            float minHeight = Floor + (FloorLandable ? (askingDown ? 0 : cruiseClearance) : waterClearance);
            // A cushion of air above the floor levels the elephant off softly (forgiving) unless it asks to land.
            float cushion = (minHeight - position.y) * 1.2f;
            if (VerticalSpeed < cushion && position.y < minHeight + 6 && !(askingDown && FloorLandable))
                VerticalSpeed = Mathf.MoveTowards(VerticalSpeed, cushion, groundEffect * dt);
            if (!FloorLandable && askingDown && Altitude < waterClearance + 1.5f && !warnedWater)
            { warnedWater = true; Event?.Invoke("water", "cannot land here"); }
            if (FloorLandable) warnedWater = false;
            if (bounds)
            {
                float ceiling = bounds.groundHeight + bounds.flightCeiling;
                if (position.y > ceiling - 10) VerticalSpeed = Mathf.Min(VerticalSpeed, (ceiling - position.y) * .5f);
            }

            Steer(dt, intent);
            Move(dt);

            // ---- landing: deliberate low note near a landable floor ----
            if (askingDown && FloorLandable && Altitude < landingHeight && VerticalSpeed <= 0)
                SetState(FlightState.Landing);
        }

        void Land(float dt, FlightIntent intent)
        {
            // Abort: a high note or strong flapping lifts off again.
            if ((intent.voice && intent.vertical > .2f) || intent.flap > .6f || !FloorLandable) { SetState(FlightState.Flying); return; }
            Speed *= Mathf.Exp(-landingBraking * dt);
            float approach = -Mathf.Lerp(touchdownSpeed, descendSpeed * .7f, Mathf.InverseLerp(.5f, landingHeight, Altitude));
            VerticalSpeed = Mathf.MoveTowards(VerticalSpeed, approach, verticalAcceleration * dt);
            Steer(dt, intent);
            Move(dt);
            if (Altitude <= .02f)
            {
                position.y = Floor;
                onProp = Floor > TerrainFloor(position, out _) + .1f;
                VerticalSpeed = 0; Speed = 0; TakeoffCharge = 0;
                Landings++;
                SetState(FlightState.Grounded);
                travel.SetPositionAndRotation(position, Quaternion.Euler(0, Heading, 0));
                Event?.Invoke("landed", $"{position.x:F1},{position.y:F1},{position.z:F1}");
            }
        }

        // ---------------- motion ----------------

        void Steer(float dt, FlightIntent intent)
        {
            float steer = recovery > 0 ? intent.bank * .4f : intent.bank;
            // Near the edge of the flight area, turn gently back toward the centre (no wall).
            if (bounds)
            {
                var flat = new Vector3(position.x - bounds.centre.x, 0, position.z - bounds.centre.z);
                float edge = Mathf.InverseLerp(bounds.flightRadius - 40, bounds.flightRadius, flat.magnitude);
                if (edge > 0)
                {
                    float toCentre = Mathf.DeltaAngle(Heading, Mathf.Atan2(-flat.x, -flat.z) * Mathf.Rad2Deg);
                    steer = Mathf.Lerp(steer, Mathf.Clamp(toCentre / 45, -1, 1), edge);
                }
            }
            float rate = Speed > 2.5f ? maxTurnRate : hoverTurnRate;
            Bank = Mathf.SmoothDamp(Bank, steer, ref bankVelocity, bankSmoothTime, Mathf.Infinity, dt);
            Heading += Bank * rate * dt;
        }

        void Move(float dt)
        {
            var dir = Quaternion.Euler(0, Heading, 0) * Vector3.forward;
            var delta = dir * Speed * dt + Vector3.up * VerticalSpeed * dt;
            recovery = Mathf.Max(0, recovery - dt);
            // Obstacles: soft bump and slide (forgiving), never a crash.
            float dist = delta.magnitude;
            if (dist > 1e-5f)
            {
                var centre = position + Vector3.up * bodyCentre;
                if (Physics.SphereCast(centre, bodyRadius, delta / dist, out var hit, dist + .05f, obstacleLayers, QueryTriggerInteraction.Ignore)
                    && !hit.transform.IsChildOf(travel))
                {
                    var n = hit.normal;
                    delta = Vector3.ProjectOnPlane(delta, n) + n * .02f;
                    if (recovery <= 0)
                    {
                        Collisions++;
                        recovery = recoverySeconds;
                        Speed *= bumpKeep;
                        if (n.y > .5f && VerticalSpeed < 0) VerticalSpeed = 0;
                        Event?.Invoke("collision", hit.collider.name);
                    }
                }
            }
            position += delta;
            // Floor (props included): never below it; the voice decides whether to land.
            Floor = FloorAt(position, out bool landable);
            FloorLandable = landable;
            // Below the floor (e.g. gliding low over a prop): lift gently instead of snapping up.
            if (position.y < Floor)
            {
                position.y = Floor - position.y > 1.5f ? Floor - 1.5f : Mathf.MoveTowards(position.y, Floor, 6 * dt);
                if (VerticalSpeed < 0) VerticalSpeed = 0;
            }
            if (bounds)
            {
                var clamped = bounds.ClampToFlightVolume(position + Vector3.up * bounds.minimumClearance) - Vector3.up * bounds.minimumClearance;
                if ((clamped - position).sqrMagnitude > 1e-4f) { position.x = clamped.x; position.z = clamped.z; position.y = Mathf.Min(position.y, clamped.y); }
            }
        }

        /// <summary>Baked floor only (ground, street, beach, mountain, water surfaces).</summary>
        public float TerrainFloor(Vector3 p, out bool landable)
        {
            landable = true;
            if (terrain && terrain.Covers(p)) return terrain.Height(p, out landable);
            return bounds ? bounds.groundHeight : 0;
        }

        /// <summary>Floor below p: baked terrain, raised by any prop with a collider (hills, rings, roofs, baskets).</summary>
        public float FloorAt(Vector3 p, out bool landable)
        {
            float floor = TerrainFloor(p, out landable);
            var top = new Vector3(p.x, Mathf.Max(p.y, floor) + bodyCentre + 1, p.z);
            if (Physics.SphereCast(top, .5f, Vector3.down, out var hit, top.y - floor + 1, obstacleLayers, QueryTriggerInteraction.Ignore)
                && (!travel || !hit.transform.IsChildOf(travel)) && hit.point.y > floor)
            {
                floor = hit.point.y;
                landable = hit.normal.y > .75f;
            }
            return floor;
        }

        void SetState(FlightState s)
        {
            if (s == State) return;
            var old = State;
            State = s;
            StateTime = 0;
            Event?.Invoke("state", $"{old}>{s}");
        }

        // ---------------- pose ----------------

        void ApplyPose(float dt, FlightIntent intent)
        {
            travel.SetPositionAndRotation(position, Quaternion.Euler(0, Heading, 0));

            float k = 1 - Mathf.Exp(-dt * 5);
            airWeight = Mathf.Lerp(airWeight, Airborne && State != FlightState.Landing ? 1 : State == FlightState.Landing ? .55f : 0, k);

            // Ears: unfold when the arms rise or flap, stay out in the air, fold during the final approach.
            float armsUp = Mathf.InverseLerp(35, 75, Mathf.Max(intent.left.elevation, intent.right.elevation));
            // Each recognised stroke plays one full ear flap (not a 1:1 copy of the arms, which jitters with tracking noise).
            bool beat = intent.flapBeats != 0 && intent.flapBeats != lastFlapBeats;
            lastFlapBeats = intent.flapBeats;
            if (beat && ears && State != FlightState.Landing && !tuckEars) ears.Flap(intent.flapRate);
            bool flapping = ears && (ears.Flapping || intent.flap >= .25f);
            float wantDeploy = Airborne ? 1 : Mathf.Clamp01(Mathf.Max(intent.flap * 2.5f, armsUp, TakeoffCharge * 2, flapping ? 1 : 0));
            if (State == FlightState.Landing) wantDeploy = Mathf.Lerp(.25f, 1, Mathf.InverseLerp(.3f, landingHeight, Altitude));
            deploy = Mathf.MoveTowards(deploy, wantDeploy, dt * (wantDeploy > deploy ? 2.2f : 1.2f));
            if (ears)
            {
                bool coasting = Airborne && State != FlightState.Hovering && State != FlightState.Landing && intent.flap < .25f;
                if (coasting)
                {
                    // Gliding or coasting between strokes: hold both ears out, never let them hang. Tilting the shoulders
                    // to steer drops one arm (and can drop out of the glide state), so that shows only through the bank.
                    float floor = State == FlightState.Gliding ? 85 : 65;
                    var spread = new ArmPose { elevation = Mathf.Clamp((intent.left.elevation + intent.right.elevation) * .5f, floor, 100), elbow = 5, wrist = 0 };
                    ears.leftArm = ears.rightArm = spread;
                }
                else if (flapping)
                    // Between strokes of a flapping run: hold the ears level rather than tracing the arms.
                    ears.leftArm = ears.rightArm = new ArmPose { elevation = 90, elbow = 5, wrist = 0 };
                else { ears.leftArm = intent.left; ears.rightArm = intent.right; }
                ears.deploy = deploy;
                ears.bank = Airborne ? Bank : intent.bank * .6f;     // standing: the ears answer a shoulder tilt too
                ears.airspeed = Speed;
                ears.hovering = State == FlightState.Hovering;
                ears.landingFold = State == FlightState.Landing || tuckEars;
                ears.floorHeight = Floor;
            }

            if (cameraRig)
            {
                cameraRig.mode = Airborne ? DreamCameraRig.Mode.Flying : DreamCameraRig.Mode.Walking;
                cameraRig.verticalSpeed = VerticalSpeed;
            }

            if (!body) return;
            // Bounce with the strokes (lift on the downstroke), on the ground as well as in the air.
            float rootVel = ears ? ears.RootRaiseVelocity : 0;
            float wantBob = Mathf.Clamp(-rootVel * flapBounce, -.35f, .45f) * Mathf.Max(deploy, .3f);
            if (!Airborne) wantBob = Mathf.Max(0, wantBob) * (State == FlightState.Preparing ? 1 : 0);
            bob = Mathf.Lerp(bob, wantBob, 1 - Mathf.Exp(-dt * 8));
            float accel = dt > 0 ? (VerticalSpeed - lastVy) / dt : 0;
            lastVy = VerticalSpeed;
            float wantPitch = airWeight * (-VerticalSpeed * climbPitch + intent.lean * leanPitch - accel * .6f);
            if (State == FlightState.Landing) wantPitch -= 6;
            pitch = Mathf.Lerp(pitch, Mathf.Clamp(wantPitch, -22, 22), 1 - Mathf.Exp(-dt * 3));
            roll = Mathf.Lerp(roll, -Bank * maxBankAngle * airWeight * Mathf.Clamp01(.35f + Speed / cruiseSpeed), 1 - Mathf.Exp(-dt * 4));
            var rot = Quaternion.Euler(pitch, 0, roll);
            var pivot = Vector3.up * bodyPivotHeight;
            body.localRotation = rot * bodyRestRotation;
            body.localPosition = bodyRestPosition + pivot - rot * pivot + Vector3.up * bob;

            Limbs(dt);
        }

        /// <summary>Legs dangle and trail in flight (stretching down before touchdown); trunk and tail sway.</summary>
        void Limbs(float dt)
        {
            if (airWeight < .01f) return;
            var fwd = travel.forward;
            var trail = (-fwd * Mathf.Clamp01(Speed / maxSpeed) * .55f - fwd * Mathf.Clamp(VerticalSpeed, -3, 3) * .05f).normalized;
            for (int i = 0; i < 4; i++)
            {
                if (!legUpper[i] || !legLower[i] || !legFoot[i]) continue;
                bool front = i < 2;
                float swing = Mathf.Sin(time * 1.7f + i * 1.3f) * .12f;
                var down = Vector3.down + trail * (front ? .45f : .8f) + fwd * swing;
                if (State == FlightState.Landing) down = Vector3.down + fwd * (front ? .12f : -.05f);   // reach for the ground
                down.Normalize();
                Aim(legUpper[i], legLower[i].position, down, airWeight * legDangle);
                // A relaxed knee: the lower leg bends a little further back than the upper.
                Aim(legLower[i], legFoot[i].position, (down - fwd * (State == FlightState.Landing ? 0 : .25f)).normalized, airWeight * legDangle);
            }
            for (int i = 0; i < trunk.Length; i++)
            {
                if (!trunk[i]) continue;
                float w = (i + 1f) / trunk.Length;
                float sway = Mathf.Sin(time * 1.25f - i * .55f) * trunkSway * w * airWeight;
                float drag = Mathf.Clamp(Speed * .6f + VerticalSpeed * 1.2f, -10, 14) * w * airWeight;
                trunk[i].rotation = Quaternion.AngleAxis(sway, fwd) * Quaternion.AngleAxis(-drag, travel.right) * trunk[i].rotation;
            }
            for (int i = 0; i < tail.Length; i++)
            {
                if (!tail[i]) continue;
                float w = (i + 1f) / tail.Length;
                float sway = Mathf.Sin(time * 2.1f - i * .7f) * 12 * w * airWeight;
                tail[i].rotation = Quaternion.AngleAxis(sway, Vector3.up) * Quaternion.AngleAxis(Speed * 1.5f * w * airWeight, travel.right) * tail[i].rotation;
            }
        }

        static void Aim(Transform bone, Vector3 childPosition, Vector3 direction, float weight)
        {
            var current = childPosition - bone.position;
            if (current.sqrMagnitude < 1e-6f || weight <= 0) return;
            var full = Quaternion.FromToRotation(current, direction);
            bone.rotation = Quaternion.Slerp(Quaternion.identity, full, Mathf.Clamp01(weight)) * bone.rotation;
        }

        /// <summary>Folds the ears close to the body (the game sets it while threading a narrow opening).</summary>
        [System.NonSerialized] public bool tuckEars;

        /// <summary>
        /// Game assist: shifts the elephant by a small offset and turns its heading toward a goal, e.g. onto the axis
        /// of a ring or the donut when the player is already lined up (camera control is too coarse for a 2 m hole).
        /// </summary>
        public void Assist(Vector3 shift, float headingGoal, float maxDegrees)
        {
            if (!Airborne) return;
            position += shift;
            Heading = Mathf.MoveTowardsAngle(Heading, headingGoal, maxDegrees);
        }

        /// <summary>Game assist: eases the forward speed down toward a ceiling (a calm final approach), never up.</summary>
        public void AssistSpeed(float max, float rate, float dt)
        {
            if (!Airborne || Speed <= max || rate <= 0) return;
            Speed = Mathf.MoveTowards(Speed, max, rate * dt);
        }

        /// <summary>Place the elephant in the air (captures, tests, debugging).</summary>
        public void Teleport(Vector3 p, float heading, FlightState state, float speed)
        {
            position = p; Heading = heading; Speed = speed; VerticalSpeed = 0;
            State = state; StateTime = 0;
            deploy = state == FlightState.Grounded ? 0 : 1; airWeight = state == FlightState.Grounded ? 0 : 1;
            if (travel) travel.SetPositionAndRotation(p, Quaternion.Euler(0, heading, 0));
            Floor = FloorAt(p, out bool l); FloorLandable = l;
        }

        /// <summary>Put the elephant back on the ground at its current position (tests, restart).</summary>
        public void ResetToGround()
        {
            State = FlightState.Grounded; StateTime = 0;
            Speed = VerticalSpeed = TakeoffCharge = Bank = 0;
            if (travel) { position = travel.position; Heading = travel.eulerAngles.y; }
            Floor = FloorAt(position, out bool l); FloorLandable = l;
            position.y = Floor;
            deploy = 0; airWeight = 0; pitch = roll = bob = 0;
        }
    }
}
