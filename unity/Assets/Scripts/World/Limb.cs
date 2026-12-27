using System.Collections.Generic;
using UnityEngine;

namespace DeadSix
{
    /// <summary>What can be shot off. The numbers are in the names of the pieces that tools/gore/build.py makes, and they travel online.</summary>
    public enum Limb { None, Head, ArmL, ArmR, ForearmL, ForearmR, LegL, LegR, ShinL, ShinR }

    public static class Limbs
    {
        /// <summary>Where it comes off: in this bone, that far (0..1) towards the other. The same as CUTS in tools/gore/build.py.</summary>
        public static (string bone, string end, float share) Cut(Limb limb)
        {
            var side = (int)limb % 2 == 0 ? ".L" : ".R";
            return limb switch
            {
                Limb.Head => ("neck02", "head", 0.15f),
                Limb.ArmL or Limb.ArmR => ("upperarm01" + side, "lowerarm01" + side, 0.6f),
                Limb.ForearmL or Limb.ForearmR => ("lowerarm01" + side, "wrist" + side, 0.42f),
                Limb.LegL or Limb.LegR => ("upperleg01" + side, "lowerleg01" + side, 0.52f),
                _ => ("lowerleg01" + side, "foot" + side, 0.38f),
            };
        }

        /// <summary>The arm and the leg take their lower half along.</summary>
        public static bool Takes(Limb limb, int piece) => piece == (int)limb || piece == (int)limb + 2 && limb is (Limb.ArmL or Limb.ArmR or Limb.LegL or Limb.LegR);

        /// <summary>Which one a bullet hits, by the bone that shape hangs on. A hit in the chest or the belly takes nothing off.</summary>
        public static Limb Of(string bone)
        {
            var right = bone.EndsWith(".R") ? 1 : 0;
            if (bone == "head" || bone == "neck02")
                return Limb.Head;
            if (bone.StartsWith("upperarm"))
                return Limb.ArmL + right;
            if (bone.StartsWith("lowerarm") || bone.StartsWith("wrist"))
                return Limb.ForearmL + right;
            if (bone.StartsWith("upperleg"))
                return Limb.LegL + right;
            return bone.StartsWith("lowerleg") || bone.StartsWith("foot") ? Limb.ShinL + right : Limb.None;
        }

        /// <summary>
        /// For computer players, whose bullets don't hit shapes. off: from the middle of the chest, in metres. tall: how high the chest is
        /// above the ground. right: the way the victim's right hand is.
        /// </summary>
        public static Limb At(Vector3 off, float tall, Vector3 right, bool head)
        {
            if (head)
                return Limb.Head;
            var side = Vector3.Dot(off, right);
            var r = side > 0f ? 1 : 0;
            if (off.y < -tall * 0.62f)
                return Limb.ShinL + r;
            if (off.y < -tall * 0.27f)
                return Limb.LegL + r;
            if (Mathf.Abs(side) < 0.15f)
                return Limb.None;
            return (off.y < -tall * 0.08f ? Limb.ForearmL : Limb.ArmL) + r;
        }

        /// <summary>For teammates against zombies: they aim at the middle, and hit something else now and then.</summary>
        public static Limb Random(bool head) => head ? Limb.Head : UnityEngine.Random.value < 0.4f ? Limb.None : (Limb)UnityEngine.Random.Range(2, 10);

        // ---------------------------------------------------------------- the pieces
        static readonly Dictionary<string, GameObject> pieces = new Dictionary<string, GameObject>();

        /// <summary>The model in pieces, or null if it has none. Ask for it when somebody appears: loading it when they die would be felt.</summary>
        public static GameObject Pieces(string path)
        {
            if (!pieces.TryGetValue(path, out var p) || !p)
                pieces[path] = p = Resources.Load<GameObject>(path + "_parts");
            return p;
        }
    }
}
