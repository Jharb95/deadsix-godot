using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace DeadSix
{
    /// <summary>
    /// The round door of the bank's vault. It's shut when a raid starts, and swings open once somebody has drilled it (see Locks).
    /// The timing follows the vault of GTA 5's Pacific Standard heist, which leaves its frame at once, is quickest early on and
    /// then takes seconds to come to rest beside the hole; the wheel and the bolts before that are ours. The parts are made in
    /// tools/city/props.gd (_vault_door).
    /// </summary>
    public class VaultDoor : MonoBehaviour
    {
        // seconds after the lock gives way, when each part moves. The sound vault_open has the same times in it
        const float WheelFrom = 0.35f, WheelTo = 2.1f, BoltsFrom = 1.7f, BoltsTo = 2.5f, SwingFrom = 2.8f, SwingTo = 9.0f;
        const float Turns = 1.6f, BoltsIn = 0.93f, WideOpen = 150f;
        const float Radius = 1.46f, Front = 0.05f, Back = -0.6f;        // metres, of the solid part
        const float Shoulder = 0.38f;

        static readonly Vector3 middle = new Vector3(1.62f, 1.47f, 0f); // of the door, from its hinge

        public bool open { get; private set; }

        Transform wheel, bolts;
        Quaternion shut;
        Matrix4x4 closed;
        Vector3 wheelAt, boltsAt;
        float t = -1f;                          // seconds since the lock gave way
        Player player;

        /// <summary>Null if this city has no vault.</summary>
        public static VaultDoor Make(List<CityFile.Moving> parts, CityMap city)
        {
            var door = parts.Find(p => p.name == "vault_door");
            if (door == null)
                return null;
            var v = city.ShowMoving(door).gameObject.AddComponent<VaultDoor>();
            (v.shut, v.closed) = (door.turn, Matrix4x4.TRS(door.at, door.turn, Vector3.one));
            foreach (var p in parts)
            {
                if (p == door || !p.name.StartsWith("vault_"))
                    continue;
                var part = city.ShowMoving(p);
                part.SetParent(v.transform, true);
                if (p.name == "vault_wheel")
                    v.wheel = part;
                else
                    v.bolts = part;
            }
            if (!Application.isPlaying)
                return v;                       // in the editor it's only there to look at
            const int around = 24;
            var points = new Vector3[around * 2];
            for (var i = 0; i < around; i++)
            {
                var a = i * Calc.Tau / around;
                var p = middle + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * Radius;
                (points[i], points[i + around]) = (p + Vector3.forward * Front, p + Vector3.forward * Back);
            }
            var solid = v.gameObject.AddComponent<MeshCollider>();
            solid.convex = true;
            solid.sharedMesh = city.Hull(points);
            var hole = v.gameObject.AddComponent<NavMeshObstacle>();    // nobody plans a way through it while it's shut
            hole.center = middle + Vector3.forward * (Front + Back) * 0.5f;
            hole.size = new Vector3(Radius * 2f, Radius * 2f, Front - Back);
            hole.carving = true;
            return v;
        }

        /// <summary>Where you stand to drill it, on the floor in front of the middle, and which way that looks.</summary>
        public Vector3 Place => closed.MultiplyPoint3x4(new Vector3(middle.x, 0f, Front));
        public float Yaw => shut.eulerAngles.y;

        /// <summary>Behind the door.</summary>
        public bool Inside(Vector3 at)
        {
            var p = closed.inverse.MultiplyPoint3x4(at);
            return p.x > -5.3f && p.x < 4.6f && p.y > -0.5f && p.y < 4.5f && p.z > -10.8f && p.z < -0.6f;
        }

        /// <summary>atOnce: for somebody who comes in later, when it has been open for a while.</summary>
        public void Open(bool atOnce)
        {
            if (open)
                return;
            open = true;
            t = 0f;
            if (atOnce)
                t = SwingTo;
            else
                Sfx.PlayAt("vault_open", closed.MultiplyPoint3x4(middle), 4f);
            Pose();
        }

        static float Part(float t, float from, float to) => Mathf.Clamp01((t - from) / (to - from));

        /// <summary>How far it has swung, 0 to 1: tons of steel take a moment to get going, then coast to a stop.</summary>
        static float Swing(float t) => 1f - Mathf.Pow(1f - Mathf.Pow(Part(t, SwingFrom, SwingTo), 1.35f), 2.4f);

        void Pose()
        {
            if (wheel)
                wheel.localRotation = Quaternion.Euler(0f, 0f, -360f * Turns * Mathf.SmoothStep(0f, 1f, Part(t, WheelFrom, WheelTo)));
            if (bolts)
            {
                var k = Mathf.Lerp(1f, BoltsIn, Mathf.SmoothStep(0f, 1f, Part(t, BoltsFrom, BoltsTo)));
                bolts.localScale = new Vector3(k, k, 1f);
            }
            transform.rotation = shut * Quaternion.Euler(0f, -WideOpen * Swing(t), 0f);
        }

        void Update()
        {
            if (t < 0f || t >= SwingTo)
                return;
            var before = t;
            t = Mathf.Min(t + Time.deltaTime, SwingTo);
            Pose();
            if (before < SwingFrom && t >= SwingFrom)
                for (var i = 0; i < 18; i++)                            // years of dust fall out of the seam
                {
                    var a = i * Calc.Tau / 18f;
                    var way = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                    Fx.Dust(closed.MultiplyPoint3x4(middle + way * (Radius + 0.02f)), closed.MultiplyVector(way * 0.4f + Vector3.forward), 3);
                }
            PushAway();
        }

        /// <summary>You can't stand where the door is going: it takes you along.</summary>
        void PushAway()
        {
            if (!player)
                player = FindAnyObjectByType<Player>();
            if (!player || !player.vitals.alive)
                return;
            var p = transform.InverseTransformPoint(player.transform.position);
            var side = Mathf.Abs(p.x - middle.x);
            if (p.y < -1f || p.y > middle.y + Radius || side > Radius + Shoulder || p.z < (Front + Back) * 0.5f || p.z > Front + Shoulder)
                return;
            player.GetComponent<CharacterController>().Move(transform.forward * (Front + Shoulder - p.z));
        }
    }
}
