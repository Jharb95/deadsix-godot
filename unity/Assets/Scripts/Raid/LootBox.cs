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
        const float DrawnTo = 40f;              // metres

        public int id;
        public string kind, title;
        public bool rich;
        public bool bare;                       // a shelf that's part of the city: there's nothing to draw
        public LockKind needs;                      // what it was locked with, also after it's open
        public bool open = true;
        public float drilled;                   // Time.time when the drill is through; 0: there is none
        public int drilledBy = -1;              // the team that put it on
        public RaidGame game;
        public Fighter planter;                 // host: who put the C4 on
        public List<Stack> stacks = new List<Stack>();
        public bool empty
        {
            get => none;
            set
            {
                none = value;
                if (TakenWhole && model)
                    model.SetActive(!none);     // it's in somebody's pocket now
                if (bare && CityMap.Now)
                    CityMap.Now.ShowGoods(kind, transform.position, !none);
            }
        }
        public bool searched;                   // on this computer: you've seen what was in it

        // only the host uses these
        public bool rolled;                     // it has been decided what's in here
        public readonly HashSet<int> lookers = new HashSet<int>();

        GameObject model, drill, plate;
        DrillBar bar;
        MeshRenderer blink;                     // the light on the C4
        Hatch hatch;
        float beepIn, sinceBeep;
        float tall = 0.35f, deep, lies;
        bool none;
        Vector3? stand, shows;
        Vector3 home;                           // of the drill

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
            if (b.IsHatch)
                b.hatch = Hatch.Make(b.transform);
            if (!b.open && !b.IsDoor)
                b.ShowLock();
            return b;
        }

        void ShowModel(string what)
        {
            model = Model("Raid/" + what, transform).gameObject;
            var box = Looks.Size(model.transform, transform);
            tall = box.size.y;
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;      // nearly all of them stand indoors, where the moon doesn't shine
            deep = box.max.z;
            if (kind == "bag" || kind == "body" || kind == "duffel" || TakenWhole)
                return;                         // you step over those, and a drill on a table is in nobody's way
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

        /// <summary>The drill, or the C4, is on it for this many more seconds, put on by this team.</summary>
        public void Drill(float seconds, int team)
        {
            drilledBy = team;
            drilled = Time.time + seconds;
            if (drill)
                return;
            drill = new GameObject("Drill");
            drill.transform.SetParent(transform, false);
            var front = model ? Looks.Size(model.transform, transform).max.z : 0.25f;
            // it holds itself on the door, with the bit pointing in. On the vault next to the wheel, and C4 right where the two doors meet
            home = IsVault ? new Vector3(-0.99f, 1.38f, 0f) : IsEntrance ? new Vector3(0f, BankDoor.ChargeHigh, 0f) : IsHatch ? new Vector3(0f, Hatch.Top, 0f) : new Vector3(0, Mathf.Max(tall * 0.55f, 0.3f), front);
            drill.transform.localPosition = home;
            drill.transform.localRotation = IsHatch ? Quaternion.Euler(0, 24, 0) : Quaternion.Euler(90, 0, 0);       // C4 lies on a hatch
            Model(IsVault ? "Raid/vault_drill" : TakesC4 ? "Raid/c4" : "Raid/drill", drill.transform);
            bar = DrillBar.Make(this, drill.transform, IsVault ? 0.56f : 0.34f);
            if (TakesC4)
            {
                FuseClock.Make(this, drill.transform);
                blink = Looks.Quad("Light", Looks.Glow(new Color(6f, 0.25f, 0.1f)), drill.transform);
                blink.transform.localPosition = Axes.Flip(new Vector3(0.031f, 0.078f, 0.012f));
                blink.transform.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
                blink.transform.localScale = Vector3.one * 0.06f;
                blink.enabled = false;
                beepIn = 0f;
                return;
            }
            var sound = Sfx.Loop(drill, "drill", IsVault ? 0f : -3f, 3f, 70f);
            if (IsVault && sound)
                sound.pitch = 0.72f;            // a bigger motor
        }

        /// <summary>atOnce: it was open already when you came in.</summary>
        public void Unlock(bool atOnce = false)
        {
            if (IsVault && !open && CityMap.Now && CityMap.Now.vault)
                CityMap.Now.vault.Open(atOnce);
            if (IsEntrance && !open && CityMap.Now && CityMap.Now.bank)
                CityMap.Now.bank.Blow(atOnce);
            if (hatch && !open)
                hatch.Blow(atOnce);
            open = true;
            drilled = 0f;
            Destroy(drill);
            if (bar)
                Destroy(bar.gameObject);
            Destroy(plate);
        }

        /// <summary>The bank's vault door: there's nothing in it, but a room full of money behind it.</summary>
        public bool IsVault => kind == "vault";

        /// <summary>The bank's front doors, which take C4.</summary>
        public bool IsEntrance => kind == "bank";
        /// <summary>A hatch in the ground that takes C4 too: a way out of the city, see Hatch.</summary>
        public bool IsHatch => kind == "hatch";
        public bool TakesC4 => IsEntrance || IsHatch;

        /// <summary>One of those: it opens, but there's nothing in it.</summary>
        public bool IsDoor => IsVault || IsEntrance || IsHatch;

        /// <summary>How long the drill or the fuse takes, in seconds.</summary>
        public float TakesFor => IsHatch ? Locks.HatchFuse : Locks.TimeFor(needs);

        public bool Drilling => drilled > 0f;
        public string Table => Locks.Table(kind, needs);

        /// <summary>In the city itself, and not left behind by somebody.</summary>
        public bool OfCity => kind != "body" && kind != "bag";

        /// <summary>Nothing to look through: you pick up the thing itself.</summary>
        public bool TakenWhole => kind == "drill";

        /// <summary>Where you stand to search it, on the floor: it may be on a counter.</summary>
        public Vector3 Front
        {
            get
            {
                if (stand is Vector3 known)
                    return known;
                var at = transform.position + transform.forward * (OfCity ? 0.95f : 0.6f);
                if ((kind == "register" || TakenWhole) && Physics.Raycast(at + Vector3.up * 0.3f, Vector3.down, out var floor, 2.5f, 1 << Layers.World))
                    at.y = floor.point.y;
                stand = at;
                return at;
            }
        }

        public override Vector3 Dot
        {
            get
            {
                if (kind == "body" || lies > 0f)
                    return transform.position + Vector3.up * 0.3f;
                if (IsHatch)
                    return transform.position + Vector3.up * 0.08f;
                if (IsVault)                    // the wheel
                    return transform.position + Vector3.up * 1.47f + transform.forward * 0.4f;
                if (IsEntrance)                 // where the C4 goes
                    return transform.position + Vector3.up * BankDoor.ChargeHigh + transform.forward * 0.05f;
                if (!bare)                      // tills and drills show it from every side, the others stand against a wall
                    return transform.position + Vector3.up * (tall * 0.55f) + transform.forward * (kind == "register" || TakenWhole ? 0f : deep);
                if (shows is Vector3 known)
                    return known;
                var from = transform.position + Vector3.up * 1.1f;
                var out1 = from + transform.forward * 1.2f;
                shows = known = Physics.Raycast(out1, -transform.forward, out var face, 1.4f, 1 << Layers.World) ? face.point : from + transform.forward * 0.25f;
                return known;
            }
        }

        public override Vector3 DotSeen => IsHatch ? Dot : bare ? Dot + transform.forward * 0.08f : new Vector3(Dot.x, transform.position.y + tall + 0.05f, Dot.z);
        public override bool HasDot => !none && !(IsDoor && open && !IsHatch);

        protected override Vector3 Spot => IsHatch ? Dot : transform.position + Vector3.up * Mathf.Clamp(tall * 0.7f, 0.3f, bare ? 1.1f : 0.9f);

        public override string Prompt(Player p) => game.PromptFor(this);
        public override void Use(Player p) => game.Search(this);

        void Update()
        {
            if (drill && TakesC4)
                Tick();
            else if (drill)
                drill.transform.localPosition += (Vector3)Random.insideUnitCircle * 0.0006f - Vector3.ClampMagnitude(drill.transform.localPosition - home, 0.002f) * 0.3f;
            if (lies <= 0f)
                return;
            lies -= Time.deltaTime;
            if (lies <= 0f)
                ShowModel("duffel");
        }

        /// <summary>The C4 beeps, faster and faster until it goes off.</summary>
        void Tick()
        {
            beepIn -= Time.deltaTime;
            blink.enabled = beepIn > 0f && sinceBeep < 0.08f;
            sinceBeep += Time.deltaTime;
            if (beepIn > 0f)
                return;
            var left = Mathf.Max(drilled - Time.time, 0f);
            beepIn = left < 1.2f ? 0.09f : Mathf.Lerp(0.16f, 1f, left / 20f);
            sinceBeep = 0f;
            Sfx.PlayAt("c4_beep", drill.transform.position, -4f);
        }

        /// <summary>Things far away aren't drawn.</summary>
        public void SeenFrom(Vector3 eye)
        {
            if (model)
                model.SetActive(!(TakenWhole && none) && (transform.position - eye).sqrMagnitude < DrawnTo * DrawnTo);
        }
    }

    /// <summary>On everybody you can see in a raid, for when you're a cop and they have their hands up.</summary>
    public class CuffPoint : Usable
    {
        public RaidGame game;
        public Raider who;

        protected override Vector3 Spot => transform.position + Vector3.up * (who != null && RaidGame.Downed(who) ? 0.5f : 1.2f);
        public override bool HasDot => false;
        public override string Prompt(Player p) => game.CanCuff(who) ? "Press E to arrest " + who.name : game.CanHelp(who) ? $"Press E to help {who.name} up" : "";
        public override void Use(Player p)
        {
            if (game.CanHelp(who))
                game.StartHelping(who);
            else
                game.StartCuffing(who);
        }
    }
}
