using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

namespace DeadSix
{
    /// <summary>
    /// The Mystery Box: 950 points for a random gun. The lid opens, guns flicker past, and you have 9 seconds to take the one
    /// it stops at. After four uses the teddy bear can come instead: you get your points back and the box moves away.
    /// </summary>
    public class MysteryBox : Usable
    {
        const float SpinTime = 4.2f, ReadyTime = 9f;
        const float Size = 1.5f, Seam = 0.272f * Size, HingeZ = -0.235f * Size;     // where the chest is cut into body and lid

        enum State { Idle, Spin, Ready, Closing, Teddy, Away }

        /// <summary>The places it can stand. It starts at the first one.</summary>
        public Transform[] spots;

        public event Action Leaving;
        // online: the host rolls, everybody sees the same
        /// <summary>For guests: somebody paid this much and wants to know what they get. Answer with Spin, or Refuse.</summary>
        [NonSerialized] public Action<int> ask;
        public event Action<string, int> Rolled;                        // you used it: what comes out, and what you paid
        public event Action Took;                                       // you took the gun
        public event Action<int> Moved;                                 // it stands somewhere else now
        bool asking;
        [NonSerialized] public bool free;                               // for testing

        BoxLuck luck;
        State state;
        float t, open, swap;
        int spot;
        string result, shown = "";
        Transform chest, lid, show, bear;
        Renderer beam, glow;
        Light lamp;
        BoxCollider solid;
        NavMeshObstacle hole;                                           // zombies walk around it, wherever it is
        readonly Dictionary<string, GameObject> guns = new Dictionary<string, GameObject>();

        protected override Vector3 Spot => transform.position + Vector3.up * 0.8f;

        void Awake()
        {
            luck = new BoxLuck(new System.Random());
            chest = new GameObject("Chest").transform;
            chest.SetParent(transform, false);
            lid = new GameObject("Lid").transform;
            lid.SetParent(chest, false);
            lid.localPosition = new Vector3(0, Seam, HingeZ);
            var whole = Model("Things/box", chest);             // tools/unity/pack.py cut it in two at the seam
            whole.localScale = Vector3.one * Size;
            Looks.Part(whole, "Lid").SetParent(lid, true);
            Solid(transform, new Vector3(0, 0.31f * Size, 0), new Vector3(0.88f, 0.62f, 0.5f) * Size);
            solid = GetComponent<BoxCollider>();
            hole = gameObject.AddComponent<NavMeshObstacle>();
            hole.center = solid.center;
            hole.size = solid.size;
            hole.carving = true;
            lamp = Lamp(chest, new Vector3(0, 1f, 0.3f), new Color(0.45f, 0.75f, 1f), 1.2f, 5f);

            // a tall beam of light you can see across the map
            var go = new GameObject("Beam", typeof(MeshFilter), typeof(MeshRenderer)) { layer = Layers.Loose };        // not on the map's picture
            go.transform.SetParent(chest, false);
            go.transform.localRotation = Quaternion.Euler(-90, 0, 0);
            go.GetComponent<MeshFilter>().sharedMesh = Shapes.Tube(0.5f, 30f, 0.4f, 0.25f, 20);
            beam = go.GetComponent<MeshRenderer>();
            beam.sharedMaterial = Looks.Beam(new Color(0.3f, 0.6f, 1f, 0.12f));
            beam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // and what pours out when the lid opens
            glow = Looks.Quad("Glow", Looks.Glow(new Color(0.9f, 1.5f, 2f, 0.9f)), chest);
            glow.transform.localPosition = new Vector3(0, Seam + 0.01f, 0);
            glow.transform.localRotation = Quaternion.Euler(90, 0, 0);

            show = new GameObject("Show").transform;
            show.SetParent(chest, false);
            foreach (var id in BoxLuck.Guns)
            {
                var holder = new GameObject(id);
                holder.transform.SetParent(show, false);
                LayGun(Model("Guns/" + id, holder.transform), Vector3.zero, 0.95f, 2.5f);
                guns[id] = holder;
                holder.SetActive(false);
            }
            bear = Bear(show);
            bear.gameObject.SetActive(false);
        }

