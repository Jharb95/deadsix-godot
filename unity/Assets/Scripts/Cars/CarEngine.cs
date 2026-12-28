using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// What's under the hood: how hard the engine turns at every speed of its own, and the gears between it and the wheels. That's what makes one car pull
    /// early and another one only when it screams. The numbers are those of the real cars' brochures; between them it's a straight line.
    /// </summary>
    public class CarEngine
    {
        public const float Idle = 950f, Launch = 3350f; // turns a minute. The second: what the clutch lets it do while you pull away

        public Vector2[] torque;                        // turns a minute, and newton metres
        public float[] gears;
        public float final;                             // the last gear, at the axle
        public float up, limit;                         // turns a minute: the next gear, and the end
        public float shift = 0.13f;                     // seconds
        public float arrives = 0.823f;                  // share of it that gets to the road

        /// <summary>Newton metres, with the pedal all the way down.</summary>
        public float Torque(float rpm)
        {
            var i = 1;
            while (i < torque.Length - 1 && rpm > torque[i].x)
                i++;
            var t = Mathf.Lerp(torque[i - 1].y, torque[i].y, Mathf.InverseLerp(torque[i - 1].x, torque[i].x, rpm));
            return t * (1f - Mathf.InverseLerp(limit - 250f, limit, rpm));
        }

        /// <summary>BMW M3, 1986: 2.3 litres, no turbo, 147 kW at 6750. By dalbarq1.</summary>
        public static readonly CarEngine Falke = new CarEngine
        {
            torque = new[] { new Vector2(950, 159), new Vector2(4750, 240), new Vector2(6750, 208) },
            gears = new[] { 3.72f, 2.40f, 1.77f, 1.26f, 1f }, final = 3.25f, up = 7030f, limit = 7300f, shift = 0.19f,
        };

        /// <summary>Nissan Silvia Spec-R, 1999: 2 litres with a turbo, 184 kW at 6400 and 275 Nm at 4800.</summary>
        public static readonly CarEngine Kaze = new CarEngine
        {
            torque = new[] { new Vector2(950, 130), new Vector2(2000, 190), new Vector2(3000, 245), new Vector2(4800, 275), new Vector2(6400, 274), new Vector2(7200, 215) },
            gears = new[] { 3.626f, 2.200f, 1.541f, 1.213f, 1f, 0.767f }, final = 3.692f, up = 6950f, limit = 7300f, arrives = 0.93f,
        };

        /// <summary>Mitsubishi Lancer Evolution IX, 2005: 2 litres with a big turbo, 206 kW at 6500 and 407 Nm already at 3000.</summary>
        public static readonly CarEngine Hoshi = new CarEngine
        {
            torque = new[] { new Vector2(950, 150), new Vector2(2000, 260), new Vector2(3000, 407), new Vector2(4500, 385), new Vector2(5500, 350), new Vector2(6500, 303), new Vector2(7200, 250) },
            gears = new[] { 2.785f, 1.950f, 1.444f, 1.096f, 0.761f }, final = 4.529f, up = 6900f, limit = 7300f, arrives = 0.90f,
        };
    }
}
