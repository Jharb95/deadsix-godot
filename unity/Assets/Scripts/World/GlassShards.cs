using System.Collections.Generic;
using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// The pieces of a pane that was shot out: they leave the frame the way the bullet went, turn over as they fall, and lie flat where
    /// they land, for a while. Every computer rolls its own. Made by Fx.GlassShatter.
    /// </summary>
    public class GlassShards : MonoBehaviour
    {
        const float Falls = 9.8f, Stops = 5f, Stays = 45f;              // metres a second, each second; seconds
        const float Each = 45f;                                         // pieces for a square metre of glass
        const int Fewest = 16, Most = 80;

        class Shard
        {
            public Transform t;
            public Vector3 speed, spin;
            public float size, lift;
            public bool lies;
        }

        readonly List<Shard> shards = new List<Shard>();
        Mesh[] meshes;                                                  // made here, so taken away here
        float t;

        /// <summary>normal: out of the pane. along: the side of it the bullet came out of.</summary>
        public static GlassShards Throw(Transform parent, Vector3 middle, Vector3 normal, Vector2 size, Vector3 along)
        {
            var go = new GameObject("Glass shards");
            go.transform.SetParent(parent, false);
            var all = go.AddComponent<GlassShards>();
            var shapes = all.meshes = new Mesh[4];
            var dice = new System.Random(5);
            for (var i = 0; i < shapes.Length; i++)
            {
                // long and pointed, the way a pane breaks
                float Roll() => (float)dice.NextDouble();
                var mesh = shapes[i] = new Mesh { name = "Shard" };
                mesh.vertices = new[] { new Vector3(-0.5f, -0.2f - Roll() * 0.25f, 0f), new Vector3(0.5f, -0.1f + Roll() * 0.3f, 0f), new Vector3(-0.3f + Roll() * 0.5f, 0.2f + Roll() * 0.3f, 0f) };
                mesh.triangles = new[] { 0, 1, 2 };
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
            }
            var right = Vector3.Cross(Vector3.up, normal);
            right = right.sqrMagnitude < 0.01f ? Vector3.right : right.normalized;
            var up = Vector3.Cross(normal, right);
            var flat = Quaternion.LookRotation(normal, up);
            var count = Mathf.Clamp(Mathf.RoundToInt(size.x * size.y * Each), Fewest, Most);
            for (var i = 0; i < count; i++)
            {
                var one = new GameObject("Shard", typeof(MeshFilter), typeof(MeshRenderer));
                one.transform.SetParent(go.transform, false);
                one.GetComponent<MeshFilter>().sharedMesh = shapes[i % shapes.Length];
                var r = one.GetComponent<MeshRenderer>();
                r.sharedMaterial = Looks.Shard;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                var big = Random.Range(0.05f, 0.14f) * (i % 6 == 0 ? 1.9f : 1f);
                one.transform.localScale = new Vector3(big, big * Random.Range(0.5f, 1f), 1f);
                one.transform.SetPositionAndRotation(middle + right * (Random.Range(-0.48f, 0.48f) * size.x) + up * (Random.Range(-0.48f, 0.48f) * size.y), flat * Quaternion.Euler(0, 0, Random.value * 360f));
                var back = i % 7 == 3;                                  // a few come back at you
                var speed = along * (back ? -Random.Range(0.3f, 1.2f) : Random.Range(0.3f, 3.2f)) + right * Random.Range(-0.6f, 0.6f) + up * Random.Range(-0.3f, 0.8f);
                all.shards.Add(new Shard { t = one.transform, speed = speed, spin = Random.onUnitSphere * Random.Range(120f, 700f), size = big, lift = 0.004f + i * 0.0003f });
            }
            Destroy(go, Stays);
            return all;
        }

        void Update()
        {
            var dt = Mathf.Min(Time.deltaTime, 0.05f);
            t += dt;
            foreach (var s in shards)
            {
                if (s.lies)
                    continue;
                s.speed += Vector3.down * (Falls * dt);
                var step = s.speed * dt;
                if (Physics.Raycast(s.t.position, step.normalized, out var hit, step.magnitude + 0.02f, 1 << Layers.World, QueryTriggerInteraction.Ignore))
                {
                    s.speed = Vector3.Reflect(s.speed, hit.normal) * 0.22f;
                    s.spin *= 0.4f;
                    s.t.position = hit.point + hit.normal * 0.02f;
                    if (hit.normal.y > 0.6f && s.speed.magnitude < 1.1f)
                    {
                        // flat on the ground, and no two in the same plane: those would flicker
                        s.lies = true;
                        s.t.rotation = Quaternion.FromToRotation(s.t.forward, hit.normal) * s.t.rotation;
                        s.t.position = hit.point + hit.normal * s.lift;
                    }
                    continue;
                }
                s.t.position += step;
                s.t.Rotate(s.spin * dt, Space.World);
            }
            if (t < Stops)
                return;
            foreach (var s in shards)
                if (!s.lies)
                    s.t.gameObject.SetActive(false);                    // fell out of the world, or is still bouncing down some stairs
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
