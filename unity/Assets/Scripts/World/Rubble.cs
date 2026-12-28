using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace DeadSix
{
    /// <summary>Slabs of stone and torn steel that fly out of a blast, bounce, and stay lying where they stop. Every computer rolls its own.</summary>
    public class Rubble : MonoBehaviour
    {
        const float Falls = 9.8f, Stops = 14f;                          // metres a second, each second; seconds

        class Stone
        {
            public Transform t;
            public Vector3 speed, spin;
            public float size;
            public bool lies;
        }

        readonly List<Stone> stones = new List<Stone>();
        Mesh[] meshes;                                                  // made here, so taken away here
        float t;

        /// <summary>each: where the next one starts and how fast it goes, both in the world.</summary>
        public static Rubble Throw(Transform parent, int count, Func<(Vector3 at, Vector3 speed)> each)
        {
            var go = new GameObject("Rubble");
            go.transform.SetParent(parent, false);
            var all = go.AddComponent<Rubble>();
            var looks = new[] { Looks.Solid(new Color(0.52f, 0.48f, 0.41f), 0f, 0.08f), Looks.Solid(new Color(0.34f, 0.335f, 0.325f), 0f, 0.05f), Looks.Solid(new Color(0.13f, 0.13f, 0.135f), 0.8f, 0.35f) };
            var shapes = all.meshes = new Mesh[4];
            for (var i = 0; i < shapes.Length; i++)
                shapes[i] = Shapes.Lump(1f, 40 + i);
            for (var i = 0; i < count; i++)
            {
                var steel = i % 5 == 4;
                var one = new GameObject("Stone", typeof(MeshFilter), typeof(MeshRenderer));
                one.transform.SetParent(go.transform, false);
                one.GetComponent<MeshFilter>().sharedMesh = shapes[i % shapes.Length];
                var r = one.GetComponent<MeshRenderer>();
                r.sharedMaterial = looks[steel ? 2 : i % 2];
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var size = Random.Range(0.025f, 0.075f) * (i % 6 == 0 ? 1.8f : 1f);
                one.transform.localScale = steel ? new Vector3(size * 1.5f, size * 0.16f, size) : new Vector3(size, size * Random.Range(0.45f, 0.8f), size * Random.Range(0.7f, 1.2f));
                var (at, speed) = each();
                one.transform.SetPositionAndRotation(at, Random.rotation);
                all.stones.Add(new Stone { t = one.transform, speed = speed, spin = Random.onUnitSphere * Random.Range(200f, 900f), size = size });
            }
            return all;
        }

        void Update()
        {
            var dt = Mathf.Min(Time.deltaTime, 0.05f);
            t += dt;
            foreach (var s in stones)
            {
                if (s.lies)
                    continue;
                s.speed += Vector3.down * (Falls * dt);
                var step = s.speed * dt;
                if (Physics.Raycast(s.t.position, step.normalized, out var hit, step.magnitude + s.size * 0.4f, 1 << Layers.World, QueryTriggerInteraction.Ignore))
                {
                    s.t.position = hit.point + hit.normal * (s.size * 0.4f);
                    s.speed = Vector3.Reflect(s.speed, hit.normal) * 0.32f;
                    s.spin *= 0.45f;
                    if (hit.normal.y > 0.6f && s.speed.magnitude < 0.9f)
                    {
                        s.lies = true;
                        s.t.rotation = Quaternion.FromToRotation(s.t.up, hit.normal) * s.t.rotation;       // on its flat side
                        s.t.position = hit.point + hit.normal * (s.size * 0.3f);
                    }
                    continue;
                }
                s.t.position += step;
                s.t.Rotate(s.spin * dt, Space.World);
            }
            if (t > Stops)
                enabled = false;
        }

        void OnDestroy()
        {
            if (meshes != null)
                foreach (var m in meshes)
                    Destroy(m);
        }
    }
}
