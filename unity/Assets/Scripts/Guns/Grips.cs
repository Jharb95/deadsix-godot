using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeadSix
{
    /// <summary>One hand: where the wrist is, and how far each finger joint is bent.</summary>
    public struct Hand
    {
        public Place wrist;
        public Quaternion[] fingers;        // 15: thumb to little finger, three joints each

        public Hand(Place wrist, Quaternion[] fingers)
        {
            this.wrist = wrist;
            this.fingers = fingers;
        }

        public Hand Moved(Vector3 by) => new Hand(wrist.Moved(by), fingers);
    }

    [Serializable]
    public class GripFile
    {
        [Serializable]
        public class Pose
        {
            public string which;            // R: right hand, L: left hand on the gun, L_mag: left hand on the magazine; the stim: how the thumb is
            public float[] wrist;           // 3 rows of 4
            public string[] bones;
            public float[] turns;           // 4 for each bone
        }

        [Serializable]
        public class Gun
        {
            public string id;
            public float magLength;
            public Pose[] poses;
        }

        public Gun[] guns;
    }

    [Serializable]
    public class BareFile
    {
        [Serializable]
        public class Gun
        {
            public string id;
            public float[] big, small;      // thumb in, thumb down, and the three joints of the trigger finger: degrees
            public float turn;              // the whole hand, about the grip: degrees
            public float[] about, way;      // a point on that line through the grip, and the way it runs, in the gun's space
        }

        public Gun[] guns;
    }

    /// <summary>
    /// How the hands hold every gun. The numbers were fitted in Blender for the Godot version (tools/soldier/solve_grips.py)
    /// and come along in Resources/Data/grips.json. All of it is in the gun's own space.
    /// </summary>
    public static class Grips
    {
        public const int Joints = 15;

        static Dictionary<string, Hand> hands;
        static readonly Dictionary<string, float> magLengths = new Dictionary<string, float>();

        // Blended hands only live for one frame, so they share a ring of arrays instead of making new ones all the time.
        static readonly Quaternion[][] ring = new Quaternion[64][];
        static int next;

        public static bool Has(string gun, string which)
        {
            Load();
            return hands.ContainsKey(gun + "/" + which);
        }

        public static Hand Get(string gun, string which)
        {
            Load();
            return hands[gun + "/" + which];
        }

        /// <summary>How far down a gun's magazine reaches from its top, in metres.</summary>
        public static float MagLength(string gun)
        {
            Load();
            return magLengths.TryGetValue(gun, out var l) ? l : 0.15f;
        }

        static Dictionary<string, BareFile.Gun> bare;

        /// <summary>
        /// How far a bare hand's thumb and trigger finger turn from the grip to lie on this gun, in degrees (see ArmBones.trigger).
        /// Fitted for the biggest and the smallest hand against the gun's real shape by tools/soldier/bare_hands.py, and comes
        /// along in Resources/Data/bare_hands.json. big: 0 for the smallest hand, 1 for the biggest. turned: the whole hand's grip, turned
        /// about the gun's grip, in the gun's space (a pistol's: so the forearm runs back along the gun). False for a gun it doesn't know.
        /// </summary>
        public static bool Bare(string gun, float big, out Vector2 thumb, out Vector3 hook, out Place turned)
        {
            if (bare == null)
            {
                bare = new Dictionary<string, BareFile.Gun>();
                var text = Resources.Load<TextAsset>("Data/bare_hands");
                if (text != null)
                    foreach (var g in JsonUtility.FromJson<BareFile>(text.text).guns)
                        bare[g.id] = g;
            }
            thumb = Vector2.zero;
            hook = Vector3.zero;
            turned = Place.Zero;
            if (gun == null || !bare.TryGetValue(gun, out var b))
                return false;
            float At(int i) => Mathf.Lerp(b.small[i], b.big[i], big);
            thumb = new Vector2(At(0), At(1));
            hook = new Vector3(At(2), At(3), At(4));
            if (b.turn != 0f && b.about != null && b.way != null && b.about.Length == 3 && b.way.Length == 3)
            {
                var about = new Vector3(b.about[0], b.about[1], b.about[2]);
                var turn = Calc.About(new Vector3(b.way[0], b.way[1], b.way[2]).normalized, b.turn * Mathf.Deg2Rad);
                turned = new Place(about - turn * about, turn);
            }
            return true;
        }

        static void Load()
        {
            if (hands == null)
                Fill(JsonUtility.FromJson<GripFile>(Resources.Load<TextAsset>("Data/grips").text));
        }

        public static void Fill(GripFile file)
        {
            hands = new Dictionary<string, Hand>();
            foreach (var gun in file.guns)
            {
                magLengths[gun.id] = gun.magLength;
                foreach (var p in gun.poses)
                {
                    var w = p.wrist;
                    var turn = Calc.FromAxes(new Vector3(w[0], w[4], w[8]), new Vector3(w[1], w[5], w[9]), new Vector3(w[2], w[6], w[10]));
                    var fingers = new Quaternion[Joints];
                    for (var i = 0; i < Joints; i++)
                        fingers[i] = Quaternion.identity;
                    for (var i = 0; i < p.bones.Length; i++)
                        fingers[Joint(p.bones[i])] = Calc.Unit(new Quaternion(p.turns[i * 4], p.turns[i * 4 + 1], p.turns[i * 4 + 2], p.turns[i * 4 + 3]));
                    hands[gun.id + "/" + p.which] = new Hand(new Place(new Vector3(w[3], w[7], w[11]), turn), fingers);
                }
                if (gun.id == "knife")
                    hands["knife/L"] = OtherHand(hands["knife/R"]);
            }
        }

        // how much further the thumb joints bend when the knife is in the left hand, in radians
        static readonly Vector3[] thumbCloses = { new Vector3(0, 0, -0.25f), new Vector3(0, 0, -0.75f), new Vector3(0, 0, -0.7f) };

        /// <summary>
        /// The knife in the left hand, blade out of the bottom of the fist: exactly the right hand's grip, mirrored end for end
        /// along the handle. Left bones are mirrored too, except that their z runs the other way.
        /// </summary>
        static Hand OtherHand(Hand right)
        {
            Quaternion Mirror(Quaternion q) => new Quaternion(-q.x, -q.y, q.z, q.w);
            var fingers = Array.ConvertAll(right.fingers, Mirror);
            // the forefinger and thumb rested on the guard; at this end they close round the handle
            for (var i = 0; i < 3; i++)
            {
                fingers[3 + i] = fingers[6 + i];
                fingers[i] *= Calc.Turn(thumbCloses[i]);
            }
            var at = right.wrist.at;
            return new Hand(new Place(new Vector3(at.x, at.y, 2f * KnifeMoves.Handle - at.z), Mirror(right.wrist.turn)), fingers);
        }

        /// <summary>"finger2-3.L" is the third joint of the second finger: number 5.</summary>
        public static int Joint(string bone) => (bone[6] - '1') * 3 + (bone[8] - '1');

        /// <summary>Between two hands. `open` relaxes the fingers on the way (0..1).</summary>
        public static Hand Blend(Hand a, Hand b, float k, float open = 0f) =>
            new Hand(Place.Between(a.wrist, b.wrist, k), Fingers(a.fingers, b.fingers, k, open));

        public static Quaternion[] Fingers(Quaternion[] a, Quaternion[] b, float k, float open)
        {
            var to = ring[next] ??= new Quaternion[Joints];
            next = (next + 1) % ring.Length;
            for (var i = 0; i < Joints; i++)
            {
                var q = Quaternion.Slerp(a[i], b[i], k);
                to[i] = open > 0f ? Quaternion.Slerp(q, Quaternion.identity, open) : q;
            }
            return to;
        }

        public static Quaternion[] Open(Quaternion[] a, float by) => Fingers(a, a, 0f, by);
    }
}
