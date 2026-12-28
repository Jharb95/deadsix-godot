using UnityEngine;

namespace DeadSix
{
    // Immutable, per vehicle. Never mutate CarKind.All when comparing setups.
    public readonly struct HandlingSetup
    {
        public readonly float bar, damping, grip, highSpeedSteer, response;
        public readonly bool useAuthoredCenter, e30;
        // Wheel slip angles at peak lateral force, plus rear cornering reserve.
        public readonly float frontPeak, rearPeak, rearBonus;
        public readonly float stability, handbrakeSeconds, turboGain;
        public HandlingSetup(float bar, float damping, float grip, float highSpeedSteer, float response, bool useAuthoredCenter = true,
            float frontPeak = 9f, float rearPeak = 9f, float rearBonus = 0f, float stability = 0f, float handbrakeSeconds = 0f, float turboGain = 0f, bool e30 = false)
        {
            this.bar = bar;
            this.damping = damping;
            this.grip = grip;
            this.highSpeedSteer = highSpeedSteer;
            this.response = response;
            this.useAuthoredCenter = useAuthoredCenter;
            this.frontPeak = frontPeak;
            this.rearPeak = rearPeak;
            this.rearBonus = rearBonus;
            this.stability = stability;
            this.handbrakeSeconds = handbrakeSeconds;
            this.turboGain = turboGain;
            this.e30 = e30;
        }

        public static HandlingSetup Stock => new HandlingSetup(1, 1, 1, 1, 0, false);

        public static HandlingSetup Browser(string id)
        {
            switch(id)
            {
                case "falke": return new HandlingSetup(3f, 2f, 1.08f, .76f, 1.25f);
                case "kaze":  return new HandlingSetup(3f, 2f, 1.09f, .73f, 1.25f);
                case "hoshi": return new HandlingSetup(3f, 2f, 1.09f, .72f, 1.20f);
                default: return Stock;
            }
        }

        public HandlingSetup Cornering(float front, float rear, float reserve) =>
            new HandlingSetup(bar,damping,grip,highSpeedSteer,response,useAuthoredCenter,front,rear,reserve,stability,handbrakeSeconds,turboGain,e30);

        public HandlingSetup WithStability(float gain, float seconds) =>
            new HandlingSetup(bar,damping,grip,highSpeedSteer,response,useAuthoredCenter,frontPeak,rearPeak,rearBonus,gain,seconds,turboGain,e30);

        public static HandlingSetup Tuned(string id)
        {
            // The Falke is a rear-drive 1,200 kg coupe. Keep its drift setup
            // isolated from Stock and the two other lab vehicles.
            if(id=="falke")
                return new HandlingSetup(3.08f,2.22f,.77f,.68f,1.15f,true,
                    8.5f,8.25f,.12f,2.5f,turboGain:.60f,e30:true);
            return Grip(id).WithStability(2.5f,1.06f);
        }

        // Previous grip tune, retained as the baseline for corner comparisons.
        public static HandlingSetup Grip(string id)
        {
            var basis=Previous(id);
            switch(id)
            {
                case "falke":
                case "kaze":  return basis.Cornering(8.5f,8.25f,.18f);
                case "hoshi": return basis.Cornering(9f,7.75f,.12f);
                default: return Stock;
            }
        }

        // Selected in Unity Play Mode. See select_setup.py and Measurements/validate.csv.
        public static HandlingSetup Previous(string id)
        {
            switch(id)
            {
                case "falke": return new HandlingSetup(3.8f, 2.30f, 1.11f, .68f, 1.15f);
                case "kaze":  return new HandlingSetup(3.4f, 2.00f, 1.11f, .68f, 1.20f);
                case "hoshi": return new HandlingSetup(3.4f, 2.15f, 1.09f, .68f, 1.25f);
                default: return Stock;
            }
        }
    }
}
