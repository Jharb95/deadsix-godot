using System.Collections.Generic;
using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// Something you can search: a container or a shelf in the city, a body, or a bag somebody dropped. The host knows what's
    /// inside. Everybody else hears it when they look.
    /// </summary>
    public class LootBox : Usable
    {
        public const int Room = 30;             // stacks that fit
        const float DrawnTo = 60f;              // metres

        public int id;
        public string kind, title;
        public bool rich;
        public bool bare;                       // a shelf that's part of the city: there's nothing to draw
        public LockKind needs;                      // what it was locked with, also after it's open
        public bool open = true;
        public float drilled;                   // Time.time when the drill is through; 0: there is none
        public RaidGame game;
        public List<Stack> stacks = new List<Stack>();
        public bool empty;
        public bool searched;                   // on this computer: you've seen what was in it

        // only the host uses these
        public bool rolled;                     // it has been decided what's in here
        public readonly HashSet<int> lookers = new HashSet<int>();

        GameObject model, drill, plate;
        float tall = 0.35f, lies;

        public static LootBox Make(RaidGame game, int id, string kind, Vector3 at, float yaw, bool rich, bool bare, LockKind needs, string title)
        {
            var go = new GameObject("Loot " + kind);
            go.transform.SetParent(game.transform, false);
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0));
            var b = go.AddComponent<LootBox>();
            (b.game, b.id, b.kind, b.rich, b.bare, b.needs, b.open) = (game, id, kind, rich, bare, needs, needs == LockKind.None);
            b.title = string.IsNullOrEmpty(title) ? Loot.Tables[b.Table].name : title;
            if (bare)
                b.tall = 1.5f;
            else if (kind == "body")
                b.lies = RaidGame.BodyLies;     // the body itself is on the ground already; later only a bag is left
            else
                b.ShowModel(kind == "bag" ? "duffel" : kind);
            if (!b.open)
                b.ShowLock();
            return b;
        }

        void ShowModel(string what)
        {
            model = Model("Raid/" + what, transform).gameObject;
            var box = Looks.Size(model.transform, transform);
            tall = box.size.y;
            if (kind == "bag" || kind == "body" || kind == "duffel")
                return;                         // you step over those
            var c = gameObject.AddComponent<BoxCollider>();
            gameObject.layer = Layers.World;
            c.center = box.center;
            c.size = box.size;
        }

        /// <summary>A small lit sign in the color of the key you need.</summary>
        void ShowLock()
        {
            var front = model ? Looks.Size(model.transform, transform).max.z : 0.25f;
            plate = new GameObject("Lock sign");
            plate.transform.SetParent(transform, false);
            plate.transform.localPosition = new Vector3(0, Mathf.Max(tall - 0.09f, 0.2f), front + 0.006f);
            foreach (var (size, deep, look) in new[] { (new Vector2(0.17f, 0.055f), 0f, Looks.Solid(new Color(0.02f, 0.02f, 0.022f), 0.2f, 0.5f)), (new Vector2(0.15f, 0.035f), 0.002f, Looks.Sign(Locks.colors[(int)needs])) })
            {
                var r = Looks.Quad("Sign", look, plate.transform);
                r.transform.localPosition = new Vector3(0, 0, deep);
                r.transform.localRotation = Quaternion.Euler(0, 180, 0);
                r.transform.localScale = new Vector3(size.x, size.y, 1f);
            }
        }

        /// <summary>The drill is on it for this many more seconds.</summary>
        public void Drill(float seconds)
        {
            drilled = Time.time + seconds;
            if (drill)
                return;
            drill = new GameObject("Drill");
            drill.transform.SetParent(transform, false);
            var front = model ? Looks.Size(model.transform, transform).max.z : 0.25f;
            // it holds itself on the door, with the bit pointing in
            drill.transform.localPosition = new Vector3(0, Mathf.Max(tall * 0.55f, 0.3f), front);
            drill.transform.localRotation = Quaternion.Euler(90, 0, 0);
            Model("Raid/drill", drill.transform);
            Sfx.Loop(drill, "drill", -3f, 3f, 70f);
        }

        public void Unlock()
        {
            open = true;
            drilled = 0f;
            Destroy(drill);
            Destroy(plate);
        }

        public bool Drilling => drilled > 0f;
        public string Table => Locks.Table(kind, needs);

        /// <summary>In the city itself, and not left behind by somebody.</summary>
        public bool OfCity => kind != "body" && kind != "bag";

        /// <summary>Where you stand to search it.</summary>
        public Vector3 Front => transform.position + transform.forward * (OfCity ? 0.95f : 0.6f);

        protected override Vector3 Spot => transform.position + Vector3.up * Mathf.Clamp(tall * 0.7f, 0.3f, bare ? 1.1f : 0.9f);

        public override string Prompt(Player p) => game.PromptFor(this);
        public override void Use(Player p) => game.Search(this);

        void Update()
        {
            if (drill)
                drill.transform.localPosition += (Vector3)Random.insideUnitCircle * 0.0006f - Vector3.ClampMagnitude(drill.transform.localPosition - Home, 0.002f) * 0.3f;
            if (lies <= 0f)
                return;
            lies -= Time.deltaTime;
            if (lies <= 0f)
                ShowModel("duffel");
        }

        Vector3 Home => new Vector3(0, Mathf.Max(tall * 0.55f, 0.3f), drill.transform.localPosition.z);

        /// <summary>Things far away aren't drawn.</summary>
        public void SeenFrom(Vector3 eye)
        {
            if (model)
                model.SetActive((transform.position - eye).sqrMagnitude < DrawnTo * DrawnTo);
        }
    }

    /// <summary>On everybody you can see in a raid, for when you're a cop and they have their hands up.</summary>
    public class CuffPoint : Usable
    {
        public RaidGame game;
        public Raider who;

        protected override Vector3 Spot => transform.position + Vector3.up * 1.2f;
        public override string Prompt(Player p) => game.CanCuff(who) ? "Press E to arrest " + who.name : "";
        public override void Use(Player p) => game.StartCuffing(who);
    }
}
