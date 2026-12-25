using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// A damped spring: hit it and it jumps away, then swings back and settles, like a heavy gun
    /// against a shoulder. Shots that come before it has settled add up.
    /// </summary>
    public class RecoilSpring
    {
        const float Step = 1f / 240f;       // small fixed steps, so it moves the same at any frame rate

        public float value;
        float speed, left;
        readonly float stiffness, damping, perHit;

        /// <param name="swings">how fast it is, in swings a second</param>
        /// <param name="damp">1 creeps back without overshooting, lower bounces more</param>
        public RecoilSpring(float swings, float damp)
        {
            var w = Calc.Tau * swings;
            stiffness = w * w;
            damping = 2f * damp * w;
            // the speed that makes one hit peak at exactly the asked amount
            var root = Mathf.Sqrt(1f - damp * damp);
            perHit = w * Mathf.Exp(damp / root * Mathf.Atan(root / damp));
        }

        /// <summary>Knock it so that a single hit from rest peaks at `amount`.</summary>
        public void Hit(float amount) => speed += amount * perHit;

        public void Update(float delta)
        {
            left = Mathf.Min(left + delta, 0.25f);
            while (left >= Step)
            {
                left -= Step;
                speed -= (value * stiffness + speed * damping) * Step;
                value += speed * Step;
            }
        }
    }
}
