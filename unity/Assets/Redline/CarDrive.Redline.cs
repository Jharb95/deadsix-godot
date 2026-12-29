using UnityEngine;
using UnityEngine.InputSystem;
using Redline;

namespace DeadSix
{
    // CarDrive remains the authority for waking, parking and seat ownership.
    // It dispatches each local tick to exactly one vehicle solver.
    public partial class CarDrive
    {
        public Redline.E30 Sim { get; private set; }
        public E30Visual Coachwork { get; private set; }
        public DriveLog Recorder { get; private set; }
        public MotorSound Motor { get; private set; }
        public bool Dark { get; private set; } = true;
        public string Model => !Sim ? kind.name : Sim.Club ? "E30 Club" : Sim.Stage2 ? "E30 Stage 2" : "E30 Classic";
        Hud messages;
        bool clockSet;
        static int activeE30s;
        static float oldStep;

        internal void InstallRedline()
        {
            Sim = gameObject.AddComponent<Redline.E30>();
            Sim.Initialize();
            ConfigureRedlineWheels();
            Sim.TuningApplied += ConfigureRedlineWheels;
            var body = new GameObject("R6 Coachwork");
            body.transform.SetParent(transform, false);
            Coachwork = body.AddComponent<E30Visual>();
            Coachwork.Build(Sim);
            InstallMotor();
            Recorder = new DriveLog();
        }

        /// <summary>The E30's engine sound. The Falke E3 has it too (CarSound), fed from this file's own numbers.</summary>
        internal void InstallMotor()
        {
            if (Motor) return;
            var power = new GameObject("S14");
            power.transform.SetParent(transform, false);
            Motor = power.AddComponent<MotorSound>();
        }

        void StartClock()
        {
            if (clockSet) return;
            // One Unity physics clock for all awake cars. A nearby parked car
            // can briefly wake and settle while the driver keeps moving.
            if (activeE30s++ == 0) oldStep = Time.fixedDeltaTime;
            Time.fixedDeltaTime = Redline.E30.Dt;
            clockSet = true;
        }

        void RestoreClock()
        {
            if (!clockSet) return;
            if (--activeE30s == 0) Time.fixedDeltaTime = oldStep;
            clockSet = false;
        }

        internal void ObserveRedline(PowerSpec spec, bool running, bool braking, int selectedGear, float boost, float spray, float bottle)
        {
            // Ownership passed to another driver. Their rigidbody is authoritative.
            // Never wake a second solver for the same vehicle on this computer.
            RestoreClock();
            Motor.Cockpit = false;
            Sim.Observe(this, spec, running, braking, selectedGear, boost, spray, bottle);
        }

        void StopRedline()
        {
            Recorder?.Stop();
            RestoreClock();
        }

        public void Climate(int condition, bool night, bool autoLights)
        {
            if (Motor) {
                Motor.Weather = condition;
                Motor.WeatherActive = true;
            }
            if (!Sim) return;
            Dark = night;
            Sim.SetWeather(condition);
            if (autoLights) Coachwork.Lights = night;
        }

        void Say(string message)
        {
            if (!messages) messages = FindAnyObjectByType<Hud>();
            if (messages) messages.Say(message);
        }

        public void Package(bool club, bool announce = true)
        {
            if (!Sim || Net.PrivateRaid && (!Net.CanUseClub || !car.DrivingHere || car.whose != "")) return;
            Sim.SetClub(club);
            if (announce) Say(club ? $"E30 Club    /    {Sim.Power}    /    Turbo + nitrous" : $"E30 Classic    /    {Sim.Power}    /    Naturally aspirated");
        }

        public static string TuneName(bool factory) => factory ? "Redline tune" : "Dead Six tune";

        /// <summary>Ours or his, see Redline.E30.Factory. It is remembered for the next E30 too.</summary>
        public void Tune(bool factory, bool announce = true)
        {
            if (!Sim) return;
            Redline.E30.FactoryChosen = factory;
            Sim.SetTune(factory);
            if (announce) Say(factory ? $"Redline tune    /    {Sim.Litres} L   {Sim.Power}    /    its own springs and brakes"
                                      : $"Dead Six tune    /    {Sim.Litres} L   {Sim.Power}    /    the Falke's springs, brakes and handbrake");
        }

