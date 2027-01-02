using System.Collections.Generic;
using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// Loose cloth that hangs and lags behind the body instead of moving like skin. Muzz: "try to add some type of physics to
    /// the jerseys... you can tell it's almost like it's part of his body."
    /// Not a cloth simulation (he asked for none): a loose top brings four bones of its own, hung at the chest in front,
    /// behind and at each side (tools/soldier/build_clothes.py, `sway`), and the cloth below the chest follows them more the
    /// nearer the hem. Each is a short pendulum: it hangs straight down when the body leans, swings after a step or a turn,
    /// and is stopped where the body is. Shipped games move skirts, coat tails and jerseys with bone chains like this.
    /// </summary>
    [DefaultExecutionOrder(900)]        // after the soldier's bones are put where they belong
    public class ClothSway : MonoBehaviour
    {
        const float Long = 0.4f;                    // metres from where it hangs to the hem
        const float Out = 0.09f, In = 0.035f;        // how far it swings away from the body and into it: the sine of the angle
        const float Aside = 0.14f;
        const float Damp = 5.5f;                    // cloth is light and drags in the air: it settles in well under a second
        const float Pull = 9.81f;

        class Bone
        {
            public Transform t;
            public Quaternion rest;                 // how it's turned on its parent when nothing moves it
            public Vector3 down, away;              // on its parent: down along the body, and away from it
            public Vector3 tip, was;
            public bool hangs;
        }

        readonly List<Bone> bones = new List<Bone>();

        /// <summary>The bones named sway.* that a piece just brought with it. model: the body, still as it was made.</summary>
        public static void Find(GameObject model)
        {
            ClothSway sway = null;
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith("sway.") || !t.parent)
                    continue;
                if (!sway && !model.TryGetComponent(out sway))
                    sway = model.AddComponent<ClothSway>();
                if (sway.bones.Exists(b => b.t == t))
                    continue;
                var up = model.transform.up;
                var from = t.position - t.parent.position;
                from -= up * Vector3.Dot(from, up);
                var turn = Quaternion.Inverse(t.parent.rotation);
                sway.bones.Add(new Bone { t = t, rest = t.localRotation, down = turn * -up, away = turn * from.normalized });
            }
        }

        void LateUpdate()
        {
            var dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0f)
                return;
            for (var i = bones.Count - 1; i >= 0; i--)
            {
                var b = bones[i];
                if (!b.t)
                {
                    bones.RemoveAt(i);
                    continue;
                }
                var on = b.t.parent.rotation;
                var at = b.t.position;
                var down = on * b.down;
                var away = on * b.away;
                var side = Vector3.Cross(down, away);
                var still = at + down * Long;
                if (!b.hangs || (b.tip - still).sqrMagnitude > 1f)      // new, or the soldier was put somewhere else
                {
                    b.tip = b.was = still;
                    b.hangs = true;
                }
                var speed = (b.tip - b.was) * Mathf.Exp(-Damp * dt);
                b.was = b.tip;
                b.tip += speed + Vector3.down * (Pull * dt * dt);
                // it stays as long as it is, and the body is in the way
                var to = (b.tip - at).normalized;
                var o = Mathf.Clamp(Vector3.Dot(to, away), -In, Out);
                var s = Mathf.Clamp(Vector3.Dot(to, side), -Aside, Aside);
                to = down * Mathf.Sqrt(Mathf.Max(1f - o * o - s * s, 0f)) + away * o + side * s;
                b.tip = at + to * Long;
                b.t.rotation = Quaternion.FromToRotation(down, to) * on * b.rest;
            }
        }
    }
}
