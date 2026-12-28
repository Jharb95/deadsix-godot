using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// Giving yourself up to the police: the left hand lets go of the gun first and comes up open, the right one puts the gun away (a long
    /// gun over the shoulder onto your back, a pistol on the hip) and follows. Both go a little too high, come back, and stay beside your
    /// head with the palms to the cop. Then they aren't still: they go with your breath, tremble, and get heavy, so they sink and are
    /// pulled back up again. Changing your mind runs it backwards, quicker.
    /// Your own arms and other soldiers use the same times, so what a cop sees is what you see yourself do.
    /// </summary>
    public static class SurrenderMoves
    {
        public const float Up = 1.15f;              // seconds from the key until both hands are still
        public const float Back = 0.7f;             // and from changing your mind until the gun is in your hands again
        const float Away = 0.46f;                   // seconds until the gun is where it stays
        const float Takes = 0.52f;                  // seconds one hand needs for the way up
        const float LeftFrom = 0.06f;               // the left hand lets go of the gun here
        const float Over = 0.5f;                    // of putting a long gun away: it's over the shoulder, and the hand lets go of it

        /// <summary>The next moment: t in seconds, between 0 (gun in your hands) and Up.</summary>
        public static float Next(float t, bool up, float dt) => Mathf.MoveTowards(t, up ? Up : 0f, up ? dt : dt * Up / Back);

        /// <summary>How far the gun is put away, 0..1.</summary>
        public static float GunAway(float t) => Calc.Smooth(0f, Away, t);

        /// <summary>As far as this the right hand goes along with the gun, of GunAway.</summary>
        public static float LetsGo(bool pistol) => pistol ? 1f : Over;

        static float From(int side, bool pistol) => side == 0 ? LeftFrom : Away * (pistol ? 0.92f : 0.56f);

        /// <summary>How far a hand is on its way up, 0..1. side: 0 left, 1 right.</summary>
        public static float Rise(float t, int side, bool pistol)
        {
            var from = From(side, pistol);
            return Calc.Smooth(from, from + Takes, t);
        }

        /// <summary>
        /// What's added to where a hand is, in metres: x out to its side, y up, z to the front. On the way up it swings out and
        /// forward around the body; at the top it goes too far and comes back; after that it's breath, nerves and tired arms.
        /// time: any clock that keeps running. walking: 0..1.
        /// </summary>
        public static Vector3 Sway(float t, int side, bool pistol, float time, float walking)
        {
            var k = Rise(t, side, pistol);
            var arc = Mathf.Sin(k * Mathf.PI);
            var by = new Vector3(0.05f, 0f, side == 0 ? 0.13f : 0.05f) * arc;       // the right hand comes from the shoulder: a shorter way
            // too far, and back: it's there after Takes, and still for good 0.4 s later
            var since = t - From(side, pistol) - Takes * 0.82f;
            if (since > 0f)
                by.y += 0.034f * Mathf.Exp(-since * 7f) * Mathf.Sin(since * 13f);
            var own = side * 1.9f;                  // the two arms aren't in step
            var breath = Mathf.Sin(time * 1.7f);
            // heavy arms: down slowly over seven seconds, up again in two
            var tired = Mathf.Repeat(time * 0.11f + side * 0.37f, 1f);
            var sunk = tired < 0.78f ? Calc.Ease(tired / 0.78f) : 1f - Calc.Ease((tired - 0.78f) / 0.22f);
            var shake = new Vector3(Mathf.Sin(time * 23f + own), Mathf.Sin(time * 27f + own * 2f), Mathf.Sin(time * 19f + own)) * 0.0016f;
            var held = new Vector3(0.004f * Mathf.Sin(time * 0.9f + own), 0.007f * breath - 0.040f * sunk, 0.006f * Mathf.Sin(time * 0.6f + own)) + shake;
            // each step shakes them
            held.y += 0.012f * walking * Mathf.Sin(time * 9.5f + own);
            return by + held * k;
        }

        /// <summary>How far the fingers have opened, 0..1: they only spread once the hand is well on its way.</summary>
        public static float Open(float t, int side, bool pistol) => Calc.Smooth(0.15f, 0.8f, Rise(t, side, pistol));

        /// <summary>How far the back has straightened and the chest has turned to the cop, 0..1.</summary>
        public static float Stands(float t) => Calc.Smooth(0.1f, 0.85f, t);

        /// <summary>How a wrist has to be turned for the fingers to point one way, with the knuckles in a line from the little finger towards `across`.</summary>
        public static Quaternion Turn(ArmBones arm, Vector3 fingers, Vector3 across) =>
            ArmIK.Frame(fingers, across) * Quaternion.Inverse(ArmIK.Frame(arm.fingersTo, arm.knuckles)) * arm.arm.rests[4].turn;

        // ================================================================= your own arms
        // seen from the eyes (x right, y up, z towards you). The hands are further forward than they'd really be, so that you see them
        static readonly Vector3 wrist = new Vector3(0.285f, -0.165f, -0.405f), shoulder = new Vector3(0.21f, -0.27f, 0.08f), elbow = new Vector3(0.75f, -1f, 0.25f);

        /// <summary>One of your own hands, with shoulder and elbow. onGun: where it is on the gun now. swing: how much you bob as you walk.</summary>
        public static Hand Own(float t, int side, bool pistol, ArmBones arm, Hand onGun, float time, float walking, Vector3 swing, ref Vector3 shoulderAt, ref Vector3 elbowTo)
        {
            var o = side == 0 ? -1f : 1f;           // out is left for the left hand
            var k = Rise(t, side, pistol);
            var sway = Sway(t, side, pistol, time, walking);
            var at = new Vector3(wrist.x * o, wrist.y - (side == 1 ? 0.012f : 0f), wrist.z) + new Vector3(sway.x * o, sway.y, -sway.z) + swing * 0.6f;
            var turn = Turn(arm, new Vector3(0.16f * o, 1f, -0.20f), new Vector3(-o, 0.05f, -0.28f));
            shoulderAt = Vector3.Lerp(shoulderAt, new Vector3(shoulder.x * o, shoulder.y, shoulder.z), k);
            elbowTo = Vector3.Lerp(elbowTo, new Vector3(elbow.x * o, elbow.y, elbow.z), k);
            // from the gun it comes up around the outside, not through the middle of the screen
            var way = Place.Between(onGun.wrist, new Place(at, turn), k);
            way.at += new Vector3(0.05f * o, -0.03f, 0f) * Mathf.Sin(k * Mathf.PI);
            return new Hand(way, Grips.Open(onGun.fingers, Open(t, side, pistol)));
        }
    }
}