        public void ToggleLog()
        {
            Recorder.Toggle();
            Say(Recorder.LastError != null ? "Could not write telemetry" : Recorder.Active ?
                "Recording    /    F4 mark    /    F2 stop" : "Recording saved to Telemetry");
        }

        internal void RedlineKeys()
        {
            if (Time.timeScale <= 0f) return;
            if (Net.CanUseClub && Controls.Pressed(Key.B)) Package(!Sim.Club);
            if (Controls.Pressed(Key.U)) Tune(!Sim.Factory);
            if (Controls.Pressed(Key.G)) {
                Sim.Assist = !Sim.Assist;
                Say(Sim.Assist ? "Driving assists on" : "Driving assists off");
            }
            if (Controls.Pressed(Key.L)) {
                Coachwork.Lights = !Coachwork.Lights;
                Say(Coachwork.Lights ? "Lights on" : "Lights off");
            }
            if (Controls.Pressed(Key.J)) {
                Sim.SelectMode(!Sim.Manual);
                Say(Sim.Manual ? "Manual    /    [ down    ] up    Ctrl clutch" : "Automatic");
            }
            if (Sim.Manual) {
                if (Controls.Pressed(Key.LeftBracket)) Sim.Shift(-1);
                if (Controls.Pressed(Key.RightBracket)) Sim.Shift(1);
            }
            if (Controls.Pressed(Key.F2)) ToggleLog();
            if (Controls.Pressed(Key.F4) && Recorder.Active) {
                Recorder.Mark();
                Say("Corner marked");
            }
            string prompt = PhysicalWheel.Poll(Sim.Speed);
            if (!string.IsNullOrEmpty(prompt)) Say(prompt);
        }

        // The original Falke mesh is hidden on Redline. Use the actual E30
        // hub coordinates, including any offsets saved in the workshop.
        void ConfigureRedlineWheels()
        {
            var setup = Sim.Tuning;
            for (int i = 0; i < wheels.Length; i++)
            {
                var w = wheels[i];
                w.rest = Sim.Tires[i].rest;
                w.radius = setup.radius;
                w.share = (w.front ? Redline.E30.FrontShare : 1f - Redline.E30.FrontShare) * .5f;
            }
            wheelbase = (wheels[0].rest.z + wheels[1].rest.z - wheels[2].rest.z - wheels[3].rest.z) * .5f;
            if (!OnColliders) BuildColliders();
            for (int i = 0; i < wheels.Length; i++)
            {
                var w = wheels[i];
                var c = rolls[i];
                c.transform.localPosition = w.rest + Vector3.up * tune.bump;
                c.radius = w.radius;
                var spring = c.suspensionSpring;
                if (Sim.Factory)
                {
                    spring.spring = (w.front ? setup.frontSpring : setup.rearSpring) * Sim.SpringScale;
                    spring.damper = (w.front ? setup.frontDamper : setup.rearDamper) * Sim.DamperScale;
                }
                else
                {
                    // our tune: the Falke's springs and dampers, as BuildColliders makes them. The Club's are still a little stiffer
                    var carries = w.share * Sim.EffectiveMass;
                    var stiff = carries * G / tune.droop;
                    spring.spring = stiff * Sim.SpringScale;
                    spring.damper = 2f * tune.damping * Mathf.Sqrt(stiff * carries) * Sim.DamperScale;
                }
                c.suspensionSpring = spring;
            }
            if (rolls[0].enabled) rolls[0].ResetSprungMasses();
        }

        void ResetRedlineWheels()
        {
            wheelSteer = Turned = loose = 0f;
            for (int i = 0; i < rolls.Length; i++)
            {
                locks[i] = 1f;
                var c = rolls[i];
                c.motorTorque = c.brakeTorque = c.steerAngle = c.rotationSpeed = 0f;
            }
        }

        float RedlineAssist => Sim.Assist ? Sim.Tuning.assistStrength : 0f;

