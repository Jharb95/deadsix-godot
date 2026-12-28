using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// A pane of glass in The Trenches that can be shot out: a bank teller's window, a shop's, a house's. It's on the layer Layers.Glass, so
    /// people and cars bump into it while bullets and eyes go through. The first bullet leaves a hole with cracks around it, the second
    /// brings the whole pane down. Which panes there are: CityFile.FindWindows. The glass you see is part of a big mesh of the city;
    /// a pane that's gone has its faces taken out of that, the way an emptied shelf has (CityMap.ShowGoods).
    /// </summary>
    public class Pane : MonoBehaviour
    {
        public const int Whole = 0, Cracked = 1, Gone = 2;
        const float Thick = 0.04f;

        /// <summary>A bullet of this computer's cracked a pane or brought it down: the others have to hear. The raid sets this.</summary>
        public static Action<Pane> Told;

        public int state { get; private set; }
        public Vector2 size { get; private set; }               // how wide and how tall
        public Vector3 crackedAt { get; private set; }
        public Vector3 way { get; private set; }                // where the last bullet through it was going
        public Vector3 Middle => transform.position;

        readonly List<(Mesh mesh, int first, int[] faces)> parts = new List<(Mesh, int, int[])>();
        BoxCollider solid;
        GameObject crack;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget() => Told = null;

        public static Pane Make(Transform on, CityFile.Window w, IEnumerable<(Mesh mesh, int first, int[] faces)> parts)
        {
            on.gameObject.layer = Layers.Glass;
            on.SetPositionAndRotation(w.middle, Quaternion.LookRotation(w.normal, Vector3.up));
            var p = on.gameObject.AddComponent<Pane>();
            p.size = new Vector2(w.wide, w.tall);
            p.parts.AddRange(parts);
            p.solid = on.gameObject.AddComponent<BoxCollider>();
            p.solid.size = new Vector3(w.wide, w.tall, Thick);
            return p;
        }

        /// <summary>One of this computer's bullets goes through, at `at`, going `way`.</summary>
        public void Shot(Vector3 at, Vector3 way)
        {
            if (state == Gone)
                return;
            this.way = way;
            if (state == Whole)
                Crack(at, way);
            else
                Shatter(way);
            Told?.Invoke(this);
        }

        /// <summary>A hole, with cracks around it. way: where the bullet was going, so the hole shows on the side it came from.</summary>
        public void Crack(Vector3 at, Vector3 way, bool quiet = false)
        {
            if (state != Whole)
                return;
            state = Cracked;
            var out_ = Vector3.Dot(way, transform.forward) > 0f ? -transform.forward : transform.forward;
            at -= transform.forward * Vector3.Dot(at - Middle, transform.forward);      // on the glass
            crackedAt = at;
            crack = Fx.GlassCrack(at, out_, transform, quiet);
        }

        /// <summary>The pane comes down. atOnce: it was gone before you came, so there's nothing to see or hear.</summary>
        public void Shatter(Vector3 way, bool atOnce = false)
        {
            if (state == Gone)
                return;
            state = Gone;
            solid.enabled = false;
            if (crack)
                Destroy(crack);
            foreach (var (mesh, first, faces) in parts)       // faces without a size aren't drawn
                mesh.SetIndexBufferData(new int[faces.Length], 0, first, faces.Length, UnityEngine.Rendering.MeshUpdateFlags.DontValidateIndices | UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds);
            if (!atOnce)
                Fx.GlassShatter(Middle, transform.forward, size, way);
        }

        static readonly RaycastHit[] hits = new RaycastHit[16];

        /// <summary>Somebody else's bullet, such as a bot's, from here to there: every pane on its way is shot.</summary>
        public static void Along(Vector3 from, Vector3 to)
        {
            var way = to - from;
            var count = Physics.RaycastNonAlloc(from, way.normalized, hits, way.magnitude, 1 << Layers.Glass, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
                if (hits[i].collider.TryGetComponent<Pane>(out var pane))
                    pane.Shot(hits[i].point, way.normalized);
        }
    }
}
