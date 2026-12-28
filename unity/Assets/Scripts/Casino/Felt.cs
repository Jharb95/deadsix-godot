using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DeadSix
{
    /// <summary>What lies on the tables of the casino: cards and chips, in their real sizes. The pictures on them are drawn by tools/casino/prints.js.</summary>
    public static class Felt
    {
        public const float CardWide = 0.0635f, CardTall = 0.0889f, CardThick = 0.0004f;
        public const float ChipWide = 0.039f, ChipThick = 0.0033f;

        // ================================================================= cards
        const int Across = 10, Down = 7, Back = 52;
        static readonly Mesh[] cards = new Mesh[52];
        static Material cardLook, chipLook;

        /// <summary>Made once, and again when Unity has thrown it away since: that happens between two times of pressing Play.</summary>
        static Material Printed(ref Material kept, string picture, float smooth)
        {
            if (kept)
                return kept;
            kept = new Material(Resources.Load<Material>("Shaders/Solid")) { name = picture };
            kept.SetTexture("_BaseMap", Picture(picture));
            kept.SetColor("_BaseColor", Color.white);
            kept.SetFloat("_Metallic", 0f);
            kept.SetFloat("_Smoothness", smooth);
            return kept;
        }

        public static Texture2D Picture(string name) => Resources.Load<Texture2D>("Hub/" + name);
        public static Material CardLook => Printed(ref cardLook, "hub_cards", 0.45f);
        public static Material ChipLook => Printed(ref chipLook, "hub_chips", 0.42f);

        /// <summary>Where a card is in the picture, counted from the bottom left as Unity does.</summary>
        public static Rect OnPicture(int index) => new Rect(index % Across / (float)Across, 1f - (index / Across + 1f) / Down, 1f / Across, 1f / Down);
        public static Rect BackOnPicture => OnPicture(Back);

        /// <summary>Lies face up, its top towards z. Its back has the pattern.</summary>
        public static Mesh Card(int index)
        {
            if (cards[index])
                return cards[index];
            const float round = 0.0035f;
            var points = new List<Vector3>();
            var uvs = new List<Vector2>();
            var normals = new List<Vector3>();
            var faces = new List<int>();
            foreach (var up in new[] { true, false })
            {
                var on = up ? OnPicture(index) : BackOnPicture;
                var first = points.Count;
                for (var i = 0; i < 16; i++)
                {
                    var a = (i / 4 * 90f + i % 4 * 30f) * Mathf.Deg2Rad;
                    float x = Mathf.Cos(a) * round + (i / 4 is 0 or 3 ? 1f : -1f) * (CardWide / 2f - round), z = Mathf.Sin(a) * round + (i / 4 < 2 ? 1f : -1f) * (CardTall / 2f - round);
                    points.Add(new Vector3(x, up ? CardThick : 0f, z));
                    normals.Add(up ? Vector3.up : Vector3.down);
                    uvs.Add(new Vector2(on.x + (x * (up ? 1f : -1f) / CardWide + 0.5f) * on.width, on.y + (z / CardTall + 0.5f) * on.height));
                    if (i > 1)
                        faces.AddRange(up ? new[] { first, first + i, first + i - 1 } : new[] { first, first + i - 1, first + i });
                }
            }
            return cards[index] = Build("Card " + DeadSix.Card.At(index), points, normals, uvs, faces);
        }

        static Mesh Build(string name, List<Vector3> points, List<Vector3> normals, List<Vector2> uvs, List<int> faces)
        {
            var m = new Mesh { name = name };
            m.SetVertices(points);
            m.SetNormals(normals);
            m.SetUVs(0, uvs);
            m.SetTriangles(faces, 0);
            m.RecalculateBounds();
            return m;
        }

        // ================================================================= chips
        public static readonly int[] worth = { 1, 5, 25, 100, 500, 1000, 5000 };
        const int Sides = 20, High = 16;            // so many on top of each other, then the next pile

        public static Rect ChipOnPicture(int kind) => new Rect(kind / 8f, 0.5f, 1f / 8f, 0.5f);

        /// <summary>Which chips make this much. many: a player's own pile, with small ones to bet with; otherwise as few as it takes.</summary>
        public static int[] Break(int money, bool many)
        {
            var n = new int[worth.Length];
            for (var k = 0; k < worth.Length; k++)
            {
                if (k == worth.Length - 1)
                {
                    n[k] = money / worth[k];
                    break;
                }
                var next = worth[k + 1];
                n[k] = money % next / worth[k];
                money -= n[k] * worth[k];
                if (many && k >= 2 && money >= next * 3)
                {
                    n[k] += next / worth[k];
                    money -= next;
                }
            }
            return n;
        }

        /// <summary>Piles of chips beside each other, the biggest ones first. Null for no money.</summary>
        public static Mesh Chips(int money, bool many)
        {
            var n = Break(money, many);
            var piles = new List<List<int>>();
            for (var k = worth.Length - 1; k >= 0; k--)
                for (var i = 0; i < n[k]; i++)
                {
                    // a bet is one mixed pile, the biggest at the bottom; a player's own chips are sorted
                    if (piles.Count == 0 || piles[piles.Count - 1].Count >= High || many && piles[piles.Count - 1][0] != k)
                        piles.Add(new List<int>());
                    piles[piles.Count - 1].Add(k);
                }
            if (piles.Count == 0)
                return null;
            var points = new List<Vector3>();
            var uvs = new List<Vector2>();
            var normals = new List<Vector3>();
            var faces = new List<int>();
            const float r = ChipWide / 2f;
            for (var p = 0; p < piles.Count && p < 9; p++)
            {
                // two rows, like bricks
                var middle = piles.Count == 1 ? Vector3.zero : new Vector3((p / 2 - (Mathf.Min(piles.Count, 9) - 1) / 4f) * (ChipWide + 0.002f) + (p % 2) * ChipWide * 0.5f, 0, p % 2 * -ChipWide * 0.88f);
                for (var c = 0; c < piles[p].Count; c++)
                {
                    var kind = piles[p][c];
                    var seed = p * 31 + c * 17 + money;
                    var at = middle + new Vector3(Mathf.Sin(seed) * 0.0006f, c * ChipThick, Mathf.Cos(seed * 1.7f) * 0.0006f);
                    var twist = seed * 1.3f;
                    var first = points.Count;
                    for (var i = 0; i <= Sides; i++)
                    {
                        var a = i * Calc.Tau / Sides + twist;
                        var out_ = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                        points.Add(at + out_ * r);
                        points.Add(at + out_ * r + Vector3.up * ChipThick);
                        normals.Add(out_);
                        normals.Add(out_);
                        var u = (kind + Mathf.Lerp(0.004f, 0.996f, i / (float)Sides)) / 8f;
                        uvs.Add(new Vector2(u, 0.01f));
                        uvs.Add(new Vector2(u, 0.49f));
                        if (i < Sides)
                        {
                            var q = first + i * 2;
                            faces.AddRange(new[] { q, q + 1, q + 3, q, q + 3, q + 2 });
                        }
                    }
                    if (c < piles[p].Count - 1)
                        continue;
                    var top = points.Count;
                    for (var i = 0; i < Sides; i++)
                    {
                        var a = i * Calc.Tau / Sides + twist;
                        points.Add(at + new Vector3(Mathf.Cos(a) * r, ChipThick, Mathf.Sin(a) * r));
                        normals.Add(Vector3.up);
                        uvs.Add(new Vector2((kind + 0.5f + 0.49f * Mathf.Cos(a - twist)) / 8f, 0.75f + 0.245f * Mathf.Sin(a - twist)));
                        if (i > 1)
                            faces.AddRange(new[] { top, top + i, top + i - 1 });
                    }
                }
            }
            return Build($"Chips {money}", points, normals, uvs, faces);
        }

        // ================================================================= round things
        /// <summary>A thin round piece that lies on the table, such as the dealer button.</summary>
        public static Transform Disc(string name, Transform on, float radius, float thick, Color color, bool metal = false) =>
            Turned(name, on, new[] { new Vector2(0, 0), new Vector2(radius, 0), new Vector2(radius, thick * 0.94f), new Vector2(radius * 0.95f, thick), new Vector2(0, thick) }, false, color, metal);

        public static Transform Marble(string name, Transform on, float radius)
        {
            var side = new Vector2[13];
            for (var i = 0; i < side.Length; i++)
                side[i] = new Vector2(Mathf.Sin(i * Mathf.PI / 12f), -Mathf.Cos(i * Mathf.PI / 12f)) * radius;
            return Turned(name, on, side, true, new Color(0.93f, 0.91f, 0.86f), false);
        }

        /// <summary>A line of (distance from the middle, height), from the bottom up, turned round.</summary>
        static Transform Turned(string name, Transform on, Vector2[] side, bool ball, Color color, bool metal)
        {
            const int around = 28;
            var points = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var faces = new List<int>();
            for (var i = 0; i + 1 < side.Length; i++)
            {
                Vector2 a = side[i], b = side[i + 1], flat = new Vector2(b.y - a.y, a.x - b.x).normalized;
                var first = points.Count;
                for (var k = 0; k <= around; k++)
                {
                    var turn = k * Calc.Tau / around;
                    Vector3 Out(Vector2 v) => new Vector3(v.x * Mathf.Cos(turn), v.y, v.x * Mathf.Sin(turn));
                    points.Add(Out(a));
                    points.Add(Out(b));
                    normals.Add(ball ? Out(a.normalized) : Out(flat));
                    normals.Add(ball ? Out(b.normalized) : Out(flat));
                    uvs.Add(default);
                    uvs.Add(default);
                    if (k < around)
                    {
                        var q = first + k * 2;
                        faces.AddRange(new[] { q, q + 1, q + 3, q, q + 3, q + 2 });
                    }
                }
            }
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(on, false);
            go.GetComponent<MeshFilter>().sharedMesh = Build(name, points, normals, uvs, faces);
            go.GetComponent<MeshRenderer>().sharedMaterial = Looks.Solid(color, metal ? 1f : 0f, metal ? 0.72f : 0.6f);
            go.AddComponent<Glide>();
            return go.transform;
        }
    }

    /// <summary>Slides over the cloth from where it is to somewhere else, as if somebody pushed it, and can turn over on the way.</summary>
    public class Glide : MonoBehaviour
    {
        Vector3 from, to;
        Quaternion fromTurn, toTurn;
        float at = 1f, time = 1f, lift;
        bool leaves;

        public bool Moving => at < 1f;

        /// <param name="leaves">it's gone when it arrives</param>
        public void Go(Vector3 to, Quaternion turn, float seconds, float lift = 0f, bool leaves = false)
        {
            (from, fromTurn) = (transform.localPosition, transform.localRotation);
            (this.to, toTurn, time, this.lift, this.leaves, at) = (to, turn, Mathf.Max(seconds, 0.01f), lift, leaves, 0f);
        }

        void Update()
        {
            if (at >= 1f)
                return;
            at = Mathf.Min(1f, at + Time.deltaTime / time);
            var k = 1f - (1f - at) * (1f - at);             // pushed, then slowed down by the cloth
            transform.localPosition = Vector3.Lerp(from, to, k) + Vector3.up * (lift * Mathf.Sin(at * Mathf.PI));
            transform.localRotation = Quaternion.Slerp(fromTurn, toTurn, k);
            if (at >= 1f && leaves)
                Destroy(gameObject);
        }
    }

    /// <summary>A pile of chips on a table that's worth some money.</summary>
    public class ChipPile : MonoBehaviour
    {
        public int money { get; private set; }
        bool many;
        Mesh mesh;

        public static ChipPile Make(Transform table, Vector3 at, float yaw, bool many = false)
        {
            var go = new GameObject("Chips", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(table, false);
            go.transform.localPosition = at;
            go.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            go.GetComponent<MeshRenderer>().sharedMaterial = Felt.ChipLook;
            var p = go.AddComponent<ChipPile>();
            p.many = many;
            go.AddComponent<Glide>();
            return p;
        }

        public Glide Glide => GetComponent<Glide>();

        public void Set(int money)
        {
            if (money == this.money)
                return;
            this.money = money;
            if (mesh)
                Destroy(mesh);
            mesh = Felt.Chips(money, many);
            GetComponent<MeshFilter>().sharedMesh = mesh;
            GetComponent<MeshRenderer>().enabled = mesh;
        }

        void OnDestroy()
        {
            if (mesh)
                Destroy(mesh);
        }
    }
}
