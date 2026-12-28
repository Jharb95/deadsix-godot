namespace DeadSix
{
    /// <summary>
    /// How a car is tuned on top of its CarKind. By dalbarq1, from thousands of test drives in tools/handling-lab/Unity: tune and measure there, then copy
    /// the numbers here.
    /// </summary>
    public readonly struct HandlingSetup
    {
        public readonly float bar, damping, grip;       // times what CarDrive does by itself: the bar between left and right, the dampers, the tires
        public readonly float highSpeedSteer, response; // share of the steering left from 90 km/h, and how quickly it answers to you
        public readonly bool useAuthoredCenter, e30;    // e30: the engine, gears and handbrake of a BMW M3 from the eighties
        public readonly float frontPeak, rearPeak, rearBonus;       // degrees where the tires hold best sideways, and extra grip in bends for the rear ones
        public readonly float stability, handbrakeSeconds, turboGain;
        public readonly float handSwing;                // 0..1: how much the handbrake throws the tail around, on top of what the locked tires do
        public readonly float wheelspin;                // metres a second the driven tires may spin faster than the road, pulling away with all the gas

        public HandlingSetup(float bar, float damping, float grip, float highSpeedSteer, float response, bool useAuthoredCenter = true,
            float frontPeak = 9f, float rearPeak = 9f, float rearBonus = 0f, float stability = 0f, float handbrakeSeconds = 0f, float turboGain = 0f, bool e30 = false, float handSwing = 0f, float wheelspin = 0f)
        {
            (this.bar, this.damping, this.grip, this.highSpeedSteer, this.response, this.useAuthoredCenter) = (bar, damping, grip, highSpeedSteer, response, useAuthoredCenter);
            (this.frontPeak, this.rearPeak, this.rearBonus, this.stability) = (frontPeak, rearPeak, rearBonus, stability);
            (this.handbrakeSeconds, this.turboGain, this.e30) = (handbrakeSeconds, turboGain, e30);
            (this.handSwing, this.wheelspin) = (handSwing, wheelspin);
        }

        /// <summary>Nothing changed.</summary>
        public static HandlingSetup Stock => new HandlingSetup(1f, 1f, 1f, 1f, 0f, false);

        public static HandlingSetup Tuned(string id) => id switch
        {
            "falke" => new HandlingSetup(3.08f, 2.22f, 0.77f, 0.68f, 1.15f, true, 8.5f, 8.25f, 0.12f, 2.5f, 0f, 0.60f, true, wheelspin: 3f),
            "kaze" => new HandlingSetup(3.4f, 2f, 1.11f, 0.68f, 1.20f, true, 8.5f, 8.25f, 0.18f, 2.5f, 0.45f, handSwing: 0.85f, wheelspin: 4.5f),
            "hoshi" => new HandlingSetup(3.4f, 2.15f, 1.09f, 0.68f, 1.25f, true, 9f, 7.75f, 0.12f, 2.5f, 0.45f, handSwing: 0.85f, wheelspin: 3f),
            _ => Stock,
        };
    }
}
