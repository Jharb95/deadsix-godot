using System.Collections.Generic;
using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// Two walls that meet in a corner both fill it, so there their bricks lie in exactly the same place, and the graphics card
    /// can't decide which of the two to show: the corner flickers. This makes one of the two a few millimetres smaller, which
    /// nobody can see. It works on the scene that is open, whoever built it, so walls you put there by hand are fine too.
    /// </summary>
    public static class Corners
    {
        const float Less = 0.004f, Same = 0.002f;       // how much smaller, and what counts as the same place, in metres

        /// <summary>Gives back how many walls it changed. Doing it again changes nothing.</summary>
        public static int Fix()
        {
            List<Renderer> across = new List<Renderer>(), along = new List<Renderer>();
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
            {
                if (!Straight(r.transform))
                    continue;
                var filter = r.GetComponent<MeshFilter>();
                var mesh = filter ? filter.sharedMesh : null;
                if (!mesh || mesh.vertexCount != 24)
                    continue;                                               // not a plain box
                var s = r.bounds.size;
                if (s.y > 1f && Mathf.Min(s.x, s.z) < 0.6f)
                    (s.x > s.z ? across : along).Add(r);
            }
            var changed = 0;
            foreach (var wall in along)
            {
                var b = wall.bounds;
                float low = 0f, high = 0f;
                var meets = false;
                foreach (var other in across)
                {
                    var o = other.bounds;
                    var touch = b.min.x < o.max.x && b.max.x > o.min.x && b.min.y < o.max.y && b.max.y > o.min.y &&
                        b.min.z < o.max.z && b.max.z > o.min.z;
                    if (!touch)
                        continue;
                    var ends = (low: Near(b.min.z, o.min.z), high: Near(b.max.z, o.max.z));
                    if (!ends.low && !ends.high && !Near(b.min.x, o.min.x) && !Near(b.max.x, o.max.x))
                        continue;
                    meets = true;
                    if (ends.low)
                        low = Less;
                    if (ends.high)
                        high = Less;
                }
                if (!meets)
                    continue;
                var t = wall.transform;
                var smaller = new Vector3((b.size.x - Less * 2f) / b.size.x, 1f, (b.size.z - low - high) / b.size.z);
                // which of the wall's own directions those are depends on how it's turned
                var turn = Quaternion.Inverse(t.rotation);
                Vector3 x = turn * Vector3.right, z = turn * Vector3.forward;
                var size = t.localScale;
                for (var i = 0; i < 3; i++)
                    size[i] *= Mathf.Abs(x[i]) > 0.5f ? smaller.x : Mathf.Abs(z[i]) > 0.5f ? smaller.z : 1f;
                var middle = b.center;
                t.localScale = size;
                t.position += middle + Vector3.forward * (low - high) * 0.5f - wall.bounds.center;
                changed++;
            }
            return changed;
        }

        static bool Near(float a, float b) => Mathf.Abs(a - b) < Same;

        /// <summary>Turned by a quarter, a half or not at all.</summary>
        static bool Straight(Transform t)
        {
            Vector3 x = t.right, y = t.up;
            return Mathf.Max(Mathf.Abs(x.x), Mathf.Abs(x.y), Mathf.Abs(x.z)) > 0.9999f &&
                Mathf.Max(Mathf.Abs(y.x), Mathf.Abs(y.y), Mathf.Abs(y.z)) > 0.9999f;
        }
    }
}
