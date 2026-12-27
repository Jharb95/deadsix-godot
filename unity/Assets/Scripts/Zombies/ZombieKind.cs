using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeadSix
{
    [Serializable]
    public class ZombieFile
    {
        [Serializable]
        public class Gait
        {
            public string name;             // Walk_1, Run_2 ...
            public float speed;             // how fast it goes at normal size, in metres a second
            public float[] steps;           // when a foot lands, in seconds
        }

        [Serializable]
        public class Part
        {
            public string bone;
            public string zone;             // head, body or limb
            public float[] points;          // the shape around it, in the bone's own space
            public int[] faces;
        }

        [Serializable]
        public class Kind
        {
            public string kind;
            public float scale;
            public Gait[] gaits;
            public Part[] parts;
        }

        public Kind[] zombies;
    }

    /// <summary>Everything all zombies of one kind share: the model, its animations and the shapes bullets hit.</summary>
    public class ZombieKind
    {
        public string name;
        public float health, pace;                  // times what a normal one has
        public float scale;
        public GameObject model;
        public ZombieFile.Gait[] gaits;
        public ZombieFile.Part[] parts;
        public Mesh[] shapes;                       // one for each part
        public readonly Dictionary<string, AnimationClip> clips = new Dictionary<string, AnimationClip>();

        /// <summary>The names of those, in the same order on every computer: online, an animation travels as its number.</summary>
        public string[] moves;

        static Dictionary<string, ZombieKind> all;

        /// <summary>
        /// In the editor everything static stays from the last time you pressed Play, but the shapes made then are gone.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget() => all = null;

        public static ZombieKind Get(string name)
        {
            if (all == null)
                Load();
            return all[name];
        }

        static void Load()
        {
            all = new Dictionary<string, ZombieKind>();
            foreach (var k in JsonUtility.FromJson<ZombieFile>(Resources.Load<TextAsset>("Data/zombies").text).zombies)
            {
                var z = new ZombieKind { name = k.kind, scale = k.scale, gaits = k.gaits, parts = k.parts, health = 1f, pace = 1f };
                if (k.kind == "brute")
                    (z.health, z.pace) = (1.6f, 0.85f);
                if (k.kind == "runner")
                    (z.health, z.pace) = (0.8f, 1.15f);
                z.model = Resources.Load<GameObject>("Zombies/" + k.kind);
                Limbs.Pieces("Zombies/" + k.kind);
                foreach (var c in Resources.LoadAll<AnimationClip>("Zombies/" + k.kind))
                    z.clips[c.name] = c;
                z.moves = new List<string>(z.clips.Keys).ToArray();
                Array.Sort(z.moves, string.CompareOrdinal);
                z.shapes = new Mesh[k.parts.Length];
                for (var i = 0; i < k.parts.Length; i++)
                    z.shapes[i] = Shape(k.parts[i]);
                all[k.kind] = z;
            }
        }

        public static Mesh Shape(ZombieFile.Part p)
        {
            var points = new Vector3[p.points.Length / 3];
            for (var i = 0; i < points.Length; i++)
                points[i] = Axes.Flip(new Vector3(p.points[i * 3], p.points[i * 3 + 1], p.points[i * 3 + 2]));
            var m = new Mesh { name = p.bone };
            m.vertices = points;
            m.triangles = p.faces;
            m.RecalculateBounds();
            return m;
        }
    }
}
