using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// The tiles in Downtown's shops lie two centimetres above what you walk on, so everybody's soles and every bullet hole
    /// were under them. This makes such thin floors solid. It works on the scene that is open, whoever built it.
    /// </summary>
    public static class Floors
    {
        const float Thin = 0.1f, Wide = 2f, Least = 0.003f, Most = 0.06f;       // metres: what's a floor, and how far above the solid ground

        /// <summary>Gives back how many floors it changed. Doing it again changes nothing.</summary>
        public static int Fix()
        {
            Physics.SyncTransforms();
            var changed = 0;
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
            {
                var b = r.bounds;
                if (b.size.y > Thin || b.size.x < Wide || b.size.z < Wide || Vector3.Angle(r.transform.up, Vector3.up) > 1f || r.GetComponent<Collider>())
                    continue;
                var filter = r.GetComponent<MeshFilter>();
                var mesh = filter ? filter.sharedMesh : null;
                if (!mesh || mesh.vertexCount != 24 || !JustAbove(b))
                    continue;                                               // not a plain box, or already good
                var solid = r.gameObject.AddComponent<BoxCollider>();
                solid.center = mesh.bounds.center;
                solid.size = mesh.bounds.size;
                changed++;
            }
            return changed;
        }

        /// <summary>Is there solid ground right under it? Something may stand on it, so look in a few places.</summary>
        static bool JustAbove(Bounds b)
        {
            for (var i = 0; i < 5; i++)
            {
                var side = i == 0 ? Vector3.zero : new Vector3(i % 2 == 0 ? 0.3f : -0.3f, 0, i > 2 ? 0.3f : -0.3f);
                var from = new Vector3(b.center.x + side.x * b.size.x, b.max.y + 0.3f, b.center.z + side.z * b.size.z);
                if (!Physics.Raycast(from, Vector3.down, out var hit, 0.3f + Most, 1 << Layers.World))
                    continue;
                var gap = b.max.y - hit.point.y;
                if (gap > Least)
                    return true;
            }
            return false;
        }
    }
}
