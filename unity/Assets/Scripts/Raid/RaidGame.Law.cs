using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

namespace DeadSix
{
    /// <summary>The police: who's wanted, alarms, orders, arrests and pay. And the body cams.</summary>
    public partial class RaidGame
    {
        const float QuarrelFor = 25f;               // seconds two squads shoot at each other on sight
        const int PayArrest = 2500, PayKill = 600, PayInnocent = -1000;
        const float PayShare = 0.25f;               // of the loot they were carrying
        const float RadioEvery = 1.5f, RadioReach = 200f;      // seconds, metres: cops telling each other where a wanted driver is
        const float CallStays = 60f;                // seconds an alarm is on a cop's map

        // the body cam
        public const float Step = 0.5f;             // seconds between two points of somebody's route
        const float Remembers = 80f, ShownFor = 60f;        // seconds

        public bool handsUp;
        public Vector3? callAt;                     // for cops: where the alarm rings
        float callUntil;
        readonly Dictionary<(int, int), float> quarrels = new Dictionary<(int, int), float>();      // two teams, and until when
        readonly List<(Vector3 at, float until)> rang = new List<(Vector3, float)>();
        float stepIn;

        /// <summary>One person in the body cam footage. Every route ends at the moment of the kill, one point every Step seconds.</summary>
        public class Route
        {
            public string name, gun;
            public Vector3[] at;
            public float[] yaw;
        }

        public class Footage
        {
            public int team;
            public float left;                      // how much longer you can see it
            public List<Route> list;                // the one who died, then the rest of their squad
        }

        /// <summary>The footage you got last, or null.</summary>
        public Footage route;

        void ListenForLaw()
        {
            Net.FromHost("flags", (by, m) => Flags(Find(m.Int()), m.Int(), m.Text()));
            Net.FromHost("alarm", (by, m) => StartCoroutine(Alarm(m.Vector())));
            Net.FromHost("stop", (by, m) =>
            {
                if (!Inside || handsUp || downed)
                    return;
                Board.ShowOrder(RaidBot.OrderTime);
                Sfx.Play("whistle", -4f);
            });
            Net.FromHost("jailed", (by, m) => Jailed(m.Int(), m.Int()));
            Net.FromHost("paid", (by, m) => Paid(m.Int(), m.Text()));
            Net.FromHost("footage", (by, m) => GotFootage(m));
            Net.FromAnyone("order", (by, m) =>
            {
                if (Net.IsHost && Find(by) is Raider f && f.team == Cops)
                    Order(f, (Raider)Find(m.Int()));
            });
            Net.FromAnyone("cuff", (by, m) =>
            {
                if (Net.IsHost && Find(by) is Raider f && f.team == Cops && f.alive)
                    Arrest(f, (Raider)Find(m.Int()));
            });
            Net.FromAnyone("seized", (by, m) => Took((Raider)Find(by), m.Int()));
        }

        // ================================================================= who's after whom (host)
        static (int, int) Pair(int a, int b) => (Mathf.Min(a, b), Mathf.Max(a, b));

        /// <summary>Two teams are shooting at each other. It's forgotten after a while.</summary>
        public void Quarrel(int a, int b) => quarrels[Pair(a, b)] = Time.time + QuarrelFor;
        public bool Quarrels(int a, int b) => quarrels.TryGetValue(Pair(a, b), out var until) && until > Time.time;

        void Blame(Raider by, Raider to)
        {
            if (by.team != Cops)
            {
                MakeWanted(by, "You're wanted for shooting somebody");
                Quarrel(by.team, to.team);
            }
            else if (!to.Is(Raider.Wanted) && !to.wronged)
            {
                to.wronged = true;
                Pay(by, PayInnocent, "You shot somebody who isn't wanted");
            }
        }

        void MakeWanted(Raider f, string why)
        {
            if (f != null && f.team != Cops && !f.Is(Raider.Wanted))
                Tell(new Msg("flags").Put(f.id).Put(f.flags | Raider.Wanted).Put(why));
        }

        void Flags(Fighter f, int flags, string why)
        {
            if (f == null)
                return;
            f.flags = flags;
            if (f != Me || why == "")
                return;
            hud.Big("WANTED", why + ". The police will come after you", 4f, new Color(1f, 0.4f, 0.3f));
            Sfx.Play("deny", -6f);
        }

        void RingAlarm(Vector3 at)
        {
            rang.RemoveAll(r => r.until < Time.time);
            if (rang.Exists(r => Vector3.Distance(r.at, at) < QuietWithin))
                return;
            rang.Add((at, Time.time + QuietFor));
            Tell(new Msg("alarm").Put(at));
            foreach (var f in Crew(Cops))
                if (f.body is RaidBot b)
                    b.CalledTo(at);
        }

