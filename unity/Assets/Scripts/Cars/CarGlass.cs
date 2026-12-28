using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// The windows of a car, for bullets and for eyes. A car is solid boxes to the physics, and this decides what a bullet that hits them
    /// really does: through a window it goes into the car and maybe out of another one, anywhere else the metal stops it. Nothing goes
    /// through a door, a fender, the roof or a pillar. Under the car there's no box at all, so nothing has to be done for that.
    ///
    /// Where the windows are comes from the model (CarPanes, made by tools/cars/panes.py), and each is the part Pane_k of it. The first
    /// bullet leaves a hole with cracks around it, the second one shatters the window. Whole or broken, bullets get through the same.
    /// Cars you drive carry this, and the parked ones of the city too: those have no boxes of their own, so they're found by where they stand.
    /// </summary>
    public class CarGlass : MonoBehaviour
    {
        const float IntoSeats = 0.3f;           // metres a bullet gets below the windows once it's inside: the top of whoever sits there
        const float Around = 0.08f;             // metres: how far outside a parked car's shape a hit still is that car

        /// <summary>What happens to one straight shot at this car. All distances are from where it started.</summary>
        public struct Way
        {
            public bool through;                // it comes in by a window. Otherwise it's stopped where it hit
            public bool leaves;                 // and goes out by another one, at `stop`. Otherwise it ends inside, at `stop`
            public float stop;
            public int enter, exit;             // which windows
            public float enterAt;
        }

        /// <summary>A bullet on its way, and the car it's inside or has been through.</summary>
        public struct Pass
        {
            public CarGlass car, left;
            public Vector3 stopAt;
            public bool leaves;
        }

        /// <summary>Where a line ended. hit: something was in the way. metal: and that was a car.</summary>
        public struct End
        {
            public bool hit, metal;
            public Vector3 point, normal;
            public Transform on;
        }

        /// <summary>A bullet from this computer broke or cracked a window: the car, which one, and where on it in the car's own space.</summary>
        public static event Action<CarGlass, int, Vector3> Broke;

        static readonly List<CarGlass> parked = new List<CarGlass>();
        static readonly RaycastHit[] hits = new RaycastHit[32];
        static readonly Comparison<RaycastHit> nearest = (a, b) => a.distance.CompareTo(b.distance);
        static readonly Comparer<RaycastHit> byNearest = Comparer<RaycastHit>.Create(nearest);

        CarPanes shape;
        byte[] state;                           // 0 whole, 1 cracked, 2 gone
        Transform[] parts;
        GameObject[] cracks;
        Vector3[] across, along;                // two directions in each window's plane
        bool stands;
        Vector3 middle;                         // of a parked one, in the world
        float reach;

        /// <summary>Gives a car its windows. model: the name of its file. stands: it never moves and has no boxes of its own.</summary>
        public static CarGlass On(GameObject car, string model, bool stands)
        {
            if (!CarPanes.Of.TryGetValue(model, out var shape))
                return null;
            var g = car.AddComponent<CarGlass>();
            g.shape = shape;
            g.stands = stands;
            var n = shape.corners.Length;
            (g.state, g.parts, g.cracks, g.across, g.along) = (new byte[n], new Transform[n], new GameObject[n], new Vector3[n], new Vector3[n]);
            foreach (var t in car.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("Pane_") && int.TryParse(t.name.Substring(5), out var k) && k >= 0 && k < n)
                    g.parts[k] = t;
            for (var k = 0; k < n; k++)
            {
                var out_ = shape.outward[k];
                g.across[k] = Vector3.Cross(out_, Mathf.Abs(out_.y) < 0.9f ? Vector3.up : Vector3.forward).normalized;
                g.along[k] = Vector3.Cross(out_, g.across[k]).normalized;
            }
            if (stands)
            {
                g.middle = car.transform.TransformPoint(shape.body.center);
                g.reach = shape.body.extents.magnitude + Around;
                parked.Add(g);
            }
            return g;
        }

        void OnDestroy() => parked.Remove(this);

        // in the editor, what's static is still there the next time you press Play
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget()
        {
            parked.Clear();
            Broke = null;
        }

        /// <summary>Its number among the parked cars, the same on every computer, or -1.</summary>
        public int Number => parked.IndexOf(this);
        public static CarGlass Parked(int number) => number >= 0 && number < parked.Count ? parked[number] : null;
        public int Panes => state.Length;
        /// <summary>0 whole, 1 cracked, 2 gone.</summary>
        public int State(int pane) => state[pane];

        /// <summary>The car this hit belongs to, or null if it's something else.</summary>
        public static CarGlass Of(Collider c, Vector3 point)
        {
            var own = c.GetComponentInParent<CarGlass>();
            if (own)
                return own;
            foreach (var p in parked)
            {
                if (!p || (point - p.middle).sqrMagnitude > p.reach * p.reach)
                    continue;
                var local = p.transform.InverseTransformPoint(point);
                var b = p.shape.body;
                if (local.y > 0.06f && Mathf.Abs(local.x - b.center.x) < b.extents.x + Around && Mathf.Abs(local.y - b.center.y) < b.extents.y + Around && Mathf.Abs(local.z - b.center.z) < b.extents.z + Around)
                    return p;
            }
            return null;
        }

        // ================================================================= where a bullet goes
        /// <summary>Where a line gets into a box and out again, as distances along it. False if it misses.</summary>
        static bool Box(Bounds b, Vector3 from, Vector3 dir, out float into, out float outOf)
        {
            (into, outOf) = (float.NegativeInfinity, float.PositiveInfinity);
            for (var i = 0; i < 3; i++)
            {
                float low = b.min[i] - from[i], high = b.max[i] - from[i];
                if (Mathf.Abs(dir[i]) < 1e-6f)
                {
                    if (low > 0f || high < 0f)
                        return false;
                    continue;
                }
                float a = low / dir[i], z = high / dir[i];
                into = Mathf.Max(into, Mathf.Min(a, z));
                outOf = Mathf.Min(outOf, Mathf.Max(a, z));
            }
            return into <= outOf && outOf > 0f;
        }

        /// <summary>Whether the line crosses this window, and how far along. Both in the car's own space.</summary>
        bool Crosses(int k, Vector3 from, Vector3 dir, out float far)
        {
            var corners = shape.corners[k];
            var steep = Vector3.Dot(dir, shape.outward[k]);
            far = 0f;
            if (Mathf.Abs(steep) < 1e-4f)
                return false;
            far = Vector3.Dot(corners[0] - from, shape.outward[k]) / steep;
            if (far <= 0f)
                return false;
            var p = from + dir * far - corners[0];
            float x = Vector3.Dot(p, across[k]), y = Vector3.Dot(p, along[k]);
            // inside its outline if a line from the point to the side crosses the edge an odd number of times
            var inside = false;
            for (int i = 0, j = corners.Length - 1; i < corners.Length; j = i++)
            {
                Vector3 a = corners[i] - corners[0], b = corners[j] - corners[0];
                float ax = Vector3.Dot(a, across[k]), ay = Vector3.Dot(a, along[k]), bx = Vector3.Dot(b, across[k]), by = Vector3.Dot(b, along[k]);
                if (ay > y != by > y && x < (bx - ax) * (y - ay) / (by - ay) + ax)
                    inside = !inside;
            }
            return inside;
        }

        /// <summary>What a straight shot from `from` does to this car. In the world; dir is one metre long.</summary>
        public Way Path(Vector3 from, Vector3 dir)
        {
            var way = new Way { enter = -1, exit = -1 };
            var o = transform.InverseTransformPoint(from);
            var d = transform.InverseTransformDirection(dir);
            var first = float.PositiveInfinity;
            for (var k = 0; k < shape.corners.Length; k++)
                if (Vector3.Dot(d, shape.outward[k]) < 0f && Crosses(k, o, d, out var far) && far < first)
                    (first, way.enter) = (far, k);
            var low = Box(shape.lower, o, d, out var lowIn, out _);
            if (way.enter < 0 || low && lowIn < first)
                return way;                     // no window, or the metal below them comes first
            way.through = true;
            way.enterAt = first;
            var leave = float.PositiveInfinity;
            for (var k = 0; k < shape.corners.Length; k++)
                if (k != way.enter && Vector3.Dot(d, shape.outward[k]) > 0f && Crosses(k, o, d, out var far) && far > first && far < leave)
                    (leave, way.exit) = (far, k);
            Box(shape.body, o, d, out _, out var bodyOut);
            if (low && lowIn < leave)
            {
                // down into the seats and the doors from inside
                way.exit = -1;
                way.stop = Mathf.Min(lowIn + IntoSeats, bodyOut);
            }
            else if (way.exit >= 0)
            {
                way.leaves = true;
                way.stop = leave;
            }
            else
                way.stop = Mathf.Max(bodyOut, first);      // the roof or a pillar, from inside
            return way;
        }

        /// <summary>A bullet took this way: its windows crack or break.</summary>
        public void Shot(Way way, Vector3 from, Vector3 dir)
        {
            if (!way.through)
                return;
            Break(way.enter, transform.InverseTransformPoint(from + dir * way.enterAt), dir, true);
            if (way.leaves)
                Break(way.exit, transform.InverseTransformPoint(from + dir * way.stop), dir, true);
        }

        /// <summary>One bullet through a window, at this place in the car's own space, flying this way in the world. tell: it happened here, so others have to hear of it.</summary>
        public void Break(int pane, Vector3 at, Vector3 going, bool tell)
        {
            if (pane < 0 || pane >= state.Length || state[pane] >= 2)
                return;
            state[pane]++;
            var part = parts[pane] ? parts[pane] : transform;
            var normal = transform.TransformDirection(shape.outward[pane]);
            if (going == Vector3.zero)
                going = -normal;                // somebody else's bullet: from outside
            if (Vector3.Dot(normal, going) > 0f)
                normal = -normal;               // towards whoever shot
            if (state[pane] == 1)
                cracks[pane] = Fx.GlassCrack(transform.TransformPoint(at), normal, part);
            else
            {
                if (cracks[pane])
                    Destroy(cracks[pane]);
                if (parts[pane])
                    parts[pane].gameObject.SetActive(false);
                Fx.GlassShatter(transform.TransformPoint(Middle(pane, out var size)), normal, size, going);
            }
            if (tell)
                Broke?.Invoke(this, pane, at);
        }

        /// <summary>The middle of a window in the car's own space, and how wide and high it is.</summary>
        Vector3 Middle(int k, out Vector2 size)
        {
            var corners = shape.corners[k];
            Vector2 least = Vector2.zero, most = Vector2.zero;
            foreach (var c in corners)
            {
                var p = new Vector2(Vector3.Dot(c - corners[0], across[k]), Vector3.Dot(c - corners[0], along[k]));
                (least, most) = (Vector2.Min(least, p), Vector2.Max(most, p));
            }
            size = most - least;
            var mid = (least + most) / 2f;
            return corners[0] + across[k] * mid.x + along[k] * mid.y;
        }

        // ================================================================= for a bullet that's followed hit by hit (PlayerGuns)
        /// <summary>
        /// Before each thing a bullet hits, `far` from `from`: has it ended inside a car before that? Then `end` is where. It also notices
        /// when the bullet has left the car again.
        /// </summary>
        public static bool EndsBefore(ref Pass pass, Vector3 from, Vector3 dir, float far, out End end)
        {
            end = default;
            if (!pass.car)
                return false;
            if (Vector3.Dot(pass.stopAt - from, dir) >= far)
                return false;
            if (pass.leaves)
            {
                (pass.left, pass.car) = (pass.car, null);
                return false;
            }
            end = new End { hit = true, metal = true, point = pass.stopAt, normal = -dir, on = pass.car.transform };
            return true;
        }

        /// <summary>
        /// A bullet hit something solid. True: it's a car and the bullet goes on, through a window or because it's already inside.
        /// False: it stops here. metal: on a car.
        /// </summary>
        public static bool GoesOn(ref Pass pass, RaycastHit h, Vector3 from, Vector3 dir, bool shoot, out bool metal)
        {
            metal = false;
            var g = Of(h.collider, h.point);
            if (!g)
                return false;
            if (g == pass.car || g == pass.left)
                return true;
            if (pass.car)
                return false;                   // two cars in each other
            var way = g.Path(from, dir);
            metal = !way.through;
            if (metal)
                return false;
            if (shoot)
                g.Shot(way, from, dir);
            (pass.car, pass.stopAt, pass.leaves) = (g, from + dir * way.stop, way.leaves);
            return true;
        }

        // ================================================================= for eyes and for computer players' bullets
        /// <summary>
        /// Follows a straight line through the world, and through any car windows on it. shoot: it's a bullet, and breaks them.
        /// </summary>
        public static End Flight(Vector3 from, Vector3 to, bool shoot)
        {
            var far = Vector3.Distance(from, to);
            var clear = new End { point = to };
            if (far < 0.001f)
                return clear;
            var dir = (to - from) / far;
            var count = Physics.RaycastNonAlloc(from, dir, hits, far, 1 << Layers.World, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, 0, count, byNearest);
            var pass = new Pass();
            for (var i = 0; i < count; i++)
            {
                var h = hits[i];
                if (EndsBefore(ref pass, from, dir, h.distance, out var inside))
                    return inside;
                if (GoesOn(ref pass, h, from, dir, shoot, out var metal))
                    continue;
                return new End { hit = true, metal = metal, point = h.point, normal = h.normal, on = h.collider.transform };
            }
            return EndsBefore(ref pass, from, dir, far - 0.02f, out var last) ? last : clear;
        }

        /// <summary>Can somebody at a see b? Walls and metal are in the way, windows aren't.</summary>
        public static bool Sees(Vector3 a, Vector3 b) => !Flight(a, b, false).hit;
    }
}
