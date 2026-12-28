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
            // Muzz: "replicate the same driving physics as Grand Theft Auto 5". From its Sentinel Classic, the same car (gtacars.net/gta5/sentinel3):
            // 2.25 g of grip, 1.95 in a slide, brakes that use all of it, a body that leans (roll centers at 0.15 m) and 1.2, 1.1 and 1.4 times the inertia
            "falke" => new HandlingSetup(2.1f, 2.22f, 0.77f, 0.85f, 1.15f, true, 7f, 6f, 0.12f, 6f, 0f, 0.60f, true,
                corner: 1.72f, agile: 9.58f, stopping: 2.4f, hands: 1.77f, angle: 0.26f, nose: 0.75f, tail: 24f, hold: 1.35f, pull: 0.35f, swing: 11f, ease: 0.95f,
                sliding: 0.87f, pitch: 1.2f, yaw: 1.1f, roll: 1.4f),
            "kaze" => new HandlingSetup(3.4f, 2f, 1.11f, 0.63f, 1.20f, true, 6.00f, 6.00f, 0.18f, 7.00f, 1.06f,
                corner: 1.17f, agile: 7.28f, stopping: 1.37f, hands: 1.65f, angle: 0.39f, nose: 0.75f, tail: 5.00f, hold: 1.14f, pull: 0.59f),
            "hoshi" => new HandlingSetup(3.4f, 2.15f, 1.09f, 0.98f, 1.25f, true, 9.05f, 6.00f, 0.12f, 7.00f, 1.06f,
                corner: 1.22f, agile: 8.68f, stopping: 1.25f, hands: 1.86f, angle: 0.41f, nose: 0.76f, tail: 5.38f, hold: 1.15f, pull: 0.54f),
            _ => Stock,
        };
    }
}