        float radioed = -99f;

        /// <summary>Host: a cop sees this wanted driver. The other cops within reach come running, on foot.</summary>
        public void Radio(Fighter who)
        {
            if (Time.time - radioed < RadioEvery)
                return;
            radioed = Time.time;
            foreach (var f in Crew(Cops))
                if (f.alive && f.body is RaidBot b && Vector3.Distance(f.At, who.At) < RadioReach)
                    b.Chase(who.At);
        }

        IEnumerator Alarm(Vector3 at)
        {
            if (cop && how == "")
            {
                callAt = at;
                callUntil = Time.time + CallStays;
                board.Line("Alarm! It's on your map");
            }
            for (var i = 0; i < 6; i++)
            {
                Sfx.PlayAt("alarm", at + Vector3.up * 2f, 6f);
                yield return new WaitForSeconds(1.95f);
            }
            while (Time.time < callUntil)
                yield return null;
            callAt = null;
        }

        /// <summary>Shots carry. Bots nearby may come and look.</summary>
        void HeardShot(Raider f)
        {
            foreach (var o in fighters)
                if (o.alive && o.team != f.team && o.body is RaidBot b && Vector3.Distance(o.At, f.At) < (o.team == Cops ? 90f : 50f))
                    b.Hears(f.At);
        }

        // ================================================================= stop, police
        /// <summary>You, as a cop: the wanted person in front of you has to stop.</summary>
        void Shout()
        {
            Fighter best = null;
            var most = 0.86f;
            var eye = player.view.transform;
            foreach (var f in fighters)
            {
                if (f.team == Cops || !f.alive || !f.body || !R(f).Is(Raider.Wanted) || Downed(f))
                    continue;
                var to = f.Chest - eye.position;
                var facing = Vector3.Dot(to.normalized, eye.forward);
                if (to.magnitude > 30f || facing <= most || !CarGlass.Sees(eye.position, f.Aim))
                    continue;
                (most, best) = (facing, f);
            }
            if (best == null)
            {
                hud.Big("", "Nobody wanted in front of you", 1.5f);
                return;
            }
            hud.Big("", $"You told {best.name} to stop", 2f);
            Net.Send(new Msg("order").Put(best.id), Net.Host1);
        }

        /// <summary>Host: a cop tells somebody to put their hands up.</summary>
        public void Order(Raider by, Raider f)
        {
            if (f == null || !f.alive || Downed(f) || Time.time - f.told < 4f)
                return;
            f.told = Time.time;
            if (!f.bot)
            {
                Net.Send(new Msg("stop"), f.id);
                return;
            }
            if (!(f.body is RaidBot b))
                return;
            var will = 0.5f + (f.health < 50f ? 0.3f : 0f) - (Time.time - f.lastShot < 1.6f ? 0.2f : 0f) - 0.08f * skill;
            if (Random.value < will * (by.bot ? 0.7f : 1f))
                StartCoroutine(GiveUp(b));
            else if (by.Here && People(f.team) == 0)        // a person's squad waits for what they do
                b.WontStop(by.At);
        }

        static IEnumerator GiveUp(RaidBot b)
        {
            yield return new WaitForSeconds(Random.Range(0.6f, 1.4f));
            if (b && b.Alive && !b.Crawls)
                b.givingUp = RaidBot.GivesUpFor;
        }

        public bool GaveUp(Fighter f) => f == Me ? handsUp : f.body && (f.body.now.doing & Doing.HandsUp) != 0;

        void PutHandsUp(bool up)
        {
            if (up && Car.Mine)
            {
                hud.Big("", "Get out of the car first", 2f);
                return;
            }
            if (up && !Mine.Is(Raider.Wanted))
            {
                hud.Big("", "The police aren't after you", 2f);
                return;
            }
            handsUp = up;
            if (up)
                hud.Big("HANDS UP", "Wait for a cop to arrest you, or press X to change your mind", 4f, new Color(0.55f, 0.75f, 1f));
        }

        // ================================================================= arrests
        public bool CanCuff(Raider who) => cop && CanBeTaken(who);

        public void StartCuffing(Raider who)
        {
            if (!Free || !CanCuff(who))
                return;
            Sfx.Play("cuffs", -4f);
            StartJob("Arresting " + who.name, RaidBot.CuffTime, () => Net.Send(new Msg("cuff").Put(who.id), Net.Host1));
        }

