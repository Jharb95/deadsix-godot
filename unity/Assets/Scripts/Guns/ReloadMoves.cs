using System.Collections.Generic;
using UnityEngine;

namespace DeadSix
{
    /// <summary>Everything that moves during a reload, at one moment. All in the gun's own space.</summary>
    public class ReloadPose
    {
        public Hand left, right;
        public Vector3 mag;                 // how far the magazine has moved
        public bool magSeen = true;
        public float bolt;                  // how far the bolt is back, in metres
        public float pump;                  // 0..1
        public bool shellSeen;
        public Place shell;                 // the shell in the hand
        public float lifter;                // how far the flap over the loading port is turned up
    }

    /// <summary>
    /// What the hands, the magazine and the bolt do during a reload.
    ///
    /// The old magazine is pulled out and let go: it falls and is gone (DroppedMag). The hand then goes to
    /// a pouch and comes back with a full one. If the gun was shot empty, the bolt or slide is worked at the
    /// end. Times are shares of the whole reload; the sounds in PlayerGuns use the same.
    /// </summary>
    public static class ReloadMoves
    {
        public const float ReachMag = 0.17f;    // hand is on the magazine
        public const float Out = 0.20f;         // it unclips
        public const float Drop = 0.31f;        // let go of the old one
        public const float Fresh = 0.45f;       // a full one is in the hand
        public const float AtGun = 0.585f;      // its top is at the gun
        public const float In = 0.635f;         // it clicks in
        public const float Rack = 0.80f;        // the bolt starts back
        public const float Racked = 0.86f;      // and is let go

        enum With { Right, Left, Thumb }        // Thumb: the slide is let go with a thumb of the hand that holds the pistol

        /// <summary>
        /// Working the bolt. at: where the wrist is. turn: how the hand is turned from the way it holds the grip or the
        /// magazine, in degrees. back: how far the bolt goes. slap: the hand only hits the release button.
        /// </summary>
        class Bolt
        {
            public With with;
            public Vector3 at;
            public float turn, back;
            public bool slap;
        }

        static readonly Dictionary<string, Bolt> bolts = new Dictionary<string, Bolt>
        {
            ["ak47"] = new Bolt { with = With.Right, at = new Vector3(0.105f, -0.035f, 0.03f), turn = -25, back = 0.075f },
            ["rpk"] = new Bolt { with = With.Right, at = new Vector3(0.105f, -0.035f, 0.03f), turn = -25, back = 0.075f },
            ["saiga"] = new Bolt { with = With.Right, at = new Vector3(0.105f, -0.035f, 0.03f), turn = -25, back = 0.075f },
            ["svd"] = new Bolt { with = With.Right, at = new Vector3(0.105f, -0.035f, -0.01f), turn = -25, back = 0.075f },
            ["barrett"] = new Bolt { with = With.Right, at = new Vector3(0.125f, -0.035f, -0.05f), turn = -25, back = 0.09f },
            ["mp5"] = new Bolt { with = With.Left, at = new Vector3(-0.085f, -0.03f, -0.17f), turn = -20, back = 0.07f },
            ["scar"] = new Bolt { with = With.Left, at = new Vector3(-0.095f, -0.05f, -0.06f), turn = -20, back = 0.07f },
            ["uzi"] = new Bolt { with = With.Left, at = new Vector3(-0.08f, 0.03f, 0.09f), turn = -60, back = 0.05f },
            ["aa12"] = new Bolt { with = With.Left, at = new Vector3(-0.08f, 0.05f, -0.03f), turn = -60, back = 0.07f },
            ["m4"] = new Bolt { with = With.Left, at = new Vector3(-0.095f, -0.05f, 0.03f), turn = -10, back = 0.034f, slap = true },
            ["glock"] = new Bolt { with = With.Thumb, back = 0.034f },
            ["jericho"] = new Bolt { with = With.Thumb, back = 0.034f },
        };

        // the bolt stays back after the last shot
        static readonly HashSet<string> locksOpen = new HashSet<string> { "glock", "jericho", "m4", "scar", "svd", "barrett" };
        // these load through the grip, so the magazine slides out along it
        static readonly HashSet<string> magInGrip = new HashSet<string> { "glock", "jericho", "uzi" };

        /// <summary>How far back the bolt stays when the gun is empty; 0 if it doesn't stay.</summary>
        public static float LockedBack(string id) => locksOpen.Contains(id) ? bolts[id].back : 0f;

        public static bool MagInGrip(string id) => magInGrip.Contains(id);

        /// <summary>The gun tips over while you reload.</summary>
        public static float Tilt(float t) => Calc.Smooth(0f, 0.18f, t) * (1f - Calc.Smooth(0.80f, 1f, t));

