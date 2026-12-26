using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace DeadSix
{
    /// <summary>
    /// Turns one bone a little further than the animation did. Not every animation moves every bone, so it remembers what it
    /// did itself: otherwise the turns would add up, frame after frame.
    /// </summary>
    public class BoneTurn
    {
        readonly Transform bone;
        readonly Quaternion rest;
        readonly Vector3 right, up;         // the model's right-hand side and up, in the bone's own directions
        Quaternion clean, wrote;

        public BoneTurn(Transform bone, Transform model)
        {
            this.bone = bone;
            rest = clean = wrote = bone.localRotation;
            right = (Quaternion.Inverse(bone.rotation) * model.right).normalized;
            up = (Quaternion.Inverse(bone.rotation) * model.up).normalized;
        }

        static bool Same(Quaternion a, Quaternion b) =>
            Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y) + Mathf.Abs(a.z - b.z) + Mathf.Abs(a.w - b.w) < 1e-5f;

        /// <summary>Call this once a frame before turning: finds out where the animation wants the bone.</summary>
        public void Read()
        {
            if (!Same(bone.localRotation, wrote))
                clean = bone.localRotation;
        }

        /// <summary>How far the animation itself has turned it from the resting pose, in degrees.</summary>
        public float Already => Quaternion.Angle(rest, clean);

        public void Turn(Quaternion by)
        {
            bone.localRotation = clean * by;
            wrote = bone.localRotation;
        }

        /// <summary>Forward and down for positive angles, in degrees. aside: to the model's right.</summary>
        public void Nod(float angle, float aside = 0f) => Turn(Quaternion.AngleAxis(aside, up) * Quaternion.AngleAxis(angle, right));
    }

    /// <summary>
    /// What a zombie does with its head on top of whatever animation is playing: the jaw moves along with its voice, and the
    /// head jerks from side to side now and then while it closes in on you. The numbers come from the Godot version's
    /// zombie_jaw.gd and head_twitch.gd.
    /// </summary>
    public class ZombieFace
    {
        const float Wide = 24f;                 // degrees the loudest part of a scream adds

        readonly float most, slack;             // how far the jaw ever opens, and how far it hangs open when quiet
        readonly BoneTurn jaw, head;
        readonly float pace = Random.Range(0.8f, 1.3f);
        float clock = Random.value * 10f;
        string voice;                           // what it's saying, see Mouths
        float said, speed, open;

        float wait = Random.Range(0.4f, 2.5f), jerk, side = 1f;
        int jerks;                              // left in this burst
        Vector2 now, to;                        // how far the head is turned and tilted, and where it's going

        public ZombieFace(Dictionary<string, Transform> bones, Transform model, bool heavy)
        {
            (slack, most) = heavy ? (9f, 48f) : (2f, 38f);          // the brute's mouth hangs open, and he screams wider
            jaw = new BoneTurn(bones["jaw"], model);
            head = new BoneTurn(bones["head"], model);
        }

        public void Say(string sound, float pitch)
        {
            voice = Mouths.Open(sound);
            said = 0f;
            speed = pitch;
        }

        /// <summary>After the animation has moved the bones.</summary>
        public void Update(float dt, bool twitching)
        {
            Jaw(Mathf.Min(dt, 0.1f));
            Twitch(Mathf.Min(dt, 0.05f), twitching);
        }

        void Jaw(float dt)
        {
            clock += dt * pace;
            // in between: slack, with a slow chewing twitch now and then
            var want = slack + 2f * Mathf.Sin(clock * 1.7f) + 6f * Mathf.Max(0f, Mathf.Sin(clock * 0.9f)) * Mathf.Max(0f, Mathf.Sin(clock * 9f));
            if (voice != null)
            {
                said += dt * speed;
                var i = (int)(said * Mouths.Rate);
                if (i < voice.Length)
                    want = (voice[i] - '0') / 9f * Wide + slack - 2f;
                else
                    voice = null;
            }
            open = Mathf.Lerp(open, want, Calc.Toward(22f, dt));
            jaw.Read();
            jaw.Nod(Mathf.Clamp(open, 0f, Mathf.Max(0f, most - jaw.Already)));
        }

        void Twitch(float dt, bool on)
        {
            if (jerks > 0)
            {
                jerk -= dt;
                if (jerk <= 0f && --jerks > 0)
                {
                    side = -side;
                    to = new Vector2(side * Random.Range(9f, 22f), Random.Range(-9f, 9f));
                    jerk = Random.Range(0.05f, 0.12f);
                }
                else if (jerks == 0)
                {
                    to = Vector2.zero;
                    wait = Random.Range(1f, 3.2f);
                }
            }
            else if (on)
            {
                wait -= dt;
                if (wait <= 0f)
                {
                    jerks = Random.Range(3, 8);
                    jerk = 0f;
                }
            }
            // fast: a twitch, not a turn
            now = Vector2.Lerp(now, to, Calc.Toward(38f, dt));
            head.Read();
            head.Turn(Quaternion.AngleAxis(now.x, Vector3.up) * Quaternion.AngleAxis(now.y, Vector3.forward));
        }
    }
}
