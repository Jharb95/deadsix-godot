using System;
using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// The wheel and the ball, with their real sizes and weight: nothing decides beforehand which number it will be. The dealer spins the
    /// wheel one way and the ball the other. The ball rolls along the upper track until it's too slow to stay there (the track leans
    /// inwards), runs down the slope, bounces off the metal studs, then off the thin walls between the pockets, and comes to rest in one of them.
    /// Works in small steps of its own, so it's the same at any frame rate. y is up, in metres, from the bottom of the bowl.
    /// </summary>
    public class RouletteBall
    {
        const float Edge = 0.206f, EdgeTop = 0.026f;                              // the upright outer side of the pockets
        // the shape of the bowl from the middle outwards: distance and height. An 81 cm wheel, as casinos use
        public static readonly Vector2[] profile =
        {
            new Vector2(0f, 0.075f), new Vector2(0.05f, 0.066f), new Vector2(0.150f, 0.030f), new Vector2(0.158f, 0.010f),       // the cone, and its foot
            new Vector2(Edge, 0.008f), new Vector2(Edge + 0.0002f, EdgeTop),                                                           // the floor of the pockets
            new Vector2(0.252f, 0.036f), new Vector2(0.256f, 0.040f), new Vector2(0.345f, 0.066f), new Vector2(0.368f, 0.078f),   // the ring with the numbers | the slope that stands still, the track
        };
        public const float Ball = 0.0095f, Turns = 0.254f, Rim = 0.372f;         // the ball's radius; inside this the wheel turns; the wall around the track
        public const float PocketIn = 0.158f, PocketOut = Edge, WallTop = 0.024f;
        public const int Pockets = 37, Studs = 8;
        public const float StudAt = 0.302f, StudLong = 0.021f, StudWide = 0.0045f, StudTall = 0.009f;
        const float Step = 1f / 2400f, Gravity = 9.81f;

        public Vector3 at, speed;
        public float angle, spin;                   // the wheel: radians, and radians a second
        public int pocket = -1;                     // where the ball lies, counted counterclockwise from the zero, or -1
        public float hit;                           // how hard it bounced since the last time you looked, for the sounds. Set it to 0
        public bool hitStud;                        // off a stud, not a pocket
        public bool Rolls => onTrack && pocket < 0; // still up there

        bool onTrack;
        float left, still;

        /// <summary>The numbers go clockwise, the angles here the other way.</summary>
        public int Number => pocket < 0 ? -1 : Roulette.wheel[(Pockets - pocket) % Pockets];

        /// <summary>A new spin.</summary>
        /// <param name="roll">numbers from 0 to 1: the dealer's hand is never the same twice</param>
        public void Launch(Func<float> roll)
        {
            var a = roll() * Mathf.PI * 2f;
            var r = Rim - Ball;
            at = new Vector3(Mathf.Cos(a) * r, Height(r, out _) + Ball, Mathf.Sin(a) * r);
            var fast = Mathf.Lerp(3.0f, 3.9f, roll());
            speed = new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a)) * fast;
            spin = -Mathf.Lerp(1.9f, 2.7f, roll());
            pocket = -1;
            still = hit = left = 0f;
            onTrack = true;
        }

        /// <summary>The dealer keeps the wheel going slowly between the spins.</summary>
        public void Idle(float dt)
        {
            spin = Mathf.MoveTowards(spin, -0.9f, dt * 0.25f);
            angle = Mathf.Repeat(angle + spin * dt, Mathf.PI * 2f);
            if (pocket >= 0)
                Lie();
        }

        public void Run(float dt)
        {
            left += dt;
            while (left >= Step)
            {
                left -= Step;
                if (pocket < 0)
                    Move(Step);
                else
                {
                    angle = Mathf.Repeat(angle + spin * Step, Mathf.PI * 2f);
                    Lie();
                }
            }
        }

        /// <summary>Height of the bowl at this distance from the middle, and how steep it is.</summary>
        public static float Height(float r, out float slope)
        {
            for (var i = 1; i < profile.Length; i++)
                if (r < profile[i].x || i == profile.Length - 1)
                {
                    Vector2 a = profile[i - 1], b = profile[i];
                    slope = (b.y - a.y) / (b.x - a.x);
                    return a.y + slope * (r - a.x);
                }
            slope = 0f;
            return 0f;
        }

        void Move(float dt)
        {
            angle += spin * dt;
            if (angle < 0f)
                angle += Mathf.PI * 2f;
            spin *= 1f - 0.012f * dt;
            speed.y -= Gravity * dt;
            at += speed * dt;

            var r = Mathf.Sqrt(at.x * at.x + at.z * at.z);
            var out_ = r > 0.0001f ? new Vector3(at.x / r, 0, at.z / r) : Vector3.right;
            var along = new Vector3(-out_.z, 0, out_.x);            // the way angles grow

            // the floor under it: what turns takes the ball along
            var floor = Height(r, out var slope);
            var up = new Vector3(-out_.x * slope, 1f, -out_.z * slope).normalized;
            var deep = Ball - (at.y - floor) * up.y;
            if (deep > 0f)
            {
                at += up * deep;
                var into = Vector3.Dot(speed, up);
                if (into < 0f)
                {
                    speed -= up * (into * (into < -0.12f ? (r < Turns ? 1.66f : 1.42f) : 1f));
                    Heard(-into * 0.6f, false);
                }
                var ground = r < Turns ? along * (spin * r) : Vector3.zero;
                var slide = speed - ground;
                slide -= up * Vector3.Dot(slide, up);
                // a rolling ball loses little on the polished track, a lot in a pocket
                var drag = r > Turns ? 0.030f + 0.020f * slide.magnitude : r > PocketOut ? 0.35f : 1.1f;
                speed -= slide * Mathf.Min(1f, drag * dt);
                if (slide.magnitude > 0.0001f)
                    speed -= slide.normalized * Mathf.Min(slide.magnitude, 0.045f * dt);
            }

            // the outer side of the pockets
            if (r < Edge && r > Edge - Ball && at.y < EdgeTop + Ball)
            {
                var near = out_ * (r - Edge) + Vector3.up * Mathf.Max(0f, at.y - EdgeTop);
                var far = near.magnitude;
                if (far < Ball && far > 0.00001f)
                    Bounce(near / far, Ball - far, along * (spin * r), 0.4f, 0f, false);
            }

            // the wall around the track
            if (r > Rim - Ball)
            {
                at -= out_ * (r - (Rim - Ball));
                var into = Vector3.Dot(speed, out_);
                if (into > 0f)
                    speed -= out_ * (into * 1.15f);
            }
            else if (onTrack && r < Rim - Ball - 0.02f)
                onTrack = false;

            if (r > StudAt - 0.05f && r < StudAt + 0.05f)
                Stud(out_, along);
            if (r > PocketIn - Ball && r < PocketOut + Ball && at.y < WallTop + Ball)
                Walls(out_, along, r, dt);
        }

        void Heard(float how, bool stud)
        {
            if (how <= hit || how < 0.05f)
                return;
            hit = how;
            hitStud = stud;
        }

        /// <summary>Where a stud is, and which way it lies: every other one points to the middle.</summary>
        public static void StudPlace(int i, out float a, out bool toMiddle)
        {
            a = (i + 0.5f) * Mathf.PI * 2f / Studs;
            toMiddle = i % 2 == 0;
        }

        void Stud(Vector3 out_, Vector3 along)
        {
            var a = Mathf.Repeat(Mathf.Atan2(at.z, at.x), Mathf.PI * 2f);
            StudPlace(Mathf.Min((int)(a / (Mathf.PI * 2f) * Studs), Studs - 1), out var mine, out var toMiddle);
            var there = new Vector3(Mathf.Cos(mine), 0, Mathf.Sin(mine));
            var middle = there * StudAt;
            middle.y = Height(StudAt, out _);
            var axis = toMiddle ? there : new Vector3(-there.z, 0, there.x);
            var off = at - middle;
            if (off.y > StudTall + Ball)
                return;
            // they're diamonds: thick in the middle and pointed at both ends, so the ball can't come to lie against one
            var s = Mathf.Clamp(Vector3.Dot(off, axis), -StudLong, StudLong);
            var thick = StudWide * (1f - Mathf.Abs(s) / StudLong);
            var near = off - axis * s;
            near.y = Mathf.Max(0f, near.y - StudTall * 0.5f);
            var far = near.magnitude;
            if (far >= Ball + thick || far < 0.00001f)
                return;
            var way = (near / far + axis * ((s < 0f ? -1f : 1f) * StudWide / StudLong)).normalized;
            Bounce(way, Ball + thick - far, Vector3.zero, 0.55f, 0.35f, true);
        }

        void Walls(Vector3 out_, Vector3 along, float r, float dt)
        {
            const float each = Mathf.PI * 2f / Pockets;
            var a = Mathf.Repeat(Mathf.Atan2(at.z, at.x) - angle, Mathf.PI * 2f);
            // the walls stand between the pockets: pocket 0 is around angle 0
            var wall = Mathf.Round(a / each - 0.5f) + 0.5f;
            var side = Mathf.Sin(a - wall * each) * r;
            var over = at.y - WallTop;
            var near = along * side + Vector3.up * Mathf.Max(0f, over);
            var far = near.magnitude;
            var turning = along * (spin * r);
            if (far < Ball && far > 0.00001f)
                Bounce(near / far, Ball - far, turning, 0.68f, 0.45f, false);
            // at rest between two walls: that's the number
            if (at.y < WallTop - 0.002f && r > PocketIn && r < PocketOut && (speed - turning).magnitude < 0.06f)
            {
                still += dt;
                if (still > 0.3f)
                {
                    pocket = (int)Mathf.Repeat(Mathf.Round(a / each), Pockets);
                    lieFrom = a - pocket * each;
                    if (lieFrom > Mathf.PI)
                        lieFrom -= Mathf.PI * 2f;
                    lieAt = r;
                    lieHigh = at.y;
                    speed = Vector3.zero;
                }
            }
            else
                still = 0f;
        }

        /// <param name="by">what it hits moves this fast</param>
        /// <param name="lift">the edges are round: a part of the hit goes up</param>
        void Bounce(Vector3 way, float deep, Vector3 by, float springs, float lift, bool stud)
        {
            at += way * deep;
            var into = Vector3.Dot(speed - by, way);
            if (into >= 0f)
                return;
            speed -= way * (into * (1f + (into < -0.08f ? springs : into < -0.02f ? springs * 0.6f : 0f)));
            speed.y += -into * lift;
            Heard(-into, stud);
        }

        float lieFrom, lieAt, lieHigh;

        /// <summary>It rides along, and rolls to the lowest place of its pocket.</summary>
        void Lie()
        {
            lieFrom = Mathf.Lerp(lieFrom, 0f, 0.002f);
            var a = angle + pocket * Mathf.PI * 2f / Pockets + lieFrom;
            at = new Vector3(Mathf.Cos(a) * lieAt, lieHigh, Mathf.Sin(a) * lieAt);
        }
    }
}
