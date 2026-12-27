using System.Collections.Generic;
using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// Keeps a zombie's feet out of the ground by bending the leg, after the animation. The recorded walks push a foot a few
    /// centimetres into the ground with every step (Big Weld's run 11), and lifting the whole zombie for that made it bob up and
    /// down. This way only that one foot comes up. On a curb the foot stands on the curb while the body follows smoothly.
    /// </summary>
    public class ZombieFeet
    {
        const float Clear = 0.008f;             // metres between the sole and the ground
        const float Most = 0.32f;               // a foot isn't pulled up further than this (times the zombie's size)
        const float Step = 0.4f;                // something this much higher than the ground it walks on is a wall or a table, not a step
        const float Quick = 2.2f;               // metres a second: how fast a foot comes up when it meets a curb

        class Leg
        {
            public Transform hip, knee, foot;
            public Vector3[] sole;
            public float ground;
            public bool found;                  // ground is known
            public Quaternion hipWas, kneeWas, footWas;
        }

        readonly List<Leg> legs = new List<Leg>();
        float amount;                           // 0 the animation as it is, 1 feet on the ground
        bool bent;

        public void Add(Dictionary<string, Transform> bones, string foot, Vector3[] sole)
        {
            var side = foot.Substring(foot.Length - 2);
            if (bones.TryGetValue("upperleg01" + side, out var hip) && bones.TryGetValue("lowerleg01" + side, out var knee))
                legs.Add(new Leg { hip = hip, knee = knee, foot = bones[foot], sole = sole });
        }

        /// <summary>Before the next animation: a bone the animation doesn't move would bend a bit further every frame otherwise.</summary>
        public void Undo()
        {
            if (!bent)
                return;
            bent = false;
            foreach (var l in legs)
            {
                l.hip.localRotation = l.hipWas;
                l.knee.localRotation = l.kneeWas;
                l.foot.localRotation = l.footWas;
            }
        }

        /// <param name="floor">how high the ground under the body is</param>
        /// <param name="on">false while it climbs out of the ground, or when it's too far away to see its feet</param>
        /// <param name="forward">which way its knees point</param>
        public void Update(float dt, float floor, float size, bool on, Vector3 forward)
        {
            amount = on ? Mathf.MoveTowards(amount, 1f, dt * 6f) : 0f;
            if (amount <= 0f)
            {
                foreach (var l in legs)
                    l.found = false;
                return;
            }
            bent = true;
            foreach (var l in legs)
            {
                (l.hipWas, l.kneeWas, l.footWas) = (l.hip.localRotation, l.knee.localRotation, l.foot.localRotation);
                var ankle = l.foot.position;
                var ground = Physics.Raycast(new Vector3(ankle.x, floor + 0.9f, ankle.z), Vector3.down, out var hit, 1.6f, 1 << Layers.World, QueryTriggerInteraction.Ignore)
                    && Mathf.Abs(hit.point.y - floor) < Step ? hit.point.y : floor;
                l.ground = l.found ? Mathf.MoveTowards(l.ground, ground, dt * Quick) : ground;
                l.found = true;
                var up = Mathf.Clamp(l.ground + Clear - Lowest(l), 0f, Most * size) * amount;
                if (up > 0.0005f)
                    Bend(l, ankle + Vector3.up * up, forward);
            }
        }

        static float Lowest(Leg l)
        {
            var up = new Vector3(l.foot.TransformVector(Vector3.right).y, l.foot.TransformVector(Vector3.up).y, l.foot.TransformVector(Vector3.forward).y);
            var lowest = float.MaxValue;
            foreach (var p in l.sole)
                lowest = Mathf.Min(lowest, Vector3.Dot(up, p));
            return l.foot.position.y + lowest;
        }

        /// <summary>Puts the ankle there. The hip stays, the knee bends the way it already does, the foot keeps its direction.</summary>
        static void Bend(Leg l, Vector3 ankle, Vector3 forward)
        {
            Vector3 hip = l.hip.position, knee = l.knee.position;
            float a = (knee - hip).magnitude, b = (l.foot.position - knee).magnitude;
            var to = ankle - hip;
            var d = Mathf.Clamp(to.magnitude, Mathf.Abs(a - b) + 0.02f, a + b - 0.001f);
            var way = to.normalized;
            // the more it's bent already, the more its own direction counts; a straight leg bends forward
            var side = knee - hip + forward * 0.05f;
            side = (side - way * Vector3.Dot(side, way)).normalized;
            var cos = Mathf.Clamp((a * a + d * d - b * b) / (2f * a * d), -1f, 1f);
            var kneeTo = hip + (way * cos + side * Mathf.Sqrt(1f - cos * cos)) * a;
            var turn = l.foot.rotation;
            l.hip.rotation = Quaternion.FromToRotation(knee - hip, kneeTo - hip) * l.hip.rotation;
            l.knee.rotation = Quaternion.FromToRotation(l.foot.position - l.knee.position, ankle - l.knee.position) * l.knee.rotation;
            l.foot.rotation = turn;
        }
    }
}
