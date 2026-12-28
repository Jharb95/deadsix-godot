using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DeadSix
{
    /// <summary>The materials and little pictures that are made in code, each the first time it's needed.</summary>
    public static class Looks
    {
        static readonly Dictionary<string, Material> made = new Dictionary<string, Material>();

        static Material Once(string name, Func<Material> make)
        {
            if (!made.TryGetValue(name, out var m) || !m)
                made[name] = m = make();
            return m;
        }

        public static Shader Shader(string name) => Resources.Load<Shader>("Shaders/" + name);

        public static Material RedDot(bool ring) => Once("dot" + ring, () =>
        {
            var m = new Material(Shader("RedDot"));
            m.SetFloat("_Ring", ring ? 1f : 0f);
            return m;
        });

        public static Material Flash => Once("flash", () => Make("Glow", new Color(1.6f, 1.44f, 1.1f), Picture(64, (u, v) =>
        {
            var r = Mathf.Sqrt(u * u + v * v);
            var star = Mathf.Pow(Mathf.Abs(Mathf.Cos(Mathf.Atan2(v, u) * 3f)), 8f) * Mathf.Max(1f - r, 0f);
            var i = Mathf.Clamp01(Mathf.Clamp01(1f - r * 2.2f) + star * 1.5f);
            return new Color(1f, 0.85f * i + 0.15f, 0.45f * i, i);
        })));

        public static Material Tracer => Once("tracer", () => Make("Glow", new Color(1.6f, 1.2f, 0.65f, 0.55f), Texture2D.whiteTexture));
        public static Material Spark => Once("spark", () => Make("Glow", new Color(2.5f, 2.2f, 1.8f), SoftDot()));
        public static Material Dust => Once("dust", () => Make("Stain", Color.white, SoftDot()));

        /// <summary>A puff of smoke that can be seen at night: round, with cloudy edges.</summary>
        public static Material Smoke => Once("smoke", () =>
        {
            var m = Make("Stain", Color.white, Picture(96, (u, v) =>
            {
                var r = Mathf.Sqrt(u * u + v * v);
                var cloud = Mathf.PerlinNoise(u * 2.2f + 7f, v * 2.2f + 7f) * 0.7f + Mathf.PerlinNoise(u * 5f + 40f, v * 5f + 40f) * 0.3f - 0.5f;
                var c = Mathf.Clamp01(0.8f + cloud * 0.6f);
                return new Color(c, c, c, Mathf.Clamp01((1f - r) * 1.7f + cloud * 1.2f - 0.12f) * Mathf.SmoothStep(0f, 1f, (1f - r) / 0.28f));
            }));
            m.SetFloat("_Lit", 0f);
            return m;
        });

        static float Clouds(float x, float y) => Mathf.PerlinNoise(x, y) * 0.55f + Mathf.PerlinNoise(x * 2.1f + 31f, y * 2.1f + 17f) * 0.3f + Mathf.PerlinNoise(x * 4.3f + 73f, y * 4.3f + 51f) * 0.15f;

        /// <summary>A ball of fire: torn tongues, brightest where it's thickest.</summary>
        public static Material Fire => Once("fire", () => Make("Glow", new Color(1.4f, 0.64f, 0.24f), Picture(128, (u, v) =>
        {
            var (x, y) = (u + (Clouds(u * 1.6f + 9f, v * 1.6f + 4f) - 0.5f) * 0.9f, v + (Clouds(u * 1.6f + 50f, v * 1.6f + 22f) - 0.5f) * 0.9f);
            var tongues = 1f - Mathf.Abs(Clouds(x * 2.2f + 60f, y * 2.2f + 80f) * 2f - 1f) * 2.4f;
            var round = Mathf.SmoothStep(0f, 1f, (1f - Mathf.Sqrt(u * u + v * v)) / 0.75f);
            var a = Mathf.Clamp01(round * (0.28f + 0.85f * Mathf.Clamp01(tongues)));
            return new Color(1f, Mathf.Lerp(0.4f, 0.95f, a), Mathf.Lerp(0.2f, 0.7f, a * a), a);
        })));

        /// <summary>The small blue flame that always burns in the blowtorch, pointing up in the picture.</summary>
        public static Material Pilot => Once("pilot", () => Make("Glow", new Color(0.14f, 0.45f, 1.7f), Picture(64, (u, v) =>
        {
            var k = (v + 1f) * 0.5f;
            var wide = 0.75f * Mathf.Sqrt(Mathf.Clamp01(1f - k)) * Mathf.Clamp01(0.55f + k * 3f);
            var a = Mathf.Clamp01((wide - Mathf.Abs(u)) / 0.35f) * Mathf.Clamp01(k * 12f);
            return new Color(0.75f, Mathf.Lerp(0.7f, 1f, a * (1f - k)), 1f, a);
        })));

        /// <summary>What fire leaves on the ground.</summary>
        public static Material Soot => Once("soot", () => Make("Stain", Color.white, Picture(64, (u, v) =>
        {
            var a = Mathf.Clamp01(1.05f - Mathf.Sqrt(u * u + v * v) - 0.5f * Clouds(u * 2f + 12f, v * 2f + 33f)) * 1.3f;
            return new Color(0.03f, 0.027f, 0.025f, Mathf.Clamp01(a * a) * 0.75f);
        })));

        /// <summary>A black stripe from a tire: soft at the sides, with the lighter lines its tread leaves.</summary>
        public static Material Rubber => Once("rubber", () => Make("Stain", Color.white, Picture(64, (u, v) =>
        {
            var side = Mathf.Abs(u);
            var edge = Mathf.SmoothStep(0f, 1f, (1f - side) / 0.25f);
            var line = Mathf.Min(Mathf.Abs(side - 0.22f), Mathf.Abs(side - 0.62f));
            return new Color(0.016f, 0.015f, 0.016f, edge * Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(line / 0.09f)));
        })));

        public static Material Hole => Once("hole", () => Make("Stain", Color.white, Picture(32, (u, v) =>
        {
            var r = Mathf.Sqrt(u * u + v * v);
            if (r < 0.35f)
                return new Color(0.02f, 0.02f, 0.02f, 0.95f);
            var a = Mathf.Clamp01((1f - r) / 0.65f) * 0.55f;
            return new Color(0.08f, 0.07f, 0.06f, a * a);
        })));

        /// <summary>A hole in plywood: dark, with light splinters torn up around it.</summary>
        public static Material WoodHole => Once("wood hole", () => Make("Stain", Color.white, Picture(64, (u, v) =>
        {
            var (r, a) = (Mathf.Sqrt(u * u + v * v), Mathf.Atan2(v, u));
            var ragged = 1f + 0.16f * Mathf.Sin(a * 3f + 1f) + 0.12f * Mathf.Sin(a * 7f + 4f);
            var hole = Mathf.Clamp01((0.26f * ragged - r) * 14f);
            var torn = Mathf.Clamp01(((0.62f + 0.28f * Mathf.Sin(a * 11f)) * ragged - r) * 7f);
            var fibre = 0.75f + 0.25f * Mathf.PerlinNoise(a * 9f + 30f, r * 3f);
            return Color.Lerp(new Color(0.74f * fibre, 0.56f * fibre, 0.36f * fibre, torn * 0.95f), new Color(0.02f, 0.015f, 0.01f, 1f), hole);
        })));

        /// <summary>One of three splats.</summary>
        public static Material Blood(int which) => Once("blood" + which, () => Make("Stain", Color.white, Picture(64, (u, v) =>
        {
            var seed = which * 17.3f;
            var a = Mathf.Atan2(v, u);
            var r = Mathf.Sqrt(u * u + v * v);
            var edge = 0.55f + 0.18f * Mathf.Sin(a * 5f + seed) + 0.12f * Mathf.Sin(a * 11f + seed * 2f) + 0.08f * Mathf.Sin(a * 23f + seed);
            var blob = Mathf.Clamp01((edge - r) * 6f);
            // little droplets around the edge
            var dx = u - Mathf.Cos(seed + Mathf.Floor(a * 2f)) * 0.8f;
            var dy = v - Mathf.Sin(seed + Mathf.Floor(a * 2f)) * 0.8f;
            var drop = Mathf.Clamp01((0.1f - Mathf.Sqrt(dx * dx + dy * dy)) * 20f);
            return new Color(0.35f - r * 0.1f, 0.01f, 0.01f, Mathf.Max(blob, drop) * 0.9f);
        })));

        public const int Cracks = 2;

        /// <summary>
        /// What one bullet leaves in a pane, half a metre across. After The Slow Mo Guys' film of bullets going through panes: a clean round
        /// hole, a white ring of crushed glass around it, a dozen cracks running out of it that aren't equally long, and a few short ones
        /// across from crack to crack. A crack only shows where it catches the light.
        /// </summary>
        public static Material Crack(int which) => Once("crack" + which, () =>
        {
            var dice = new System.Random(71 + which * 13);
            float Roll() => (float)dice.NextDouble();
            const int Rays = 13;
            const float Hole = 0.042f;
            float[] angle = new float[Rays], reach = new float[Rays], bend = new float[Rays];
            for (var i = 0; i < Rays; i++)
                (angle[i], reach[i], bend[i]) = ((i + Roll() * 0.7f) * Calc.Tau / Rays, 0.28f + 0.68f * Mathf.Pow(Roll(), 1.5f), (Roll() - 0.5f) * 0.3f);
            Vector2 On(int i, float r)
            {
                var a = angle[i] + bend[i] * r / reach[i];
                return new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
            }
            var lines = new List<(Vector2 a, Vector2 b, float wide, float thin, float glint)>();
            for (var i = 0; i < Rays; i++)
            {
                const int Pieces = 3;
                for (var k = 0; k < Pieces; k++)
                {
                    float from = Mathf.Lerp(Hole + 0.02f, reach[i], (float)k / Pieces), to = Mathf.Lerp(Hole + 0.02f, reach[i], (k + 1f) / Pieces);
                    lines.Add((On(i, from), On(i, to), Mathf.Lerp(0.012f, 0.004f, (float)k / Pieces), Mathf.Lerp(0.012f, 0.004f, (k + 1f) / Pieces), Roll() * 6f));
                }
            }
            for (var ring = 0; ring < 3; ring++)
                for (var i = 0; i < Rays; i++)
                {
                    var next = (i + 1) % Rays;
                    var r = 0.17f + ring * 0.2f;
                    if (Roll() < 0.5f && reach[i] > r * 1.1f && reach[next] > r * 1.1f)
                        lines.Add((On(i, r * (0.88f + Roll() * 0.24f)), On(next, r * (0.88f + Roll() * 0.24f)), 0.006f, 0.006f, Roll() * 6f));
                }
            float[] wave = { Roll() * 6f, Roll() * 6f, Roll() * 6f };
            return Make("Stain", Color.white, Picture(256, (u, v) =>
            {
                var p = new Vector2(u, v);
                var r = p.magnitude;
                var a = Mathf.Atan2(v, u);
                // the crushed ring, with a ragged outside
                var rim = 0.085f + 0.02f * Mathf.Sin(a * 5f + wave[0]) + 0.014f * Mathf.Sin(a * 11f + wave[1]) + 0.01f * Mathf.Sin(a * 23f + wave[2]);
                var most = Mathf.Clamp01((rim - r) / 0.03f) * Mathf.Clamp01((r - Hole) / 0.01f) * 0.92f;
                if (r > Hole)
                    foreach (var (from, to, wide, thin, glint) in lines)
                    {
                        var along = to - from;
                        var k = Mathf.Clamp01(Vector2.Dot(p - from, along) / along.sqrMagnitude);
                        var off = (p - from - along * k).magnitude;
                        var w = Mathf.Lerp(wide, thin, k);
                        if (off < w)
                            most = Mathf.Max(most, (1f - off / w) * (0.4f + 0.6f * (0.5f + 0.5f * Mathf.Sin(k * 5f + glint))));
                    }
                return new Color(0.93f, 0.97f, 0.96f, most);
            }));
        });

        /// <summary>A piece of a broken pane.</summary>
        public static Material Shard => Once("shard", () =>
        {
            var m = Make("Stain", new Color(0.78f, 0.92f, 0.9f, 0.36f), Texture2D.whiteTexture);
            m.SetFloat("_Lit", 0.5f);
            return m;
        });

        /// <summary>A plain material of one color.</summary>
        public static Material Solid(Color color, float metal, float smooth) => Once($"solid {color} {metal} {smooth}", () =>
        {
            // starts from a material of ours, so a finished game has the shader: the pipeline's own standard one is only in the editor
            var m = new Material(Resources.Load<Material>("Shaders/Solid"));
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Metallic", metal);
            m.SetFloat("_Smoothness", smooth);
            return m;
        });

        /// <summary>Glowing in one color.</summary>
        public static Material Glow(Color color) => Once($"glow {color}", () => Make("Glow", color, SoftDot()));

        /// <summary>A small lamp behind colored plastic: you can read it in the dark.</summary>
        public static Material Sign(Color color) => Once($"sign {color}", () =>
        {
            var m = Make("Stain", color * 1.6f, Texture2D.whiteTexture);
            m.SetFloat("_Lit", 0f);
            return m;
        });

        public static Material Beam(Color color) => Once($"beam {color}", () => Make("Glow", color, Texture2D.whiteTexture));

        /// <summary>A picture that always has the same brightness, like a lit sign.</summary>
        public static Material Lit(Texture picture, float bright) => Once($"lit {picture.name} {bright}", () =>
        {
            var m = Make("Stain", new Color(bright, bright, bright), picture);
            m.SetFloat("_Lit", 0f);
            return m;
        });

        /// <summary>A rough chalk rectangle, for what's for sale on the walls.</summary>
        public static Material Chalk => Once("chalk", () => Make("Stain", new Color(0.95f, 0.95f, 0.92f), Picture(256, (u, v) =>
        {
            var edge = Mathf.Abs(Mathf.Max(Mathf.Abs(u), Mathf.Abs(v)) - 0.95f + 0.012f * Mathf.PerlinNoise(u * 9f + 20f, v * 9f + 20f));
            var line = Mathf.Clamp01((0.022f - edge) * 90f);
            var grain = Mathf.Clamp01(Mathf.PerlinNoise(u * 60f + 90f, v * 60f + 90f) * 1.9f - 0.25f);
            return new Color(1, 1, 1, line * grain);
        })));

        public static Material Ring => Once("ring", () => Make("Glow", new Color(3f, 2.1f, 1f, 0.8f), Picture(256, (u, v) =>
        {
            var r = Mathf.Sqrt(u * u + v * v);
            return new Color(1, 1, 1, r > 0.98f ? 0f : Mathf.Pow(r, 14f) + 0.05f * r);
        })));

        /// <summary>One color that shows through everything, for the hitboxes of the debug menu.</summary>
        public static Material SeenThrough(Color color) => Once($"through {color}", () =>
        {
            var m = Make("Glow", color, Texture2D.whiteTexture);
            m.SetFloat("_ZTest", (float)CompareFunction.Always);
            return m;
        });

        /// <summary>Two smouldering eyes, for behind Big Weld's dark glass.</summary>
        public static Material Embers => Once("embers", () => Make("Glow", new Color(4f, 1f, 0.12f), Picture(64, (u, v) =>
        {
            float Eye(float x) => Mathf.Exp(-((u - x) * (u - x) + v * v * 0.4f) * 60f);
            return new Color(1, 1, 1, Mathf.Clamp01(Eye(-0.46f) + Eye(0.46f) * 0.85f));
        })));

        // ---------------------------------------------------------------- changing a model's own materials
        static readonly int gltfColor = UnityEngine.Shader.PropertyToID("baseColorFactor");
        static readonly Dictionary<Material, Material> untinted = new Dictionary<Material, Material>();

        public static Color FromHex(uint rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        /// <summary>Paints a model over in a color, like clear varnish. White takes it off again. except: leaves out what has this in its name.</summary>
        public static void Tint(GameObject model, Color color, string except = null)
        {
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                var all = r.sharedMaterials;
                for (var i = 0; i < all.Length; i++)
                {
                    var plain = all[i];
                    if (plain && untinted.TryGetValue(plain, out var was))
                        plain = was;
                    if (!plain || !plain.HasColor(gltfColor) || except != null && plain.name.Contains(except))
                        continue;                       // the red dot, the muzzle flash
                    all[i] = color == Color.white ? plain : Once($"{plain.GetHashCode()} {color}", () =>
                    {
                        var m = new Material(plain);
                        m.SetColor(gltfColor, plain.GetColor(gltfColor) * color);
                        return m;
                    });
                    untinted[all[i]] = plain;
                }
                r.sharedMaterials = all;
            }
        }

        /// <summary>What the Temper Press does to the steel: it takes on a color.</summary>
        public static void Temper(GameObject gun, Color color) => Tint(gun, color == Color.white ? color : Color.Lerp(Color.white, color, 0.7f) * 1.25f);

        /// <summary>The part of a model with this name, however deep.</summary>
        public static Transform Part(Transform model, string name)
        {
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
                if (t.name == name)
                    return t;
            throw new Exception($"{model.name} has no part called {name}");
        }

        /// <summary>The box around a model, in the space of `seen`.</summary>
        public static Bounds Size(Transform model, Transform seen)
        {
            var all = new Bounds();
            var first = true;
            foreach (var f in model.GetComponentsInChildren<MeshFilter>(true))
            {
                var b = f.sharedMesh.bounds;
                for (var i = 0; i < 8; i++)
                {
                    var corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1));
                    var p = seen.InverseTransformPoint(f.transform.TransformPoint(corner));
                    if (first)
                        all = new Bounds(p, Vector3.zero);
                    first = false;
                    all.Encapsulate(p);
                }
            }
            return all;
        }

        static Material Make(string shader, Color color, Texture picture)
        {
            var m = new Material(Shader(shader));
            m.SetColor("_BaseColor", color);
            m.SetTexture("_BaseMap", picture);
            return m;
        }

        static Texture2D softDot;

        static Texture2D SoftDot()
        {
            if (!softDot)
                softDot = Picture(32, (u, v) =>
                {
                    var a = Mathf.Clamp01(1f - Mathf.Sqrt(u * u + v * v));
                    return new Color(1, 1, 1, a * a);
                });
            return softDot;
        }

        /// <summary>A square picture from a formula; u and v run from -1 to 1.</summary>
        static Texture2D Picture(int size, Func<float, float, Color> color)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[size * size];
            for (var y = 0; y < size; y++)
                for (var x = 0; x < size; x++)
                    pixels[y * size + x] = color((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f);
            t.SetPixels(pixels);
            t.Apply(true, true);
            return t;
        }

        /// <summary>A flat square with a picture on it, 1 metre wide.</summary>
        public static MeshRenderer Quad(string name, Material look, Transform parent)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = Shapes.Quad();
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = look;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }
    }
}