        // The E30's factory Inspector values map to the Falke's dry slip
        // curves. Keep the Club tires and saved front/rear tuning relative.
        float RedlineGrip(bool front)
        {
            float axle = front ? Sim.Tuning.frontFriction / E30Tune.StockFront
                               : Sim.Tuning.rearFriction / E30Tune.StockRear;
            return Sim.PavementGrip * Sim.TireScale * axle;
        }

        void ReadRedlineTires(float dt)
        {
            ReadWheels();
            for (int i = 0; i < wheels.Length; i++)
            {
                var w = wheels[i];
                var t = Sim.Tires[i];
                t.down = w.down;
                t.contact = w.at;
                t.normal = w.normal;
                t.travel = w.up;
                t.load = w.press;
                t.grip = w.down ? Sim.PavementGrip : 0f;
                t.forward = w.along;
                t.side = w.across;
                t.previousOmega = t.omega;
                t.omega = w.spin;
                t.angleStep = w.spin * dt * Mathf.Rad2Deg;
                t.angle = Mathf.Repeat(t.angle + t.angleStep, 360f);
                float slip = w.slides / Mathf.Max(4f, Mathf.Abs(w.along));
                t.scrub = Mathf.InverseLerp(.12f, .42f, slip) * Mathf.InverseLerp(.7f, 5f, w.slides);
            }
        }

        // Anti-roll bars transfer load across an axle without supplying
        // additional suspension lift. Airborne wheels cannot anchor a bar.
        void LinkAxle(int left, float stiffness)
        {
            var a = wheels[left];
            var b = wheels[left + 1];
            if (!a.down || !b.down) return;
            float force = Mathf.Clamp((a.up - b.up) * stiffness * (Sim.Club ? 1.16f : 1f), -a.press, b.press);
            var push = (Body.rotation * Vector3.up) * force;
            Body.AddForceAtPosition(push, a.at);
            Body.AddForceAtPosition(-push, b.at);
        }

        void DriveRedlineWheels(float dt, float axleTorque)
        {
            var setup = Sim.Tuning;
            bool pulled = driven && Sim.Handbrake;
            float moving = TireResponse(dt, pulled);
            bool resting = Sim.Throttle == 0f && Sim.Brake == 0f && Sim.Speed < .6f;
            // At speed a smaller lever between tire forces and the body's
            // centre of mass reduces roll without changing the slip curves.
            // Blend gradually from 54 to 90 km/h. Keep low-speed handling.
            float forceHeight = tune.leansFrom + Mathf.SmoothStep(0f, .08f, Mathf.InverseLerp(15f, 25f, Sim.Speed));
            float brake = Sim.Brake;
            if (pulled && Sim.Input.gas == 0f && Speed > 1f)
                brake = Mathf.Max(brake, .6f * (1f - Mathf.Abs(Sim.Input.steer)));
            for (int i = 0; i < wheels.Length; i++)
            {
                var w = wheels[i];
                if (!Mathf.Approximately(rolls[i].forceAppPointDistance, forceHeight))
                    rolls[i].forceAppPointDistance = forceHeight;
                float weight = w.share * Sim.EffectiveMass * G;
                float lockAngle = i == 0 ? setup.steerFL : i == 1 ? setup.steerFR :
                                  i == 2 ? setup.steerRL : setup.steerRR;
                float toe = Turned * lockAngle / Lock;
                Sim.Tires[i].toe = toe;
                float torque = w.front ? 0f : axleTorque * .5f + w.side * Sim.Transfer;
                // our tune: the Falke's brakes, as strong as its tires (Roll in CarWheels.cs)
                float most = Sim.Factory ? (w.front ? setup.frontBrake : setup.rearBrake)
                    : tune.brakes * Sim.EffectiveMass * G * (w.front ? tune.frontBrakes : 1f - tune.frontBrakes) / 2f * w.radius;
                float stop = most * (Sim.Club ? 1.18f : 1f)
                    * brake * Mathf.Lerp(1f, locks[i], RedlineAssist);
                // A nonzero brake command at standstill engages PhysX's
                // stationary brake. Apply rolling drag only to moving wheels.
                float rolling = Sim.Weather == 3 ? .029f : Sim.Weather == 2 ? .016f : .0125f;
                if (Sim.Throttle == 0f && w.down)
                    stop += weight * w.radius * rolling * Mathf.InverseLerp(.4f, 1.5f, Mathf.Abs(w.along));
                ApplyWheel(rolls[i], w, toe, torque, stop, weight, pulled, resting, moving,
                    RedlineGrip(w.front), setup.lateralGrip);
            }
            // The Falke has no bars between left and right: its springs alone hold it up, and with a bar the tail slid much further (PR 180)
            if (Sim.Factory)
            {
                LinkAxle(0, setup.frontAntiRoll);
                LinkAxle(2, setup.rearAntiRoll);
            }
        }

