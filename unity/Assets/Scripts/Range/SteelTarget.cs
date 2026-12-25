using UnityEngine;

namespace DeadSix
{
    /// <summary>A steel plate that rings, falls over backwards when you hit it, and stands up again.</summary>
    public class SteelTarget : MonoBehaviour
    {
        const float StaysDown = 2f;

        float turn, speed, down;            // turn: 0 standing .. 90 flat

        public void Struck(float damage)
        {
            Sfx.PlayAt("boss_clang" + Random.Range(1, 4), transform.position, -4f, Random.Range(1.5f, 1.7f));
            if (turn > 45f)
                return;
            speed = Mathf.Max(speed, 200f + damage * 3f);
            down = StaysDown;
        }

        void Update()
        {
            if (speed == 0f && turn == 0f)
                return;
            var dt = Time.deltaTime;
            if (turn >= 90f && (down -= dt) > 0f)
                return;
            speed += (down > 0f ? 600f : -400f) * dt;
            turn = Mathf.Clamp(turn + speed * dt, 0f, 90f);
            if (turn >= 90f || turn <= 0f)
                speed = 0f;
            transform.localRotation = Quaternion.Euler(turn, 0, 0);
        }
    }
}
