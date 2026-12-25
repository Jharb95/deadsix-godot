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

        public static Material Hole => Once("hole", () => Make("Stain", Color.white, Picture(32, (u, v) =>
        {
            var r = Mathf.Sqrt(u * u + v * v);
            if (r < 0.35f)
                return new Color(0.02f, 0.02f, 0.02f, 0.95f);
            var a = Mathf.Clamp01((1f - r) / 0.65f) * 0.55f;
            return new Color(0.08f, 0.07f, 0.06f, a * a);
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

        /// <summary>A plain material of one color.</summary>
        public static Material Solid(Color color, float metal, float smooth) => Once($"solid {color} {metal} {smooth}", () =>
        {
            // starts from the pipeline's own standard material, so its shader is always there
            var m = new Material(GraphicsSettings.currentRenderPipeline.defaultMaterial);
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Metallic", metal);
            m.SetFloat("_Smoothness", smooth);
            return m;
        });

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