        /// <summary>
        /// The gun jolts when the magazine is torn out, pushed in, and when the bolt slams home.
        /// x: up, y: back towards you, in metres.
        /// </summary>
        public static Vector2 Jolt(float t, bool empty) => new Vector2(
            -0.010f * Calc.Bump(t, Out, 0.08f) + 0.014f * Calc.Bump(t, In - 0.02f, 0.07f),
            empty ? 0.014f * Calc.Bump(t, Rack, 0.07f) - 0.010f * Calc.Bump(t, Racked, 0.05f) : 0f);

        /// <summary>
        /// Everything at moment t (0..1) of a reload.
        /// left: where the left hand comes from and goes back to. way: which way the magazine comes out.
        /// pouch: where the left wrist goes for a full magazine. empty: the gun was shot dry.
        /// </summary>
        public static void At(ReloadPose to, string id, Hand left, Vector3 way, float t, bool empty, Vector3 pouch)
        {
            var right = Grips.Get(id, "R");
            to.left = left;
            to.right = right;
            to.mag = Vector3.zero;
            to.magSeen = true;
            to.bolt = to.pump = to.lifter = 0f;
            to.shellSeen = false;
            if (!Grips.Has(id, "L_mag"))
            {
                ShellReload.Pose(to, left, t, pouch);
                return;
            }
            var mag = Grips.Get(id, "L_mag");
            var toPouch = pouch - mag.wrist.at;
            var clear = Grips.MagLength(id) * 0.55f + 0.02f;
            var off = way * (clear * Calc.Smooth(Out, Drop, t));
            off = Vector3.Lerp(off, toPouch, Calc.Smooth(Drop, Fresh - 0.02f, t));
            off = Vector3.Lerp(off, way * clear, Calc.Smooth(Fresh, AtGun, t));
            off = Vector3.Lerp(off, Vector3.zero, Calc.Smooth(AtGun, In, t));
            off -= way * (0.006f * Calc.Bump(t, In, 0.05f));        // a last push, to be sure it's in
            to.magSeen = t < Drop || t >= Fresh;
            if (to.magSeen)
                to.mag = off;
            var open = Calc.Smooth(Drop - 0.015f, Drop + 0.03f, t) * (1f - Calc.Smooth(Fresh - 0.04f, Fresh, t));
            var held = Grips.Blend(mag, mag, 0f, open * 0.7f).Moved(off);

            bolts.TryGetValue(id, out var b);
            var racks = empty && b != null && b.with != With.Thumb;
            var withLeft = racks && b.with == With.Left;
            var there = Calc.Smooth(0.03f, ReachMag, t);
            if (!withLeft)
                there *= 1f - Calc.Smooth(0.68f, id == "glock" || id == "jericho" ? 0.83f : 0.88f, t);
            var arc = Mathf.Sin(there * Mathf.PI);
            to.left = Grips.Blend(left, held, there, arc * 0.5f).Moved(new Vector3(-0.045f, -0.035f, 0f) * arc);
            if (empty && locksOpen.Contains(id))
                to.bolt = b.back * (racks ? 1f : 1f - Calc.Smooth(0.84f, 0.855f, t));
            if (!racks)
                return;

            // working the bolt
            var pull = Calc.Smooth(Rack, Rack + 0.045f, t);
            var letGo = Calc.Smooth(Racked, Racked + 0.015f, t);
            var usual = withLeft ? mag : right;
            var turn = Calc.About(new Vector3(0, 0, 1), b.turn * Mathf.Deg2Rad * (withLeft ? 1f : -1f));
            var spot = b.at;
            if (b.slap)
            {
                to.bolt = b.back * (1f - Calc.Smooth(0.835f, 0.85f, t));
                spot.x -= 0.05f * (1f - Calc.Smooth(0.80f, 0.838f, t)) + 0.04f * Calc.Smooth(0.85f, 0.88f, t);
            }
            else
            {
                to.bolt = Mathf.Max(to.bolt, b.back * pull) * (1f - letGo);
                spot.z += b.back * pull * (1f - letGo * 0.25f);
            }
            var onBolt = new Hand(new Place(spot, turn * usual.wrist.turn), usual.fingers);
            var go = Calc.Smooth(0.66f, Rack - 0.015f, t);
            var home = Calc.Smooth(Racked + 0.015f, 0.985f, t);
            if (withLeft)
            {
                if (go <= 0f)
                    return;
                arc = Mathf.Sin(go * Mathf.PI);
                var reaching = Grips.Blend(held, onBolt, go, arc * 0.6f).Moved(new Vector3(-0.05f, -0.02f, 0f) * arc);
                arc = Mathf.Sin(home * Mathf.PI);
                to.left = Grips.Blend(reaching, left, home, arc * 0.5f).Moved(new Vector3(-0.05f, -0.03f, 0f) * arc);
            }
            else
            {
                var on = go * (1f - home);
                arc = Mathf.Sin(on * Mathf.PI);
                to.right = Grips.Blend(right, onBolt, on, arc * 0.5f).Moved(new Vector3(0.045f, 0f, 0f) * arc);
            }
        }
    }
}
