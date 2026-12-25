using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// The M870's reload: one shell at a time, the way a real Remington 870 is loaded.
    ///
    /// Shot empty: the pump comes back, the first shell is dropped in at the side and the pump shuts on it.
    /// Every other shell goes in underneath: the hand fetches it from the belt, its nose lifts the flap
    /// (the "lifter") and the thumb pushes it into the tube until it clicks.
    ///
    /// How far along it is, is one number: the step (below) plus 0..1 through that step.
    /// The two Tube steps are the same; they take turns so you can tell one shell from the next.
    /// </summary>
    public static class ShellReload
    {
        public const int Open = 0, Port = 1, Close = 2, Reach = 3, TubeA = 4, TubeB = 5, Finish = 6, Settle = 7;

        static readonly float[] seconds = { 0.31f, 1.01f, 0.44f, 0.21f, 0.65f, 0.65f, 0.39f, 0.36f };       // for each step
        // when, within a step, the shell is in the gun and counts
        const float PortIn = 0.76f;
        const float TubeIn = 0.86f;
        public const float Pump = 0.075f;           // the pump is racked this far, in metres (the same as after a shot)
        const float Hurry = 1.6f;                   // the last step is this much faster when you want to shoot

        public const float ShellLength = 0.058f;
        static readonly Vector3 lifterAt = new Vector3(0, -0.039f, -0.021f);        // the flap's hinge
        const float LifterUp = 0.30f;               // how far it swings up, in radians

        /// <summary>Where the shell is at a moment: its place in the gun's space, and how many degrees its nose is up.</summary>
        readonly struct Key
        {
            public readonly float when;
            public readonly Vector3 at;
            public readonly float noseUp;

            public Key(float when, float x, float y, float z, float noseUp)
            {
                this.when = when;
                at = new Vector3(x, y, z);
                this.noseUp = noseUp;
            }
        }

        // into the tube, passing in front of the trigger guard
        static readonly Key[] tubePath =
        {
            new Key(0.48f, -0.095f, -0.165f, -0.085f, 24f),
            new Key(0.59f, -0.045f, -0.108f, -0.100f, 30f),
            new Key(0.69f, -0.012f, -0.074f, -0.090f, 32f),
            new Key(0.77f, 0f, -0.050f, -0.088f, 20f),
            new Key(TubeIn, 0f, -0.036f, -0.108f, 2f),
        };
        const float TubeFetch = 0.36f;              // hand is at the belt
        static readonly Vector3 tubeDeep = new Vector3(0, -0.027f, -0.185f);        // out of sight inside the tube
        static readonly Vector3 away = new Vector3(-0.045f, -0.080f, -0.010f);      // after its last push, the hand drops down and away this far

        // and over the top into the open side
        const float PortFetch = 0.33f;
        static readonly Key[] portPath =
        {
            new Key(0.57f, -0.020f, 0.095f, -0.062f, 0f),
            new Key(0.68f, 0.034f, 0.050f, -0.070f, 0f),
            new Key(PortIn, 0.019f, 0.006f, -0.072f, 0f),
        };
        static readonly Vector3 inPort = new Vector3(0.008f, 0f, -0.074f);
        static readonly Vector3 portAway = new Vector3(-0.050f, 0.085f, -0.050f);

        public static float Seconds(int step) => seconds[step];

        public static int Step(float t) => Mathf.Clamp((int)t, Open, Settle);

        /// <summary>
        /// Move along by delta seconds. missing: how many shells are still to go in.
        /// Returns the new number, or -1 when the reload is over. Never skips a step.
        /// hurry: load only the shell that's in the hand, if there is one.
        /// </summary>
        public static float Advance(float t, float delta, int missing, bool hurry)
        {
            var s = Step(t);
            if (s == Port && t < Port + PortIn || (s == TubeA || s == TubeB) && t < s + TubeIn)
                missing--;                  // the one in the hand will be in by the end of this step
            var more = missing > 0 && !hurry;
            var p = t - s + delta * (hurry && s >= Finish ? Hurry : 1f) / seconds[s];
            if (p < 1f)
                return s + p;
            switch (s)
            {
                case Open: s = Port; break;
                case Port: s = Close; break;
                case Close: s = more ? Reach : Settle; break;
                case Reach: s = more ? TubeA : Finish; break;
                case TubeA: s = more ? TubeB : Finish; break;
                case TubeB: s = more ? TubeA : Finish; break;
                default: return -1f;
            }
            return s + Mathf.Min((p - 1f) * 0.5f, 0.05f);
        }

        /// <summary>Has a shell just gone in, between these two moments?</summary>
        public static bool WentIn(float before, float now)
        {
            var s = Step(before);
            if (s != Port && s != TubeA && s != TubeB)
                return false;
            var at = s + (s == Port ? PortIn : TubeIn);
            return before < at && (now >= at || now < 0f || Step(now) != s);
        }

        /// <summary>How the gun is tipped: x = belly towards you (loading the tube), y = its open side towards you.</summary>
        public static Vector2 Lean(float t)
        {
            var s = Step(t);
            return s <= Close ? new Vector2(0, 1) : s <= TubeB ? new Vector2(1, 0) : Vector2.zero;
        }

        /// <summary>The gun gives a little each time something is pushed into it. x: up, y: back towards you, in metres.</summary>
        public static Vector2 Jolt(float t)
        {
            var p = t - Step(t);
            switch (Step(t))
            {
                case Open: return new Vector2(0, 0.012f * Calc.Bump(p, 0.35f, 0.6f));
                case Port: return new Vector2(-0.005f * Calc.Bump(p, PortIn - 0.03f, 0.18f), 0);
                case Close: return new Vector2(0, -0.012f * Calc.Bump(p, 0.62f, 0.38f));
                case TubeA: return new Vector2(0.006f, -0.008f) * Calc.Bump(p, 0.68f, 0.26f);
                case TubeB: return new Vector2(0.005f, -0.009f) * Calc.Bump(p, 0.67f, 0.28f);
            }
            return Vector2.zero;
        }

        /// <summary>The left hand, the shell, the pump and the flap at moment t. hold: the left hand on the pump.</summary>
        public static void Pose(ReloadPose to, Hand hold, float t, Vector3 pouch)
        {
            var s = Step(t);
            var p = Mathf.Clamp01(t - s);
            var tube = Grips.Get("shell", "L_tube");
            var push = Grips.Get("shell", "L_push");
            var over = Grips.Get("shell", "L_port");
            var back = hold.Moved(new Vector3(0, 0, Pump));
            var last = Held(tubePath[tubePath.Length - 1], tube);
            var under = last.Moved(away);
            var above = Held(new Key(0, portAway.x, portAway.y, portAway.z, 0), over);
            var pump = 0f;
            var left = hold;
            switch (s)
            {
                case Open:
                    pump = Calc.Smooth(0.15f, 0.85f, p);
                    left = hold.Moved(new Vector3(0, 0, Pump * pump));
                    break;
                case Port:
                {
                    pump = 1f;
                    path.Clear();
                    path.Add(-0.2f, back.wrist).Add(0f, back.wrist).Add(PortFetch, AtPouch(pouch, over, 0f));
                    foreach (var k in portPath)
                        path.Add(k.when, Held(k, over));
                    path.Add(1f, above).Add(1.2f, above);
                    var wrist = path.At(p);
                    var fingers = Fingers(back, over, Calc.Smooth(0.05f, PortFetch, p), 0.7f);
                    left = new Hand(wrist, Grips.Open(fingers, Calc.Smooth(PortIn - 0.03f, PortIn + 0.08f, p) * 0.5f));
                    if (p > PortFetch && p < PortIn)
                        Show(to, wrist * over.wrist.Inverse());
                    else if (p >= PortIn)
                        Show(to, new Place(Vector3.Lerp(portPath[portPath.Length - 1].at, inPort, Calc.Smooth(PortIn, PortIn + 0.10f, p)), Quaternion.identity));
                    break;
                }
                case Close:
                {
                    var shut = Calc.Smooth(0.58f, 0.86f, p);
                    pump = 1f - shut;
                    var get = Calc.Smooth(0f, 0.52f, p);
                    path.Clear();
                    path.Add(-0.3f, above).Add(0f, above).Add(0.52f, back.wrist).Add(0.8f, back.wrist);
                    left = new Hand(path.At(Mathf.Min(p, 0.52f)), Grips.Open(Fingers(over, back, get, 0.6f), 0.5f * (1f - get)))
                        .Moved(new Vector3(0, 0, -Pump * shut));
                    if (shut < 0.95f)       // the bolt takes it along
                        Show(to, new Place(inPort + new Vector3(-0.008f, 0, -0.095f) * shut, Quaternion.identity));
                    break;
                }
                case Reach:
                    path.Clear();
                    path.Add(-0.5f, hold.wrist).Add(0f, hold.wrist).Add(1f, under).Add(1.7f, AtPouch(pouch, tube, 20f));
                    left = new Hand(path.At(p), Grips.Open(Fingers(hold, tube, p, 0f), 0.5f * Calc.Smooth(0f, 0.5f, p)));
                    break;
                case TubeA:
                case TubeB:
                {
                    var belt = AtPouch(pouch, tube, 20f);
                    path.Clear();
                    path.Add(TubeIn - 1f, last).Add(0f, under).Add(TubeFetch, belt);
                    foreach (var k in tubePath)
                        path.Add(k.when, Held(k, tube));
                    path.Add(1f, under).Add(1f + TubeFetch, belt);
                    var wrist = path.At(p);
                    var thumb = Calc.Smooth(0.70f, TubeIn, p) * (1f - Calc.Smooth(TubeIn + 0.03f, 1f, p));
                    var closed = Calc.Smooth(TubeFetch - 0.12f, TubeFetch, p) * (1f - Calc.Smooth(TubeIn - 0.02f, 1f, p));
                    left = new Hand(wrist, Grips.Open(Fingers(tube, push, thumb, 0f), 0.5f * (1f - closed)));
                    var gone = Calc.Smooth(0.76f, TubeIn + 0.02f, p);
                    if (p > TubeFetch && gone < 1f)
                        Show(to, Place.Between(wrist * tube.wrist.Inverse(), new Place(tubeDeep, Quaternion.identity), gone));
                    to.lifter = LifterUp * Calc.Smooth(0.62f, 0.72f, p) * (1f - Calc.Smooth(0.90f, 0.98f, p));
                    break;
                }
                case Finish:
                {
                    var k = Calc.Smooth(0f, 0.85f, p);
                    path.Clear();
                    path.Add(-0.3f, last).Add(0f, under).Add(0.85f, hold.wrist).Add(1.1f, hold.wrist);
                    left = new Hand(path.At(Mathf.Min(p, 0.85f)), Grips.Open(Fingers(tube, hold, k, 0f), 0.5f * (1f - k)));
                    break;
                }
            }
            to.left = left;
            to.pump = pump;
        }

        /// <summary>Where the flap goes when it's turned up by this much.</summary>
        public static Place Lifter(float turn)
        {
            var q = Calc.About(Vector3.right, turn);
            return new Place(lifterAt - q * lifterAt, q);
        }

        static void Show(ReloadPose to, Place shell)
        {
            to.shellSeen = true;
            to.shell = shell;
        }

        /// <summary>The wrist when the shell in the hand is at this key of a path.</summary>
        static Place Held(Key key, Hand grip) => new Place(key.at, Calc.About(Vector3.right, key.noseUp * Mathf.Deg2Rad)) * grip.wrist;

        static Place AtPouch(Vector3 pouch, Hand grip, float noseUp) =>
            new Place(pouch, Calc.About(Vector3.right, noseUp * Mathf.Deg2Rad) * grip.wrist.turn);

        static Quaternion[] Fingers(Hand a, Hand b, float k, float open) => Grips.Fingers(a.fingers, b.fingers, k, open * Mathf.Sin(k * Mathf.PI));

        static readonly Path path = new Path();

        /// <summary>
        /// A smooth way through a list of places that doesn't stop at each one. The first and last only
        /// say how fast to come in and go out.
        /// </summary>
        class Path
        {
            readonly float[] when = new float[12];
            readonly Place[] place = new Place[12];
            int count;

            public void Clear() => count = 0;

            public Path Add(float t, Place p)
            {
                when[count] = t;
                place[count++] = p;
                return this;
            }

            public Place At(float t)
            {
                var i = 1;
                while (i < count - 3 && t > when[i + 1])
                    i++;
                var span = when[i + 1] - when[i];
                var k = Mathf.Clamp01((t - when[i]) / span);
                var at = Curve(place[i - 1].at, place[i].at, place[i + 1].at, place[i + 2].at, k, span, when[i - 1] - when[i], when[i + 2] - when[i]);
                return new Place(at, Quaternion.Slerp(place[i].turn, place[i + 1].turn, k));
            }

            // a curve from a to b, with the points before and after it, and the moments they belong to
            static Vector3 Curve(Vector3 before, Vector3 a, Vector3 b, Vector3 after, float k, float tb, float tBefore, float tAfter)
            {
                var t = tb * k;
                var a1 = Vector3.LerpUnclamped(before, a, (t - tBefore) / -tBefore);
                var a2 = Vector3.LerpUnclamped(a, b, t / tb);
                var a3 = Vector3.LerpUnclamped(b, after, (t - tb) / (tAfter - tb));
                var b1 = Vector3.LerpUnclamped(a1, a2, (t - tBefore) / (tb - tBefore));
                var b2 = Vector3.LerpUnclamped(a2, a3, t / tAfter);
                return Vector3.LerpUnclamped(b1, b2, t / tb);
            }
        }
    }
}