        /// <summary>False while it's on its way to another place.</summary>
        public bool Here => state != State.Away;

        void Start() => PutAt(0);

        static Transform Bear(Transform parent)
        {
            var root = new GameObject("Teddy bear").transform;
            root.SetParent(parent, false);
            var fur = Looks.Solid(new Color(0.55f, 0.36f, 0.2f), 0f, 0.05f);
            var nose = Looks.Solid(new Color(0.85f, 0.7f, 0.5f), 0f, 0.05f);
            var eye = Looks.Solid(new Color(0.02f, 0.02f, 0.02f), 0f, 0.8f);
            void Ball(float x, float y, float z, float r, Material look)
            {
                var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(ball.GetComponent<Collider>());
                ball.transform.SetParent(root, false);
                ball.transform.localPosition = new Vector3(x, y, z);
                ball.transform.localScale = Vector3.one * (r * 2f);
                ball.GetComponent<Renderer>().sharedMaterial = look;
            }
            Ball(0, 0.18f, 0, 0.16f, fur);
            Ball(0, 0.42f, 0, 0.12f, fur);
            Ball(0, 0.4f, 0.1f, 0.05f, nose);
            foreach (var side in new[] { -1f, 1f })
            {
                Ball(side * 0.1f, 0.52f, 0, 0.045f, fur);
                Ball(side * 0.045f, 0.46f, 0.1f, 0.017f, eye);
                Ball(side * 0.17f, 0.23f, 0.02f, 0.06f, fur);
                Ball(side * 0.09f, 0.04f, 0.05f, 0.065f, fur);
            }
            return root;
        }

        /// <summary>For guests: the host says it stands here now.</summary>
        public void MoveTo(int where)
        {
            Show("");
            t = 0f;
            PutAt(Mathf.Clamp(where, 0, spots.Length - 1));
        }

        public int Place => spot;

        void PutAt(int where)
        {
            spot = where;
            transform.SetPositionAndRotation(spots[where].position, spots[where].rotation);
            chest.localPosition = Vector3.zero;
            chest.localRotation = Quaternion.identity;
            chest.gameObject.SetActive(true);
            solid.enabled = hole.enabled = true;
            state = State.Idle;
            open = 0f;
            Moved?.Invoke(where);
        }

        /// <summary>For testing: to the next place.</summary>
        public void Move() => MoveTo((spot + 1) % spots.Length);

        // ================================================================= using it
        public override string Prompt(Player p) =>
            state == State.Idle ? asking ? "" : $"Press E for the Mystery Box [{(free ? 0 : BoxLuck.Cost)}]"
            : state == State.Ready && buyer == p ? $"Press E to take the {WeaponData.Get(result).name}" : "";

        public override void Use(Player p)
        {
            if (state == State.Ready)
            {
                if (p.guns.left.Busy)
                    return;
                p.guns.Give(result);
                Sfx.Play("buy", -6f, 1.3f);
                Taken();
                Took?.Invoke();
                return;
            }
            var cost = free ? 0 : BoxLuck.Cost;
            if (cost > 0 && !p.Spend(cost))
                return;
            Sfx.Play("buy", -3f);
            if (ask != null)
            {
                asking = true;
                ask(cost);
                return;
            }
            Spin(Roll(id => p.guns.Own(id) != null), p, cost);
            Rolled?.Invoke(result, paid);
        }

        public bool Free => state == State.Idle;

        public string Roll(Predicate<string> has) => luck.Roll(has, spots.Length > 1);

        /// <summary>It opens. by: you, or null if a friend is paying.</summary>
        public void Spin(string what, Player by, int cost)
        {
            result = what == BoxLuck.Teddy || guns.ContainsKey(what) ? what : BoxLuck.Guns[0];
            buyer = by;
            paid = cost;
            swap = 0f;
            asking = false;
            Go(State.Spin);
            Sfx.PlayAt("round_end", Spot, -6f, 1.6f);
        }