        public void Arrest(Raider by, Raider f)
        {
            if (!running || f == null || !CanBeTaken(f) || !by.Here || !f.Here || Vector3.Distance(by.At, f.At) > 4.5f)
                return;
            f.jailer = by.id;
            by.falls = 0;
            Pay(by, PayArrest, "Arrested " + f.name);
            if (f.bot)
                Took(f, Enumerable.Range(0, f.body is RaidBot b ? b.searched : 0).Sum(i => Items.Total(Loot.Roll("body")) / 2));
            Tell(new Msg("jailed").Put(f.id).Put(by.id));
            CheckSquad(f.team);
        }

        void Jailed(int id, int byId)
        {
            var f = Find(id);
            var by = Find(byId);
            if (f == null)
                return;
            f.alive = false;
            f.flags = Raider.Away;
            f.backIn = float.MaxValue;
            if (f == Me)
            {
                UseUp();
                Board.PutTicketAway();
                seized = kit.Confiscate();
                byWhom = by != null ? by.name : "the police";
                Net.Send(new Msg("seized").Put(Items.Total(seized)), Net.Host1);
                Finish("arrested");
                return;
            }
            if (Matters(f) || by != null && Matters(by))
                board.Line($"{f.name} was arrested");
            // on the ground with their hands up until they're taken away
            if (!f.body)
                return;
            var b = f.body;
            f.body = null;
            b.enabled = false;
            b.struck = null;
            Destroy(b.GetComponent<CuffPoint>());
            Destroy(b.gameObject, 6f);
        }

        /// <summary>Host: what somebody who was arrested turned out to be carrying. The cop gets a share.</summary>
        void Took(Raider f, int worth)
        {
            if (!Net.IsHost || f == null || f.jailer == 0)
                return;
            Pay(Find(f.jailer), (int)(Mathf.Clamp(worth, 0, 200000) * PayShare), "Share of the loot");
            f.jailer = 0;
        }

        void Pay(Fighter f, int much, string what)
        {
            if (f != null && !f.bot && much != 0)
                Net.Send(new Msg("paid").Put(much).Put(what), f.id);
        }

        void Paid(int much, string what)
        {
            if (how != "" && how != "shift")
                return;
            pay = Mathf.Max(pay + much, 0);
            board.Line($"{what}   {(much > 0 ? "+" : "")}{Ui.Money(much)}");
            Sfx.Play(much > 0 ? "buy" : "deny", -8f);
        }

        // ================================================================= body cams
        /// <summary>Host: where everybody is, every half second.</summary>
        void RememberRoutes(float dt)
        {
            stepIn -= dt;
            if (stepIn > 0f)
                return;
            stepIn = Step;
            foreach (var f in fighters)
            {
                if (!f.alive || !f.Here || f.At.y < Hidden.y + 10f)
                    continue;
                var trail = R(f).trail;
                trail.Add(new Raider.Step { when = Time.time, at = f.At, yaw = f.you ? f.you.transform.eulerAngles.y : f.body.now.yaw });
                if (trail.Count > Remembers / Step)
                    trail.RemoveAt(0);
            }
        }

        /// <summary>The squad that killed somebody gets their body cam: their route, and where their squad was.</summary>
        void SendFootage(Raider by, Raider to)
        {
            var see = Crew(by.team).Where(f => !f.bot && f.alive).ToList();
            if (see.Count == 0 || to.trail.Count < 2)
                return;
            var first = to.trail[0].when;
            var m = new Msg("footage").Put((byte)to.team);
            var who = Crew(to.team).Cast<Raider>().Where(f => f != to && f.alive && f.trail.Count(s => s.when >= first) > 1).Prepend(to).ToList();
            m.Put((byte)who.Count);
            foreach (var f in who)
            {
                var steps = f.trail.Where(s => s.when >= first).ToList();
                m.Put(f.name).Put(f.gun).Put(steps.Select(s => s.at).ToArray()).Put(steps.Select(s => s.yaw).ToArray());
            }
            foreach (var f in see)
                Net.Send(m, f.id);
        }

        void GotFootage(Msg m)
        {
            var team = Mathf.Min(m.Byte(), TeamCount - 1);
            var list = new List<Route>();
            for (var left = (int)m.Byte(); left > 0; left--)
            {
                var r = new Route { name = m.Text(), gun = Known(m.Text()), at = m.Vectors(), yaw = m.Floats() };
                if (r.at.Length > 1 && r.at.Length == r.yaw.Length)
                    list.Add(r);
            }
            if (how != "" || list.Count == 0)
                return;
            route = new Footage { team = team, list = list, left = ShownFor };
            Board.NewFootage();
        }
    }
}
