using System.Collections.Generic;
using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// A gun that isn't needed: it hangs across the chest on a strap, stock at the right shoulder and barrel down to the left, with both hands free.
    /// The strap goes over the left shoulder, across the back and under the right arm. A pistol sits in a holster on the vest. Reference: how soldiers
    /// carry a rifle on a two-point sling.
    /// </summary>
    public partial class SoldierBody
    {
        // on the soldier standing straight
        static readonly Vector3 buttAt = new Vector3(-0.135f, 1.40f, 0.232f), holsterAt = new Vector3(-0.005f, 1.285f, 0.268f);
        const float HangsBack = 0.17f;              // the barrel end is further from the body, on the pouches: metres for each metre
        const float Steep = 60f, Lowest = 0.42f;    // degrees down; and how high above the ground a long barrel ends
        static readonly Vector3 lifted = new Vector3(0.02f, 0.085f, 0.20f);
        const float LiftedSteep = 24f;

        /// <summary>0..1: held up into view. Only for yourself, or you'd have to look straight down to see your gun.</summary>
        public float lift;
        /// <summary>Your eyes, in the model's own space: a gun in view keeps its place under them, whatever the body does below.</summary>
        public Vector3 eyes;
        static readonly Vector3 eyesAt = new Vector3(0, 1.695f, 0.105f);      // where they are standing still; ahead of the neck

        GunModel hangs;
        Strap strap;

        public void Sling(GunModel g)
        {
            hangs = g;
            strap?.Show(false);
        }

        void Hang(float move)
        {
            if (hangs == null)
                return;
            // it swings a little behind every step
            var sway = Mathf.Sin(phase * Calc.Tau) * move * Mathf.Lerp(0.035f, 0.075f, vel.magnitude / 6f) + 0.006f * Mathf.Sin(time * 1.7f);
            var bounce = Mathf.Abs(Mathf.Cos(phase * Calc.Tau)) * move * 0.012f;
            var up = lifted * lift + Vector3.down * bounce;
            strap ??= new Strap(space);
            var under = eyes - eyesAt - new Vector3(0, 0, Rest("neck01").z);
            var turns = Quaternion.Slerp(chest, Quaternion.identity, lift);
            Vector3 Held(Vector3 p) => Vector3.Lerp(OnChest(p), p + under, lift);
            if (!stocks.TryGetValue(hangs.stats.id, out var s))
            {
                var turned = turns * Pointing(new Vector2(88f, -28f), 0f);
                var pistol = new Place(Held(holsterAt + up) - turned * hangs.palm, turned);
                hangs.Hold(pistol * new Place(-hangs.offset, Quaternion.identity));
                strap.Holster(pistol, hangs.root.layer);
                return;
            }
            var end = Axes.Flip(hangs.root.transform.InverseTransformPoint(hangs.muzzle.position)) - hangs.offset;
            var length = s.butt.z - end.z;
            var down = Mathf.Min(Steep * Mathf.Deg2Rad, Mathf.Asin(Mathf.Min((buttAt.y - Lowest) / length, 1f)));
            down = Mathf.Lerp(down, LiftedSteep * Mathf.Deg2Rad, lift);
            var way = new Vector3(Mathf.Cos(down), -Mathf.Sin(down), HangsBack * (1f - lift)).normalized;
            var z = -way;
            var top = Vector3.ProjectOnPlane(Vector3.up, z).normalized;
            var turn = turns * X(sway) * Z(sway * 0.8f) * Calc.FromAxes(Vector3.Cross(top, z), top, z);
            var gun = new Place(Held(buttAt + up) - turn * s.butt, turn);
            hangs.Hold(gun * new Place(-hangs.offset, Quaternion.identity));
            // where the strap is tied: under the barrel ahead of the handguard, and at the stock
            var front = gun * new Vector3(0, end.y - 0.028f, Mathf.Lerp(hangs.gripL.z, end.z, 0.25f));
            strap.Tie(front, gun * (s.butt + new Vector3(0, -0.02f, -0.035f)), OnChest, hangs.root.layer);
        }

        /// <summary>The strap itself, and the holster. Drawn in the model's space.</summary>
        class Strap
        {
            const float Wide = 0.032f, Thick = 0.0022f, Off = 0.005f;
            const int Between = 4;
            // over the left shoulder, across the back and under the right arm: the tightest loop around the uniform and the vest
            static readonly Vector3[] around =
            {
                new Vector3(0.105f, 1.504f, 0.089f), new Vector3(0.120f, 1.516f, 0.066f), new Vector3(0.136f, 1.529f, -0.012f), new Vector3(0.128f, 1.522f, -0.048f),
                new Vector3(0.106f, 1.505f, -0.080f), new Vector3(0.043f, 1.453f, -0.143f), new Vector3(-0.060f, 1.368f, -0.189f), new Vector3(-0.081f, 1.351f, -0.187f),
                new Vector3(-0.152f, 1.293f, -0.113f), new Vector3(-0.222f, 1.235f, 0.012f), new Vector3(-0.219f, 1.238f, 0.092f), new Vector3(-0.175f, 1.275f, 0.160f),
            };
            static readonly Vector3 inside = new Vector3(-0.045f, 1.38f, 0f);           // the middle of the chest

            readonly Transform space;
            readonly GameObject band, holster;
            readonly Mesh mesh;
            readonly List<Vector3> points = new List<Vector3>(new Vector3[(around.Length + 2 * Between) * 4]), normals = new List<Vector3>(new Vector3[(around.Length + 2 * Between) * 4]);
            readonly List<Vector3> line = new List<Vector3>(), outward = new List<Vector3>();

            public Strap(Transform space)
            {
                this.space = space;
                band = new GameObject("Sling", typeof(MeshFilter), typeof(MeshRenderer));
                band.transform.SetParent(space, false);
                mesh = new Mesh { name = "Sling" };
                mesh.MarkDynamic();
                var faces = new List<int>();
                for (var i = 0; i + 1 < points.Count / 4; i++)
                    for (var side = 0; side < 4; side++)            // four sides: outside, edge, inside, edge
                    {
                        int a = i * 4 + side, b = i * 4 + (side + 1) % 4;
                        faces.AddRange(new[] { a, a + 4, b, b, a + 4, b + 4 });
                    }
                mesh.SetVertices(points);
                mesh.SetTriangles(faces, 0);
                band.GetComponent<MeshFilter>().sharedMesh = mesh;
                band.GetComponent<MeshRenderer>().sharedMaterial = Looks.Solid(new Color(0.115f, 0.12f, 0.085f), 0f, 0.12f);

                holster = new GameObject("Holster", typeof(MeshFilter), typeof(MeshRenderer));
                holster.transform.SetParent(space, false);
                holster.GetComponent<MeshFilter>().sharedMesh = Shapes.Box(new Vector3(0.036f, 0.052f, 0.125f), 1f);
                holster.GetComponent<MeshRenderer>().sharedMaterial = Looks.Solid(new Color(0.045f, 0.046f, 0.045f), 0f, 0.3f);
                band.AddComponent<Trash>().mesh = mesh;
                holster.AddComponent<Trash>().mesh = holster.GetComponent<MeshFilter>().sharedMesh;
                Show(false);
            }

            public void Show(bool on)
            {
                if (band)
                    band.SetActive(on);
                if (holster)
                    holster.SetActive(false);
            }

            public void Holster(Place gun, int layer)
            {
                holster.SetActive(true);
                holster.layer = layer;
                Axes.Put(holster.transform, gun * new Place(new Vector3(0, -0.012f, -0.062f), Quaternion.identity));
            }

            /// <summary>front and stock: where it's fixed to the gun. onChest: a point on the soldier standing straight, where it is now.</summary>
            public void Tie(Vector3 front, Vector3 stock, System.Func<Vector3, Vector3> onChest, int layer)
            {
                line.Clear();
                outward.Clear();
                Vector3 first = onChest(Outside(0)), last = onChest(Outside(around.Length - 1));
                var middle = onChest(inside);
                void Add(Vector3 p, Vector3 way)
                {
                    line.Add(p);
                    outward.Add(way.normalized);
                }
                var chestAhead = onChest(inside + ahead) - middle;
                for (var i = 0; i < Between; i++)
                {
                    var k = i / (float)Between;
                    Add(Vector3.Lerp(front, first, k), Vector3.Lerp(chestAhead, first - middle, k));
                }
                for (var i = 0; i < around.Length; i++)
                    Add(onChest(Outside(i)), onChest(Outside(i)) - middle);
                for (var i = 1; i <= Between; i++)
                {
                    var k = i / (float)Between;
                    Add(Vector3.Lerp(last, stock, k), Vector3.Lerp(last - middle, chestAhead, k));
                }
                for (var i = 0; i < line.Count; i++)
                {
                    var along = (line[Mathf.Min(i + 1, line.Count - 1)] - line[Mathf.Max(i - 1, 0)]).normalized;
                    var n = Vector3.ProjectOnPlane(outward[i], along).normalized;
                    var across = Vector3.Cross(along, n) * (Wide / 2f);
                    var over = n * (Thick / 2f);
                    points[i * 4] = Axes.Flip(line[i] + across + over);
                    points[i * 4 + 1] = Axes.Flip(line[i] - across + over);
                    points[i * 4 + 2] = Axes.Flip(line[i] - across - over);
                    points[i * 4 + 3] = Axes.Flip(line[i] + across - over);
                    var side = across.normalized;
                    normals[i * 4] = Axes.Flip((n * 3f + side).normalized);
                    normals[i * 4 + 1] = Axes.Flip((n * 3f - side).normalized);
                    normals[i * 4 + 2] = Axes.Flip((n * -3f - side).normalized);
                    normals[i * 4 + 3] = Axes.Flip((n * -3f + side).normalized);
                }
                mesh.SetVertices(points);
                mesh.SetNormals(normals);
                mesh.RecalculateBounds();
                band.layer = layer;
                if (!band.activeSelf)
                    band.SetActive(true);
            }

            static Vector3 Outside(int i) => around[i] + (around[i] - inside).normalized * Off;
        }

        /// <summary>Throws away a shape made while playing, together with what shows it.</summary>
        class Trash : MonoBehaviour
        {
            public Mesh mesh;
            void OnDestroy() => Destroy(mesh);
        }
    }
}
