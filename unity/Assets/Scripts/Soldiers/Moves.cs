using System;
using UnityEngine;

namespace DeadSix
{
    [Serializable]
    public class MovesFile
    {
        [Serializable]
        public class Gait
        {
            public string name;                 // walk, jog, sprint
            public float stride;                // how far one left and one right step go, in leg lengths
            public float[] ankle, heel, hips, upper, fore, pelvis, chest;       // one loop, a few numbers for each moment
        }

        public Gait[] gaits;
    }

    /// <summary>
    /// How a real person walks, jogs and sprints (Resources/Data/moves.json). Lengths are in leg lengths and angles in degrees.
    /// A mix says how much of each of the three to use, adding up to 1.
    /// </summary>
    public static class Moves
    {
        static MovesFile.Gait[] gaits;

        public static MovesFile.Gait[] Gaits => gaits ??= JsonUtility.FromJson<MovesFile>(Resources.Load<TextAsset>("Data/moves").text).gaits;

        /// <summary>One value, mixed for this speed. at: 0..1 through the loop.</summary>
        public static Vector3 Get(Func<MovesFile.Gait, float[]> what, float at, Vector3 mix)
        {
            var sum = Vector3.zero;
            for (var i = 0; i < 3; i++)
                if (mix[i] >= 0.001f)
                    sum += One(what(Gaits[i]), at) * mix[i];
            return sum;
        }

        static Vector3 One(float[] all, float at)
        {
            var wide = all.Length == 32 ? 1 : 3;            // the heel is one number, the rest are three
            var count = all.Length / wide;
            var x = Mathf.Repeat(at, 1f) * count;
            int a = (int)x % count * wide, b = ((int)x + 1) % count * wide;
            var k = x - Mathf.Floor(x);
            return wide == 1 ? new Vector3(Mathf.Lerp(all[a], all[b], k), 0, 0)
                : Vector3.Lerp(new Vector3(all[a], all[a + 1], all[a + 2]), new Vector3(all[b], all[b + 1], all[b + 2]), k);
        }

    }
}
