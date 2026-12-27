using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// A wooden person to shoot at. It has the health a player has, and it heals like one. When that's gone it falls over
    /// backwards, and a moment later it stands up again, good as new. The model is a child of this, with a Plate (falls) and a Base.
    /// </summary>
    public class WoodTarget : MonoBehaviour, IShootable
    {
        const float StaysDown = 2f, Flat = 86f, RiseTime = 0.7f;
        const float HingeUp = 0.1f;                 // metres above the ground

        public readonly Vitals life = new Vitals();
        Transform hinge;
        float turn, speed, down;                    // turn: 0 standing .. Flat lying on its back

        public bool Alive => life.alive;
        public Vector3 Feet => transform.position;

        void Awake()
        {
            hinge = new GameObject("Hinge").transform;
            hinge.SetParent(transform, false);
            hinge.localPosition = new Vector3(0, HingeUp, 0);
            Looks.Part(transform, "Plate").SetParent(hinge, true);
            Part("Body", new Vector3(0, 0.80f, 0), new Vector3(0.48f, 0.74f, 0.03f), false);
            Part("Shoulders", new Vector3(0, 1.29f, 0), new Vector3(0.57f, 0.24f, 0.03f), false);
            Part("Head", new Vector3(0, 1.62f, 0), new Vector3(0.27f, 0.37f, 0.03f), true);
            Solid(hinge, "Posts", new Vector3(0, 0.27f - HingeUp, -0.03f), new Vector3(0.3f, 0.3f, 0.05f));
            Solid(transform, "Foot", new Vector3(0, 0.07f, 0.05f), new Vector3(0.72f, 0.14f, 0.8f));
        }

        void Part(string name, Vector3 at, Vector3 size, bool head)
        {
            var p = Solid(hinge, name, at - new Vector3(0, HingeUp, 0), size).AddComponent<HitPart>();
            (p.owner, p.head) = (this, head);
        }

        static GameObject Solid(Transform on, string name, Vector3 at, Vector3 size)
        {
            var go = new GameObject(name) { layer = Layers.World };
            go.transform.SetParent(on, false);
            go.transform.localPosition = at;
            go.AddComponent<BoxCollider>().size = size;
            return go;
        }

        void OnEnable() => Shootables.All.Add(this);        // the knife reaches it too

        void OnDisable() => Shootables.All.Remove(this);

        public bool TakeHit(float damage, bool head, Vector3 at, Vector3 dir, bool knife = false, Limb limb = Limb.None)
        {
            if (!life.alive)
                return false;
            // the side you shot it from
            var front = hinge.forward * (Vector3.Dot(hinge.forward, dir) > 0f ? -1f : 1f);
            if (knife)
                at = hinge.position + hinge.up * 1.1f;
            at += front * (0.011f - Vector3.Dot(at - hinge.position, front));
            Fx.Wood(at, front, hinge);
            Sfx.PlayAt("wood_hit" + Random.Range(1, 4), at, -3f, Random.Range(0.92f, 1.08f));
            life.Damage(damage);
            var push = Vector3.Dot(transform.forward, dir) >= 0f ? 1f : -1f;
            if (life.alive)
            {
                speed += push * Mathf.Min(20f + damage * 0.9f, 90f);        // it shakes on its hinge
                return false;
            }
            speed = Mathf.Max(speed, 0f) + 90f + Mathf.Min(damage, 160f) * 0.9f;
            down = StaysDown;
            return true;
        }

        void Update()
        {
            var dt = Mathf.Min(Time.deltaTime, 0.04f);
            if (life.alive)
            {
                life.Tick(dt);
                if (turn == 0f && speed == 0f)
                    return;
                speed += (-900f * turn - 9f * speed) * dt;
                turn += speed * dt;
                if (Mathf.Abs(turn) < 0.02f && Mathf.Abs(speed) < 0.5f)
                    turn = speed = 0f;
            }
            else if (down > 0f)
            {
                speed += (120f + 620f * Mathf.Sin(Mathf.Max(turn, 0f) * Mathf.Deg2Rad)) * dt;
                turn += speed * dt;
                if (turn >= Flat)
                {
                    if (speed > 150f)
                        Sfx.PlayAt("wood_fall", hinge.position + transform.forward, -2f, Random.Range(0.95f, 1.05f));
                    turn = Flat;
                    speed = speed > 60f ? speed * -0.16f : 0f;      // it bounces a little
                    down -= dt;
                }
            }
            else
            {
                // pulled up by its rope: quickly at first, then it settles
                turn = Mathf.MoveTowards(turn, 0f, Mathf.Max(turn, 14f) * 3.2f / RiseTime * dt);
                speed = 0f;
                if (turn <= 0f)
                {
                    Sfx.PlayAt("wood_up", hinge.position, -6f);
                    speed = -14f;
                    life.health = life.Most;
                    life.alive = true;
                }
            }
            hinge.localRotation = Quaternion.Euler(turn, 0, 0);
        }
    }
}
