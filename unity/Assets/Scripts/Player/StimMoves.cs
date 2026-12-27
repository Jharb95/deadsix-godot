using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// Jabbing a perk into your leg: up with the thumb already under the safety cap, flick it off, a quick turn that shows the
    /// needle end, slammed down into the thigh with the thumb on the button, held while it drains, pulled out and dropped.
    /// Timed and posed after the stim in Modern Warfare (2019), frame by frame: archive.org youtube-KzXo-f29fWQ at 88.1 s and
    /// youtube-Dae2f9Rs7Ek at 80 s. The hand is held like around a cup, palm side to the eye, so you see the window and the
    /// thumb. The fingers were fitted to the model by tools/soldier/fit_stim.py. Your own hands and other soldiers use the same.
    /// </summary>
    public static class StimMoves
    {
        /// <summary>Seconds for all of it. Everything else here is a share of that, 0..1.</summary>
        public const float Time = 1.75f;
        public const float CapOff = 0.19f / Time, Jab = 0.62f / Time;
        const float Pressed = 0.72f / Time, Empty = 1.10f / Time, LetGo = 1.24f / Time, Out = 1.36f / Time, Gone = 1.68f / Time;

        /// <summary>The model hangs by the middle of the grip.</summary>
        static readonly Vector3 grip = new Vector3(0, 0.104f, 0);
        public static readonly Place Inside = new Place(-grip, Quaternion.identity);

        /// <summary>Where your gun goes meanwhile, added to how it's held.</summary>
        public static readonly Vector3 GunAside = new Vector3(0.07f, -0.06f, 0.03f), GunTurn = new Vector3(-0.10f, -0.10f, 0.12f);

        /// <summary>
        /// When (seconds), where the middle of the grip is, seen from the eyes, and turned how (degrees: x below 0 tips the top
        /// away from you, z above 0 leans it to the left). It flows through these without stopping, except where it hits.
        /// </summary>
        readonly struct Key
        {
            public readonly float t;
            public readonly Vector3 at, turn;
            public readonly bool hit;

            public Key(float t, Vector3 at, Vector3 turn, bool hit = false)
            {
                this.t = t / Time;
                this.at = at;
                this.turn = turn;
                this.hit = hit;
            }
        }

        static readonly Key[] keys =
        {
            new Key(0.00f, new Vector3(-0.055f, -0.340f, -0.330f), new Vector3(-30, 0, 14)),
            new Key(0.13f, new Vector3(-0.066f, -0.142f, -0.400f), new Vector3(-14, 0, 5)),        // the thumb is under the cap
            new Key(0.20f, new Vector3(-0.070f, -0.118f, -0.405f), new Vector3(-10, 0, 3)),
            new Key(0.32f, new Vector3(-0.078f, -0.092f, -0.405f), new Vector3(-6, 0, 6)),         // it floats up after the cap
            new Key(0.43f, new Vector3(-0.088f, -0.018f, -0.415f), new Vector3(-2, 4, 27)),        // raised, needle end in view
            new Key(0.52f, new Vector3(-0.058f, -0.020f, -0.410f), new Vector3(-8, 4, 25)),
            new Key(0.62f, new Vector3(-0.030f, -0.120f, -0.335f), new Vector3(-22, 0, 10), true), // in the leg
            new Key(0.70f, new Vector3(-0.029f, -0.108f, -0.338f), new Vector3(-21, 0, 10)),
            new Key(0.80f, new Vector3(-0.030f, -0.114f, -0.337f), new Vector3(-22, 0, 10)),       // leaning on it
            new Key(1.10f, new Vector3(-0.034f, -0.117f, -0.337f), new Vector3(-22, 0, 9)),
            new Key(1.26f, new Vector3(-0.042f, -0.111f, -0.340f), new Vector3(-20, 0, 9)),
            new Key(1.42f, new Vector3(-0.075f, -0.055f, -0.395f), new Vector3(-15, 0, 12)),       // pulled out
            new Key(1.52f, new Vector3(-0.115f, -0.070f, -0.390f), new Vector3(-10, 0, 8)),
            new Key(1.75f, new Vector3(-0.190f, -0.370f, -0.330f), new Vector3(-20, 0, 0)),        // and away
        };

        /// <summary>A curve through all the keys, with the speed carried over from one to the next.</summary>
        public static Place At(float t)
        {
            var i = 0;
            while (i < keys.Length - 2 && t > keys[i + 1].t)
                i++;
            Key a = keys[i], b = keys[i + 1];
            var long_ = b.t - a.t;
            var k = Mathf.Clamp01((t - a.t) / long_);
            float k2 = k * k, k3 = k2 * k;
            float from = 2f * k3 - 3f * k2 + 1f, to = 3f * k2 - 2f * k3, leave = (k3 - 2f * k2 + k) * long_, arrive = (k3 - k2) * long_;
            Speed(i, out var va, out var ta);
            Speed(i + 1, out var vb, out var tb);
            // it doesn't slow down before it hits: it arrives as fast as it came
            if (b.hit)
                (vb, tb) = ((b.at - a.at) / long_ * 1.6f, (b.turn - a.turn) / long_ * 1.2f);
            var turn = a.turn * from + b.turn * to + ta * leave + tb * arrive;
            return new Place(a.at * from + b.at * to + va * leave + vb * arrive, Calc.Turn(turn * Mathf.Deg2Rad));
        }

        static void Speed(int i, out Vector3 at, out Vector3 turn)
        {
            at = turn = Vector3.zero;
            if (i == 0 || i == keys.Length - 1 || keys[i].hit)
                return;
            Key a = keys[i - 1], b = keys[i + 1];
            at = (b.at - a.at) / (b.t - a.t);
            turn = (b.turn - a.turn) / (b.t - a.t);
        }

        // ================================================================= the hand
        /// <summary>The left hand round it, seen from the eyes.</summary>
        public static Hand Hold(float t)
        {
            var under = Grips.Get("stim", "under");
            var up = Grips.Get("stim", "up");
            var over = Grips.Get("stim", "over");
            // the thumb: snaps up with the cap, comes over onto the button on the way down, pushes it in, springs off it at the end
            var hand = t < 0.36f / Time ? Grips.Blend(under, up, Calc.Smooth(CapOff - 0.01f, CapOff + 0.025f, t))
                : t < Jab ? Grips.Blend(up, over, Calc.Smooth(0.42f / Time, 0.60f / Time, t))
                : t < LetGo ? Grips.Blend(over, Grips.Get("stim", "press"), Calc.Smooth(Jab, Pressed, t))
                : Grips.Blend(Grips.Get("stim", "press"), up, 0.8f * Calc.Smooth(LetGo, Out, t));
            var at = At(t) * Inside;
            return new Hand(at * hand.wrist, hand.fingers);
        }

        /// <summary>
        /// Your own eyes only see it slam down out of view. Seen from outside it has to end at the thigh: this much further,
        /// in the soldier's own axes (x to the left, z ahead).
        /// </summary>
        public static Vector3 ToThigh(float t) =>
            new Vector3(0.07f, -0.50f, -0.17f) * (Calc.Smooth(0.46f / Time, Jab, t) * (1f - Calc.Smooth(1.28f / Time, 1.50f / Time, t)));

        /// <summary>0: the hand is still on the gun, 1: it's on the injector.</summary>
        public static float InHand(float t) => t < 0f ? 0f : Calc.Ease(Mathf.Clamp01(Mathf.Min(t / 0.05f, (1f - t) / 0.08f)));

        // ================================================================= the injector itself
        const float CapHeavy = 5.5f;                    // it falls a bit slower than a real one, or you'd never see it
        static readonly Vector3 capMiddle = new Vector3(0, 0.175f, 0);
        const float Floor = 0.079f, Full = 0.122f;      // the medicine in the window, from and to (metres above the needle end)
        const float ButtonDown = 0.006f;

        /// <summary>One in somebody's hand: its cap comes off, the button goes down, it drains.</summary>
        public class Model
        {
            public readonly Transform root;
            readonly Transform space, cap, button, fluid, stopper, needle;

            public Model(Transform space, int layer)
            {
                this.space = space;
                root = LeftHand.Thing("stim", space, layer);
                cap = Looks.Part(root, "Cap");
                button = Looks.Part(root, "Button");
                fluid = Looks.Part(root, "Fluid");
                stopper = Looks.Part(root, "Stopper");
                needle = Looks.Part(root, "Needle");
            }

            /// <summary>The perk's color, on the cap and in the window.</summary>
            public void Paint(Color color)
            {
                Looks.Tint(cap.gameObject, color);
                Looks.Tint(fluid.gameObject, color);
            }

            /// <summary>from: where the eyes are in the space it's in. t below 0: put away.</summary>
            public void Show(float t, Place from)
            {
                var seen = t >= 0f && t < Gone;
                root.gameObject.SetActive(seen);
                if (!seen)
                    return;
                Axes.Put(root, from * At(t));
                Put(button, new Vector3(0, -ButtonDown * Calc.Smooth(Jab, Pressed, t) * (1f - Calc.Smooth(LetGo, Out, t)), 0));
                var drained = Calc.Smooth(Pressed, Empty, t);
                var left = Mathf.Lerp(1f, 0.04f, drained);
                fluid.localScale = new Vector3(1, left, 1);
                Put(fluid, new Vector3(0, Floor * (1f - left), 0));
                Put(stopper, new Vector3(0, (Floor - Full) * (1f - left), 0));
                needle.gameObject.SetActive(t >= Jab);
                Fly(from, (t - CapOff) * Time);
            }

            /// <summary>Flicked off, the cap tumbles away on its own while the hand moves on.</summary>
            void Fly(Place eyes, float after)
            {
                cap.gameObject.SetActive(after < 0.6f);
                if (after <= 0f)
                {
                    Put(cap, Vector3.zero);
                    cap.localRotation = Quaternion.identity;
                    return;
                }
                var was = eyes * (At(CapOff) * Inside);
                var middle = was * capMiddle + eyes.turn * (new Vector3(0.10f, 0.95f, -0.12f) * after + Vector3.down * (0.5f * CapHeavy * after * after));
                var turn = was.turn * Calc.Turn(new Vector3(-9f, 2.5f, -5f) * after);
                cap.SetPositionAndRotation(space.TransformPoint(Axes.Flip(middle - turn * capMiddle)), space.rotation * Axes.Flip(turn));
            }

            static void Put(Transform part, Vector3 at) => part.localPosition = Axes.Flip(at);
        }
    }
}
