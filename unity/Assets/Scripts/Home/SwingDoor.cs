using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// A heavy door on a door closer: E pushes it open from either side, and it falls shut behind you. It stands with its back in
    /// the wall, its z axis (blue in the editor) into the room you come from, and swings away from there. The model is made by
    /// tools/raid/door_leaf.py: the part Leaf turns around its own middle, the hinge.
    /// </summary>
    public class SwingDoor : Usable
    {
        const float Wide = 88f, Opens = 0.75f, Shuts = 1.3f;            // degrees, seconds
        const float Away = 2.4f;                        // metres from the middle of the doorway: further, and it falls shut
        const float Handle = 1.05f;                     // metres above the floor

        [Tooltip("The part that turns around the hinge")] public Transform leaf;
        [Tooltip("What E does from the side the door faces")] public string there = "open your garage";
        [Tooltip("And from behind it")] public string back = "go back to your hideout";
        [Tooltip("How thick the wall is, in metres")] public float wall = 0.62f;

        float now;                                      // 0 shut .. 1 open
        bool wanted;
        Player player;
        Collider solid;

        public bool Shut => now <= 0f && !wanted;

        /// <summary>Is this on the other side of the door?</summary>
        public bool Behind(Vector3 at) => transform.InverseTransformPoint(at).z < -0.05f;

        void Start() => solid = leaf.GetComponent<Collider>();

        protected override Vector3 Spot => transform.TransformPoint(-0.36f, Handle, 0f);
        protected override bool Open(Vector3 eye) => true;             // the wall is around it, and nothing else

        public override string Prompt(Player p) => wanted ? "" : "Press E to " + (Behind(p.transform.position) ? back : there);

        public override void Use(Player p)
        {
            player = p;
            wanted = true;
            Sfx.PlayAt("car_door_open", Spot, -4f, 0.8f);
        }

        void Update()
        {
            if (Shut)
                return;
            if (wanted && now >= 1f && player)
            {
                var from = transform.InverseTransformPoint(player.transform.position) + Vector3.forward * wall / 2f;
                from.y = 0f;
                wanted = from.magnitude < Away;
            }
            var before = now;
            now = Mathf.MoveTowards(now, wanted ? 1f : 0f, Time.deltaTime / (wanted ? Opens : Shuts));
            solid.enabled = now <= 0f || now >= 1f;     // you can't get stuck in it while it swings
            leaf.localRotation = Quaternion.Euler(0, -Wide * Mathf.SmoothStep(0f, 1f, now), 0);
            if (now <= 0f && before > 0f)
                Sfx.PlayAt("car_door_shut", Spot, -4f, 0.8f);
        }
    }
}