        void RedlineStep(float dt)
        {
            if (!driven && Sim.Running) Sim.SetIgnition(false);
            bool live = driven && (Controls.enabled || Controls.legsOnly);
            var input = new DriverInput {
                gas = live ? (both ? 1f : Mathf.Max(gas,0f)) : 0,
                brake = live ? (both ? 1f : Mathf.Max(-gas,0f)) : driven ? 0f : 1f,
                steer = live ? steer : 0f,
                hand = !driven || (live && handbrake), nitro = live && turboRequested,
                clutch = !driven || (live && Keyboard.current != null && Keyboard.current.leftCtrlKey.isPressed) ? 1f : 0f
            };
            if (live) input.wheel = PhysicalWheel.Read(ref input);
            Sim.Input = input;
            ReadRedlineTires(dt);
            var turn = Body.rotation;
            var velocity = Body.linearVelocity;
            InTheAir(velocity, dt);
            Flying = AirTime > .08f && (AirTime > LongUp || !Ground(Body.worldCenterOfMass, Vector3.down, Heavy + HighUp, out _));
            Burning = live && both && Down >= 2 && Mathf.Abs(Speed) < BurnBelow && !input.hand;

            // Preserve the raw controls between ticks. Physical pedals and
            // steering are sampled here, independent of the rendering rate.
            var rawSteer = steer;
            bool rawHand = handbrake;
            steer = input.steer;
            handbrake = driven && input.hand;
            UpdateHandbrake(dt);
            float request;
            if (input.wheel)
            {
                wheelSteer = steer;
                request = Turned = steer * Lock;
            }
            else request = TurnWheels(Quaternion.Inverse(turn) * velocity, dt);
            float axleTorque = Sim.StepPowertrain(Turned, request);
            DriveRedlineWheels(dt, axleTorque);
            if (driven && Down >= 2 && !Burning) Calm(turn, velocity);
            // the Falke's slightly sharper handbrake turn. On his tune only the Stage 2 has it, as he made it
            if ((!Sim.Factory || Sim.Stage2) && driven && Down >= 3 && handbrake && !Burning && tune.handTurn > 0f) Swing(turn, tune.handTurn, tune.handPush);
            if (driven && Down >= 3 && !handbrake && !Burning) TurnIn(turn, velocity);
            if (!Flying) StayUp(turn);
            steer = rawSteer;
            handbrake = rawHand;
            gear = Mathf.Max(0,Sim.Gear-1);
            Braking = Sim.Brake > .06f || RearLocked;
            Revs = Mathf.InverseLerp(950f,Redline.E30.LimitRpm,Sim.Rpm);
            Boost = Sim.Boost;
            Push = Sim.EngineLoad;
            if (driven && Sim.Speed > 1f && Time.frameCount % 5 == 0) WakeOthers();
            Motor.Cockpit = driven && !car.SeenFromBehind;
            if (driven && Recorder.Active) Recorder.Sample(Sim, Dark, Coachwork.Lights);
            still = !driven && velocity.sqrMagnitude < .0064f && Body.angularVelocity.sqrMagnitude < .0064f &&
                (Down >= 3 || AirTime < .1f) ? still + dt : 0f;
            if (still >= .8f) {
                Park();
                Stopped?.Invoke(this);
            }
        }
    }
}
