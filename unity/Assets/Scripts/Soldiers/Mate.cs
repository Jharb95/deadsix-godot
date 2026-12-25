using UnityEngine;
using Random = UnityEngine.Random;

namespace DeadSix
{
    /// <summary>
    /// An AI teammate in zombies mode, from the debug menu:
    ///   1. somebody is down: run over and help them up
    ///   2. a zombie in sight: shoot it, and back away if it gets close
    ///   3. otherwise: stay near you
    /// The same numbers as the Godot version's bot.gd.
    /// </summary>
    public class Mate : Bot, IPrey
    {
        public const int Most = 3;
        static readonly string[] names = { "Hudson", "Reyes", "Novak" }, guns = { "m4", "ak47", "mp5" };
        // everybody has their own place around you, so they don't stand inside each other
        static readonly Vector3[] places = { new Vector3(-2.4f, 0, -0.8f), new Vector3(2.4f, 0, -0.8f), new Vector3(0, 0, -3f) };

        const float Sight = 32f;                    // metres
        const float TooClose = 3.2f;                // backs away from zombies nearer than this
        const float FollowFrom = 7f, FollowTo = 2f; // starts walking when you're this far away, stops this close to its own place
        const float Helps = 1.8f;                   // helps somebody up from here

        ZombiesGame game;
        int number;
        Zombie foe;
        float look, bleeding, helping, sinceHurt = 99f;
        bool following;

        public float Health { get; private set; } = Vitals.Full;
        public int Points { get; private set; }
        public bool Up { get; private set; } = true;
        public bool Down => !Up && bleeding > 0f;       // otherwise they're out until the next round
        public bool god;

        public static Mate Join(ZombiesGame game, int number)
        {
            var m = Make<Mate>(-1 - number, names[number], "", false, game.PlaceBeside(places[number]), game.You.move.yaw);
            m.game = game;
            m.number = number;
            m.Give(guns[number]);
            m.gameObject.AddComponent<HelpUp>().who = m;
            return m;
        }

        // ================================================================= what zombies see
        Vector3 IPrey.Going => Velocity;
        bool IPrey.InAir => false;
        void IPrey.Push(Vector3 by) { }

        void IPrey.Bite(float damage, Vector3 from, Zombie by)
        {
            if (!Up || god)
                return;
            Health -= damage;
            sinceHurt = 0f;
            if (Health > 0f)
                return;
            Health = 0f;
            Up = false;
            down = true;
            bleeding = ZombiesGame.BleedOut;
            loading = -1f;
            helping = 0f;
            foe = null;
        }

        public void GetUp(float health)
        {
            Up = true;
            down = false;
            Health = health;
            sinceHurt = 0f;
            bleeding = 0f;
            Model.gameObject.SetActive(true);
        }

        /// <summary>A new round: whoever was out comes back.</summary>
        public void NewRound()
        {
            if (Up || Down)
                return;
            Place(game.PlaceBeside(places[number]), game.You.move.yaw);
            GetUp(Vitals.Full);
        }

        public void Earn(int points) => Points += points;

        // ================================================================= every frame
        protected override void Think(float dt)
        {
            now.speed = now.pitch = 0f;
            now.doing = 0;
            now.progress = -1f;
            now.crouch = Up ? 0f : 1f;
            if (!Up)
            {
                bleeding -= dt;
                if (bleeding <= 0f)
                    Model.gameObject.SetActive(false);
                return;
            }
            sinceHurt += dt;
            if (sinceHurt > Vitals.RegenDelay)
                Health = Mathf.Min(Vitals.Full, Health + Vitals.RegenRate * dt);
            look -= dt;
            if (look <= 0f)
            {
                look = 0.2f;
                foe = FindFoe();
            }
            if (foe && !foe.Alive)
                foe = null;

            facing = foe;
            var friend = game.NearestDown(now.at);
            if (friend != null)
                Help(friend, dt);
            else
            {
                helping = 0f;
                if (foe && Flat(foe.Feet - now.at).magnitude < TooClose)
                    WalkTo(now.at + Flat(now.at - foe.Feet).normalized * 3f, Walk, dt);
                else
                    Follow(dt);
            }
            var sprints = now.speed >= Run * Tuning.Of("player_speed") * 0.99f;
            var busy = Load(dt);
            if (foe && !sprints && helping <= 0f)
            {
                now.yaw = YawTo(foe.Feet - now.at);
                var to = foe.Feet + Vector3.up * 1.2f - Sees;
                if (!busy)
                {
                    now.pitch = Mathf.Atan2(to.y, Flat(to).magnitude) * Mathf.Rad2Deg;
                    TryShot();
                }
            }
            Show(sprints ? Doing.Sprint : foe ? Doing.Aim : 0);
        }

        Zombie FindFoe()
        {
            Zombie best = null;
            var near = Sight;
            foreach (var z in Zombie.All)
            {
                if (!z.Alive || !z.OutOfGround)
                    continue;
                var far = Vector3.Distance(z.Feet, now.at);
                if (far >= near || !Clear(Sees, z.Feet + Vector3.up * 1.2f))
                    continue;
                near = far;
                best = z;
            }
            return best;
        }

        void Help(IPrey who, float dt)
        {
            if (Flat(who.Feet - now.at).magnitude > Helps)
            {
                helping = 0f;
                facing = false;
                WalkTo(who.Feet, Run, dt);
                return;
            }
            now.yaw = YawTo(who.Feet - now.at);
            now.crouch = 1f;
            helping += dt;
            if (helping < ZombiesGame.HelpTime)
                return;
            helping = 0f;
            game.HelpedUp(who);
        }

        void Follow(float dt)
        {
            var place = game.PlaceBeside(places[number]);
            var gap = Flat(game.You.transform.position - now.at).magnitude;
            if (gap > FollowFrom)
                following = true;
            else if (Flat(place - now.at).magnitude < FollowTo)
                following = false;
            if (following)
                WalkTo(place, gap > 12f && !foe ? Run : Walk, dt);
        }

        void TryShot()
        {
            if (Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y, now.yaw)) > 11.5f || cooldown > 0f || !body.ReadyToShoot || !Clear(Sees, foe.Feet + Vector3.up * 1.2f))
                return;
            // a bit slower than you can fire, and less accurate the further away the zombie is
            cooldown = 60f / stats.rpm * Random.Range(1.4f, 2.2f);
            mag--;
            ShowShot(now.gun);
            var from = Muzzle;
            var head = Random.value < 0.15f;
            var at = foe.Feet + Vector3.up * (head ? 1.6f : 1.15f);
            var dir = (at - from).normalized;
            if (Random.value > Mathf.Clamp(1f - Vector3.Distance(from, at) / 50f, 0.4f, 0.9f))
            {
                Fx.Tracer(from, at + dir * 4f + new Vector3(Random.Range(-0.6f, 0.6f), Random.Range(-0.2f, 0.7f), Random.Range(-0.6f, 0.6f)));
                return;
            }
            Fx.Tracer(from, at);
            var killed = foe.TakeHit(stats.damage * (head ? stats.head : 1f), head, at, dir);
            Points += game.PowerUps.Earned(killed ? Pay.ForKill(head, false) : Pay.Hit);
            if (killed)
                foe = null;
        }

        /// <summary>Hold E next to them.</summary>
        class HelpUp : Usable
        {
            public Mate who;
            protected override Vector3 Spot => who.Feet + Vector3.up * 0.8f;
            public override string Prompt(Player p) => who && who.Down && p.alive ? $"Hold E to help {who.title} up" : "";
            public override void Use(Player p) => who.game.StartHelping(who);
        }
    }
}
