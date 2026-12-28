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
        public string Model => !Sim ? kind.name : Sim.Club ? "E30 Club" : "E30 Classic";
        Hud messages;
        bool clockSet;
        float oldStep;

        internal void InstallRedline()
        {
            Sim = gameObject.AddComponent<Redline.E30>();
            Sim.Initialize();
            var body = new GameObject("R6 Coachwork");
            body.transform.SetParent(transform, false);
            Coachwork = body.AddComponent<E30Visual>();
            Coachwork.Build(Sim);
            var power = new GameObject("S14");
            power.transform.SetParent(transform, false);
            Motor = power.AddComponent<MotorSound>();
            Recorder = new DriveLog();
        }

        void StartClock()
        {
            if (clockSet) return;
            oldStep = Time.fixedDeltaTime;
            Time.fixedDeltaTime = Redline.E30.Dt;
            clockSet = true;
        }

        void RestoreClock()
        {
            if (!clockSet) return;
            Time.fixedDeltaTime = oldStep;
            clockSet = false;
        }

        void StopRedline()
        {
            Recorder?.Stop();
            RestoreClock();
        }

        public void Climate(int condition, bool night, bool autoLights)
        {
            if (!Sim) return;
            Dark = night;
            Sim.SetWeather(condition);
            if (autoLights) Coachwork.Lights = night;
            Motor.Weather = condition;
            Motor.WeatherActive = true;
        }

        void Say(string message)
        {
            if (!messages) messages = FindAnyObjectByType<Hud>();
            if (messages) messages.Say(message);
        }

        public void Package(bool club, bool announce = true)
        {
            if (!Sim) return;
            Sim.SetClub(club);
            if (announce) Say(club ? "E30 Club    /    320 PS    /    Turbo + nitrous" : "E30 Classic    /    200 PS    /    Naturally aspirated");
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
            if (Controls.Pressed(Key.B)) Package(!Sim.Club);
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

        void RedlineStep(float dt)
        {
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
            Sim.Step();
            Down = 0;
            for (int i=0; i<4; i++) {
                var t = Sim.Tires[i];
                var w = wheels[i];
                w.down = t.down;
                if (t.down) Down++;
                w.at = t.contact;
                w.normal = t.normal;
                w.up = t.travel;
                w.spin = t.omega;
                w.press = t.load;
                float along = t.omega * Sim.Tuning.radius - t.forward;
                w.slides = t.down ? Mathf.Sqrt(t.side*t.side + along*along) : 0f;
            }
            Turned = Sim.RackDegrees;
            gear = Mathf.Max(0,Sim.Gear-1);
            RearLocked = Sim.Handbrake;
            Braking = Sim.Brake > .06f || RearLocked;
            Revs = Mathf.InverseLerp(950f,7300f,Sim.Rpm);
            Boost = Sim.Boost;
            Push = Sim.EngineLoad;
            Burning = both && driven && Sim.Speed < 7 && Down >= 2;
            var velocity = Body.linearVelocity;
            InTheAir(velocity,dt);
            Flying = AirTime > .1f;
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