        /// <summary>The host says no: a friend was first.</summary>
        public void Refuse() => asking = false;

        /// <summary>The gun is out of it.</summary>
        public void Taken()
        {
            if (state == State.Spin || state == State.Ready)
                Go(State.Closing);
        }

        Player buyer;                                                   // null: a friend
        int paid;

        void Go(State to)
        {
            state = to;
            t = 0f;
            if (to != State.Spin && to != State.Ready && to != State.Teddy)
                Show("");
        }

        void Show(string id)
        {
            if (id == shown)
                return;
            if (guns.TryGetValue(shown, out var was))
                was.SetActive(false);
            if (guns.TryGetValue(id, out var now))
                now.SetActive(true);
            bear.gameObject.SetActive(id == BoxLuck.Teddy);
            shown = id;
        }

        void Update()
        {
            var dt = Time.deltaTime;
            t += dt;
            var isOpen = false;
            switch (state)
            {
                case State.Spin:
                    isOpen = true;
                    var k = Mathf.Clamp01(t / SpinTime);
                    show.localPosition = new Vector3(0, Seam + 0.15f + k * 0.55f, 0);
                    swap -= dt;
                    if (t >= SpinTime - 0.3f)
                        Show(result);
                    else if (swap <= 0f)
                    {
                        swap = Mathf.Lerp(0.07f, 0.32f, k * k);
                        Show(BoxLuck.Guns[Random.Range(0, BoxLuck.Guns.Length)]);
                        Sfx.PlayAt("points", Spot, -10f, Random.Range(1.4f, 1.8f));
                    }
                    if (t < SpinTime)
                        break;
                    if (result != BoxLuck.Teddy)
                    {
                        Go(State.Ready);
                        break;
                    }
                    Go(State.Teddy);
                    Sfx.PlayAt("zombie_groan3", Spot, -2f, 1.8f);       // the box laughs at you
                    if (paid > 0 && buyer)
                        buyer.Earn(paid);
                    Leaving?.Invoke();
                    break;
                case State.Ready:
                    isOpen = true;
                    show.localPosition = new Vector3(0, Seam + 0.7f - Mathf.Clamp01(t / ReadyTime) * 0.6f, 0);
                    if (t >= ReadyTime)
                        Go(State.Closing);
                    break;
                case State.Closing:
                    if (t > 0.8f)
                        Go(State.Idle);
                    break;
                case State.Teddy:
                    // it shakes, lifts off and spins away
                    isOpen = true;
                    if (t <= 1.5f)
                        chest.localPosition = new Vector3(Mathf.Sin(t * 40f) * 0.03f, 0, 0);
                    else
                    {
                        chest.localPosition += Vector3.up * (dt * (2f + (t - 1.5f) * 6f));
                        chest.Rotate(0, dt * (t - 1.5f) * 460f, 0);
                    }
                    if (t < 3.2f)
                        break;
                    Go(State.Away);
                    chest.gameObject.SetActive(false);
                    solid.enabled = hole.enabled = false;
                    break;
                case State.Away:
                    if (t > 6f && ask == null)
                        PutAt((spot + 1 + Random.Range(0, spots.Length - 1)) % spots.Length);
                    break;
            }
            open = Mathf.MoveTowards(open, isOpen ? 1f : 0f, dt * (isOpen ? 2.5f : 3.5f));
            var wobble = state == State.Spin ? Mathf.Sin(Time.time * 30f) * 1.7f : 0f;
            lid.localRotation = Quaternion.Euler(-open * 112f + wobble, 0, 0);
            glow.transform.localScale = new Vector3(1.1f * open, 0.55f * open, 1f);
            lamp.intensity = 1.2f + open * 2.5f;
            show.localRotation = Quaternion.Euler(0, state == State.Ready ? Mathf.Sin(Time.time * 2f) * 14f : 0f, 0);
        }
    }
}
