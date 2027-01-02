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
            public float[] knee;                // the way the thigh points: only the runs have it
        }

        public Gait[] gaits;
    }

    /// <summary>
    /// How a person walks, jogs and sprints. Lengths are in leg lengths and angles in degrees. A mix says how much of each of
    /// the three to use, adding up to 1. There are two sets:
    ///   Gaits  a real person measured in a lab (Resources/Data/moves.json): plain and upright. Used going backwards and
    ///          sideways, and crouched, because it looks right in any direction.
    ///   Runs   running FORWARD as it's animated for games (Resources/Data/runs.json, from a public domain animation
    ///          library, see tools/soldier/pick_runs.py): leaning in, knees driving up, arms pumping. Its pelvis and chest
    ///          are the whole turn from standing straight (nod forward, turn left, tilt), lean included.
    /// </summary>
    public static class Moves
    {
        static MovesFile.Gait[] gaits, runs;

        public static MovesFile.Gait[] Gaits => gaits ??= Read("Data/moves");

        public static MovesFile.Gait[] Runs => runs ??= Read("Data/runs");

        static MovesFile.Gait[] Read(string file) => JsonUtility.FromJson<MovesFile>(Resources.Load<TextAsset>(file).text).gaits;

        /// <summary>One value, mixed for this speed. at: 0..1 through the loop.</summary>
        public static Vector3 Get(Func<MovesFile.Gait, float[]> what, float at, Vector3 mix) => Get(Gaits, what, at, mix);

        public static Vector3 Get(MovesFile.Gait[] set, Func<MovesFile.Gait, float[]> what, float at, Vector3 mix)
        {
            var sum = Vector3.zero;
            for (var i = 0; i < 3; i++)
                if (mix[i] >= 0.001f)
                    sum += One(what(set[i]), at) * mix[i];
            return sum;
        }

        /// <summary>Metres that one loop of this mix covers as it was recorded, for legs this long.</summary>
        public static float Loop(MovesFile.Gait[] set, Vector3 mix, float leg)
        {
            var per = 0f;
            for (var i = 0; i < 3; i++)
                per += mix[i] / (set[i].stride * leg);
            return 1f / per;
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
