namespace DeadSix
{
    /// <summary>
    /// How a car is tuned on top of its CarKind. By dalbarq1, from thousands of test drives in tools/handling-lab/Unity: tune and measure there, then copy
    /// the numbers here. Since Muzz drove it (2026-12-28) corner, agile and stopping are Claude's: the cars turned too lazily and took too long to stop.
    /// So are highSpeedSteer, the peaks, stability and what comes after them, found by a hill climb: "mini.dll tune falke", see TuneTest.cs.
    /// </summary>
    public readonly struct HandlingSetup
    {
        public readonly float bar, damping, grip;       // times what CarDrive does by itself: the bar between left and right, the dampers, the tires
        public readonly float highSpeedSteer, response; // share of the steering left from 90 km/h, and how quickly it answers to you
        public readonly bool useAuthoredCenter, e30;    // e30: the engine, gears and handbrake of a BMW M3 from the eighties
        public readonly float frontPeak, rearPeak, rearBonus;       // degrees where the tires hold best sideways, and extra grip in bends for the rear ones
        public readonly float corner, agile, stopping;  // times the grip sideways in a bend, how eagerly the nose follows your steering, times the brakes
        public readonly float hands, angle, nose;       // times how fast the wheels turn, times the angle beyond what a bend needs, share of the grip the nose asks for
        public readonly float tail, hold, pull;         // the handbrake: degrees the tail comes out (0: the rear wheels lock and it slides), times the grip sideways, how hard it brakes
        public readonly float swing, ease;              // the handbrake too: how fast the tail comes out, and how much of the brakes goes away while you steer
        public readonly float sliding;                  // share of the grip left in a big slide
        public readonly float pitch, yaw, roll;         // how hard it is to tip forward, to spin around and to lean, times a box of its size
        public readonly float stability, handbrakeSeconds, turboGain;

        public HandlingSetup(float bar, float damping, float grip, float highSpeedSteer, float response, bool useAuthoredCenter = true,
            float frontPeak = 9f, float rearPeak = 9f, float rearBonus = 0f, float stability = 0f, float handbrakeSeconds = 0f, float turboGain = 0f, bool e30 = false,
            float corner = 1f, float agile = 0f, float stopping = 1f,
            float hands = 1f, float angle = 0.75f, float nose = 1f,
            float tail = 0f, float hold = 1f, float pull = 0.5f, float swing = 7f, float ease = 0f,
            float sliding = 0.8f, float pitch = 1f, float yaw = 1.15f, float roll = 1.5f)
        {
            (this.bar, this.damping, this.grip, this.highSpeedSteer, this.response, this.useAuthoredCenter) = (bar, damping, grip, highSpeedSteer, response, useAuthoredCenter);
            (this.frontPeak, this.rearPeak, this.rearBonus, this.stability) = (frontPeak, rearPeak, rearBonus, stability);
            (this.corner, this.agile, this.stopping) = (corner, agile, stopping);
            (this.hands, this.angle, this.nose) = (hands, angle, nose);
            (this.tail, this.hold, this.pull) = (tail, hold, pull);
            (this.swing, this.ease) = (swing, ease);
            (this.sliding, this.pitch, this.yaw, this.roll) = (sliding, pitch, yaw, roll);
            (this.handbrakeSeconds, this.turboGain, this.e30) = (handbrakeSeconds, turboGain, e30);
        }

        /// <summary>Nothing changed.</summary>
        public static HandlingSetup Stock => new HandlingSetup(1f, 1f, 1f, 1f, 0f, false);

        public static HandlingSetup Tuned(string id) => id switch
        {
            // The Falke stands on Unity's own wheels since Muzz asked for them: its grip, springs, brakes and handbrake are in WheelSetup (CarWheels.cs).
            // What is left here: how the steering wheel turns, the turbo, and how hard it is to tip and spin (GTA's Sentinel Classic: 1.2, 1.1, 1.4)
            "falke" => new HandlingSetup(1f, 1f, 1f, 0.85f, 1.15f, true, stability: 5f, turboGain: 0.60f, e30: true,
                hands: 1.77f, angle: 1f, nose: 0.85f, pitch: 1.2f, yaw: 1.1f, roll: 1.4f),
            // Muzz liked the Falke's tuning and asked for it on all cars: the same steering, stability and weight in a spin. Each keeps its own engine
            // (CarKind.power). What they had before, on the wheels this game made itself, is in the history of this file.
            "kaze" or "hoshi" => new HandlingSetup(1f, 1f, 1f, 0.85f, 1.15f, true, stability: 5f,
                hands: 1.77f, angle: 1f, nose: 0.85f, pitch: 1.2f, yaw: 1.1f, roll: 1.4f),
            _ => Stock,
        };
    }
}
