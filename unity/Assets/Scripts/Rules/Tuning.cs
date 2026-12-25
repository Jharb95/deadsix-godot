using System;
using System.Collections.Generic;
using System.Globalization;

namespace DeadSix
{
    /// <summary>
    /// The sliders in the debug menu. Every value multiplies what the game normally does, so 1 = unchanged. They stay as you
    /// set them until you close the game. To add one: add a line here, then multiply by Tuning.Of("its id") where it's used.
    /// </summary>
    public static class Tuning
    {
        public static readonly (string id, string name, float low, float high)[] Sliders =
        {
            ("recoil", "Recoil (aim climb)", 0f, 3f),
            ("kick", "Weapon kick", 0f, 3f),
            ("player_speed", "Player speed", 0.5f, 3f),
            ("jump", "Jump height", 0.5f, 4f),
            ("zombie_speed", "Zombie speed", 0.25f, 2f),
            ("swipe_speed", "Zombie swipe speed", 0.4f, 2.5f),
            ("swipe_gap", "Time between swipes", 0.5f, 3f),
            ("zombie_damage", "Zombie damage", 0f, 3f),
        };

        static readonly Dictionary<string, float> values = new Dictionary<string, float>();     // only the ones that were changed

        public static float Of(string id) => values.TryGetValue(id, out var v) ? v : 1f;

        public static void Put(string id, float v)
        {
            var s = Array.Find(Sliders, x => x.id == id);
            v = (float)Math.Round(v * 20f) / 20f;                       // steps of 0.05
            if (Math.Abs(v - 1f) < 0.01f)
                values.Remove(id);
            else
                values[id] = Math.Min(Math.Max(v, s.low), s.high);
        }

        public static void Reset() => values.Clear();

        /// <summary>The changed values as text, to paste to whoever is going to make them permanent.</summary>
        public static string AsText()
        {
            var parts = new List<string>();
            foreach (var s in Sliders)
                if (values.TryGetValue(s.id, out var v))
                    parts.Add(s.name + " " + Number(v));
            return "Dead Six tuning: " + (parts.Count > 0 ? string.Join(", ", parts) : "everything at 1x");
        }

        /// <summary>"1x", "0.25x"</summary>
        public static string Number(float v) => v.ToString("0.##", CultureInfo.InvariantCulture) + "x";
    }
}
