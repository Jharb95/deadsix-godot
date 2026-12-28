using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// A garage door that rolls up under the ceiling: its five sections follow the tracks up, around the bend and back, the shaft with
    /// the springs turns and winds up the cables. E opens and shuts it, and from a car it opens by itself, as with a remote control.
    /// It shuts behind you once you're far enough away, never on somebody. The model is made by tools/raid/gate.py; its z axis
    /// (blue in the editor) points into the garage.
    /// </summary>
    public class GarageGate : Usable
    {
        const float Tall = 0.53f, Bend = 0.30f, Flat = 2.935f, Rollers = 0.026f;       // metres: a section, and the tracks. TRACK_U and HIGH in gate.py
        const float Shaft = 3.085f, Drum = 0.05f, Hook = 0.07f;                         // how high the shaft is, its drums, and where the cables hold the door
        const float Up = 2.7f, Takes = 4.5f;            // how far it goes up, and in how many seconds
        const float Away = 11f;                         // metres: further, and it shuts

        readonly Transform[] sections = new Transform[5];
        Transform shaft, cables;
        BoxCollider solid;
        Vector3 middle, size;
        Garage garage;
        float now;                                      // 0 shut .. 1 open
        bool wanted;

        public bool Shut => now <= 0f && !wanted;
        public bool Wide => now >= 1f;

        void Awake()
        {
            garage = GetComponentInParent<Garage>(true);
            for (var i = 0; i < sections.Length; i++)
                sections[i] = Looks.Part(transform, $"Section_{i + 1}");
            (shaft, cables) = (Looks.Part(transform, "Shaft"), Looks.Part(transform, "Cables"));
            solid = GetComponentInChildren<BoxCollider>(true);
            (middle, size) = (solid.center, solid.size);
        }

        protected override Vector3 Spot => transform.TransformPoint(wanted ? new Vector3(1.4f, 1.5f, 0f) : new Vector3(0f, 1.1f, 0.05f));
        public override Vector3 Dot => transform.TransformPoint(0f, 0.1f, 0.12f);
        public override Vector3 DotSeen => Spot;
        public override bool HasDot => !wanted;

        public override string Prompt(Player p) => wanted ? now >= 1f ? "Press E to shut the garage door" : "" : "Press E to open the garage door";

        public override void Use(Player p) => Go(!wanted);

        void Go(bool open)
        {
            if (open == wanted)
                return;
            wanted = open;
            Sfx.PlayAt("garage_door", transform.TransformPoint(0f, 2.6f, 0.3f), -3f, open ? 1f : 0.94f);
        }

        public void ShutNow()
        {
            wanted = false;
            now = 0f;
            Pose();
        }

        void Update()
        {
            var p = garage ? garage.Player : null;
            if (!p)
                return;
            if (Car.Mine && Comes(Car.Mine))
                Go(true);
            else if (wanted && now >= 1f && Local(Car.Mine ? Car.Mine.transform : p.transform).magnitude > Away)
                Go(false);
            if (!wanted && now > 0f && InTheWay(p))
                Go(true);
            var next = Mathf.MoveTowards(now, wanted ? 1f : 0f, Time.deltaTime / Takes);
            if (next == now)
                return;
            now = next;
            Pose();
        }

        /// <summary>Where it is, seen from the door, on the floor.</summary>
        Vector3 Local(Transform what)
        {
            var at = transform.InverseTransformPoint(what.position);
            at.y = 0f;
            return at;
        }

        /// <summary>It stands in front of this door or drives towards it.</summary>
        bool Comes(Car car)
        {
            var at = Local(car.transform);
            if (!car.Seated || Mathf.Abs(at.x) > (at.z > 0f ? 1.8f : 3f) || at.z > 6.5f || at.z < -16f)
                return false;
            float nose = transform.InverseTransformDirection(car.transform.forward).z, goes = car.Drive ? transform.InverseTransformDirection(car.Drive.Velocity).z : 0f;
            return at.z * nose < 0f && at.z * goes <= 0.01f || Mathf.Abs(goes) > 0.5f && at.z * goes < 0f;
        }

        bool InTheWay(Player p)
        {
            bool Under(Vector3 at, float half) => Mathf.Abs(at.x) < 2.6f && Mathf.Abs(at.z) < half;
            if (!Car.Mine && Under(Local(p.transform), 0.8f))
                return true;
            foreach (var c in garage.cars)
                if (c && Under(Local(c.transform), c.kind.size.z / 2f + 0.35f))
                    return true;
            return Car.Mine && Under(Local(Car.Mine.transform), Car.Mine.kind.size.z / 2f + 0.35f);
        }

        /// <summary>A place on the tracks: s metres along them from the floor.</summary>
        static Vector3 On(float s)
        {
            const float straight = Flat - Bend, bend = Bend * Mathf.PI / 2f;
            if (s <= straight)
                return new Vector3(0, s, Rollers);
            if (s <= straight + bend)
            {
                var a = (s - straight) / Bend;
                return new Vector3(0, straight + Bend * Mathf.Sin(a), Rollers + Bend * (1f - Mathf.Cos(a)));
            }
            return new Vector3(0, Flat, Rollers + Bend + s - straight - bend);
        }

        /// <summary>Where a section ends that starts at s: its two ends are on the tracks, and in the bend the way between them is longer than it is.</summary>
        static float End(float s)
        {
            var from = On(s);
            float a = s + Tall, b = s + Tall * 1.3f;
            for (var i = 0; i < 14; i++)
            {
                var mid = (a + b) / 2f;
                if ((On(mid) - from).magnitude < Tall)
                    a = mid;
                else
                    b = mid;
            }
            return a;
        }

        void Pose()
        {
            var up = Up * Mathf.SmoothStep(0f, 1f, now);
            var s = up;
            for (var i = 0; i < sections.Length; i++)
            {
                var end = End(s);
                Vector3 low = On(s), way = On(end) - low;
                s = end;
                var turn = now <= 0f ? Quaternion.identity : Quaternion.Euler(Mathf.Atan2(way.z, way.y) * Mathf.Rad2Deg, 0, 0);
                sections[i].localRotation = turn;
                sections[i].localPosition = low - turn * new Vector3(0, 0, Rollers);
            }
            shaft.localRotation = Quaternion.Euler(up / Drum * Mathf.Rad2Deg, 0, 0);
            cables.localScale = new Vector3(1f, (Shaft - Hook - Mathf.Min(up, 2.6f)) / (Shaft - Hook), 1f);
            // what's left of it to bump into
            var left = size.y - up;
            solid.enabled = left > 0.5f;
            if (!solid.enabled)
                return;
            solid.center = new Vector3(middle.x, middle.y + up / 2f, middle.z);
            solid.size = new Vector3(size.x, left, size.z);
        }
    }
}
