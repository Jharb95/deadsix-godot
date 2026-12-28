using UnityEngine;
using Random = UnityEngine.Random;

namespace DeadSix
{
    /// <summary>
    /// A computer player in PvP, run by the host. It keeps a spot warm until a person takes it.
    ///   1. an enemy in sight: turn, take a moment to react, then shoot in bursts while stepping side to side
    ///   2. lost sight of them: go and look where they were last
    ///   3. otherwise: run around the map, usually toward where the fighting is
    /// </summary>
    public class PvpBot : Bot
    {
        public static readonly string[] Guns = { "m4", "ak47", "mp5", "uzi", "scar", "rpk", "saiga" };

        /// <summary>
        /// react: seconds before the first shot. miss: how far off the first shots are, in radians. steady: how much of that is
        /// left once they've been aiming at you for a while. rest: seconds between bursts.
        /// </summary>
        public class Skill
        {
            public string name;
            public float react, miss, steady, rest;
        }

        public static readonly Skill[] Skills =
        {
            new Skill { name = "Easy", react = 0.95f, miss = 0.075f, steady = 0.55f, rest = 1f },
            new Skill { name = "Normal", react = 0.60f, miss = 0.048f, steady = 0.45f, rest = 0.65f },
            new Skill { name = "Hard", react = 0.32f, miss = 0.030f, steady = 0.35f, rest = 0.35f },
        };

        const float Settle = 1.6f;
        const float FarSight = 60f;             // metres
        const float SideSight = 0.25f;          // how far to the side: 1 = only straight ahead, 0 = half of everything
        const float Feels = 5f;                 // notices anyone this close, whichever way it looks
        const float Forgets = 5f;               // seconds it keeps looking for someone it lost
        const float HalfWide = 0.24f;           // how wide a body is to a bullet, from the middle

        public PvpGame game;
        public Fighter me;

        protected Fighter enemy;
        protected bool sees;
        protected float look, watched, lost = 99f;        // until the next look around; how long it has had this enemy in sight; since it last saw them
        protected Vector3 lastSeen, goal;
        int burst;
        float sideWay = 1f, sideTime, goalTime;

        // ================================================================= what a mode can change
        protected virtual Skill HowGood => Skills[Mathf.Clamp(game.skill, 0, 2)];
        /// <summary>How close somebody has to be before it wants to fight them.</summary>
        protected virtual float PicksFights(Fighter who) => FarSight;
        /// <summary>What it does with nobody to fight or look for.</summary>
        /// <summary>Whether it shoots at somebody it's looking at.</summary>
        protected virtual bool MayShoot(Fighter who) => true;

        protected virtual void Idle(float dt)
        {
            goalTime -= dt;
            if (goalTime <= 0f || Flat(goal - now.at).magnitude < 2f)
            {
                goalTime = Random.Range(8f, 15f);
                goal = game.SomewhereToGo(me.team);
                NewWay();
            }
            WalkTo(goal, Run, dt);
            if (now.speed <= 0f)
                goalTime = 0f;                  // as close as it gets: somewhere else then
        }

        // ================================================================= every frame
        protected override void Think(float dt)
        {
            now.speed = 0f;
            if (!game.running)
                return;
            look -= dt;
            lost += dt;
            if (enemy != null && (!enemy.alive || !enemy.Here))
            {
                if (sees)
                    lost = 99f;
                enemy = null;
                sees = false;
            }
            if (look <= 0f)
            {
                look = Random.Range(0.12f, 0.2f);
                LookAround();
            }
            var busy = Load(dt);
            facing = sees;
            if (sees)
            {
                watched += dt;
                lost = 0f;
                lastSeen = enemy.At;
                Dodge(dt);
                now.yaw = YawTo(enemy.At - now.at);
                if (!busy && MayShoot(enemy))
                    TryShot();
            }
            else
            {
                watched = 0f;
                Roam(dt);
                if (!busy && lost > 2f && mag < stats.mag / 2)
                    StartLoading();
            }
            var to = sees ? enemy.Aim - Sees : Vector3.zero;
            now.pitch = sees && loading < 0f ? Mathf.Atan2(to.y, Flat(to).magnitude) * Mathf.Rad2Deg : 0f;
            Show(sees ? Doing.Aim : now.speed >= Run * Tuning.Of("player_speed") * 0.99f ? Doing.Sprint : 0);
        }

        void LookAround()
        {
            Fighter best = null;
            var near = FarSight;
            foreach (var e in game.EnemiesOf(me))
            {
                var far = Vector3.Distance(e.At, now.at);
                if (e == enemy)
                    far *= 0.6f;                // finish what you started
                if (far >= near || far > PicksFights(e) || !Notices(e, far) || !CarGlass.Sees(Sees, e.Aim))
                    continue;
                near = far;
                best = e;
            }
            if (best != null && best != enemy)
                watched = 0f;
            sees = best != null;
            if (sees)
                enemy = best;
        }

        /// <summary>Whether it would look their way. If something is in between, it still doesn't see them.</summary>
        protected virtual bool Notices(Fighter e, float far) =>
            far < Feels || e == enemy || Vector3.Dot(Flat(e.At - now.at).normalized, transform.forward) > SideSight;

        /// <summary>Somebody shot it: turn around and look for them.</summary>
        public virtual void HurtBy(Fighter who)
        {
            if (who == null || sees || !who.Here)
                return;
            enemy = who;
            lastSeen = who.At;
            lost = 0f;
            look = Mathf.Min(look, 0.1f);
        }

        // ================================================================= moving
        /// <summary>Side to side while shooting, closer if they're far away, back if they're in your face.</summary>
        protected virtual void Dodge(float dt)
        {
            sideTime -= dt;
            if (sideTime <= 0f)
            {
                sideTime = Random.Range(0.5f, 1.5f);
                sideWay = Random.Range(-1, 2);
            }
            var to = Flat(enemy.At - now.at);
            var ahead = to.normalized;
            var go = Vector3.Cross(ahead, Vector3.up) * (sideWay * 2f);
            var likes = stats.kind == "Shotgun" || stats.kind == "SMG" ? 7f : 16f;
            if (to.magnitude > likes * 1.4f)
                go += ahead * 2f;
            else if (to.magnitude < likes * 0.35f)
                go -= ahead * 2f;
            if (go.magnitude > 0.5f)
                WalkTo(now.at + go, Walk * 0.8f, dt);
        }

        protected virtual void Roam(float dt)
        {
            if (lost >= Forgets)
            {
                Idle(dt);
                return;
            }
            if (Flat(lastSeen - now.at).magnitude > 1.5f)
            {
                WalkTo(lastSeen, Run, dt);
                if (now.speed <= 0f)
                    lost = Forgets;             // no way to get there
                return;
            }
            lost = Forgets;                     // not here any more
            now.yaw += Random.Range(-115f, 115f);
        }

        // ================================================================= shooting
        static float Bell(float wide) => wide * Mathf.Sqrt(-2f * Mathf.Log(Mathf.Max(Random.value, 1e-6f))) * Mathf.Cos(Random.value * Calc.Tau);

        protected virtual void TryShot()
        {
            var good = HowGood;
            if (watched < good.react || cooldown > 0f || !body.ReadyToShoot ||
                Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y, now.yaw)) > 14f || !CarGlass.Sees(Sees, enemy.Aim))
                return;
            if (burst <= 0)
                burst = stats.auto ? Random.Range(4, 9) : Random.Range(1, 4);
            burst--;
            cooldown = 60f / stats.rpm * Random.Range(1f, 1.15f) + (stats.auto ? 0f : 0.12f);
            if (burst <= 0)
                cooldown += good.rest * Random.Range(0.6f, 1.4f);
            mag--;

            // somebody in a car: only their head and shoulders show above the door, so that's what it aims at
            var chest = enemy.Chest;
            var mark = enemy.Aim;
            var rides = enemy.Ride;
            var from = Sees;
            var far = Vector3.Distance(from, mark);
            var aim = (mark - from).normalized;
            var miss = good.miss * Mathf.Lerp(1f, good.steady, (watched - good.react) / Settle);
            miss *= 1f + 0.6f * Mathf.Clamp01(enemy.Speed / 7f);        // running targets are harder to hit
            var off = new Vector2(Bell(miss), Bell(miss));
            var side = Vector3.Cross(aim, Vector3.up).normalized;
            var damage = 0f;
            var anyHead = false;
            var limb = Limb.None;
            Vector3 end = mark, where = mark;
            for (var i = 0; i < stats.pellets; i++)
            {
                var a = Random.value * Calc.Tau;
                var o = (off + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (Mathf.Sqrt(Random.value) * stats.aimSpread)) * far;       // metres off at their distance
                var lands = mark + side * o.x + Vector3.up * o.y;
                o.y += mark.y - chest.y;                                // from here on measured from the chest
                var tall = rides ? 1.25f : chest.y - enemy.At.y;        // crouched people are smaller targets
                var head = Mathf.Abs(o.x) < 0.11f && o.y > tall * 0.26f && o.y < tall * 0.45f;
                if (!head && (Mathf.Abs(o.x) >= HalfWide || o.y <= -tall * 0.9f || o.y > tall * 0.26f))
                {
                    if (i == 0)
                        end = Behind(from, (lands - from).normalized);
                    continue;
                }
                // on its way to them: a car's windows let it through and break, its metal stops it
                var stopped = CarGlass.Flight(from, lands, true);
                if (i == 0)
                    end = stopped.metal ? stopped.point : lands;
                if (stopped.metal)
                {
                    Fx.Impact(stopped.point, stopped.normal, stopped.on, true);
                    continue;
                }
                if (damage <= 0f)
                    where = lands;
                damage += stats.damage * Ballistics.Left(stats, far) * (head ? stats.head : 1f);
                anyHead |= head;
                var right = enemy.you ? enemy.you.transform.right : enemy.body ? enemy.body.transform.right : side;
                var part = Limbs.At(side * o.x + Vector3.up * o.y, tall, right, head);
                limb = part == Limb.None ? limb : part;
            }
            game.BotShot(this, end);
            if (damage > 0f)
                game.BotHit(this, enemy, damage, anyHead, where, aim, limb);
        }

        /// <summary>Where a bullet that missed ends up.</summary>
        static Vector3 Behind(Vector3 from, Vector3 dir)
        {
            var hit = CarGlass.Flight(from, from + dir * 120f, true);
            if (hit.hit)
                Fx.Impact(hit.point, hit.normal, hit.on, hit.metal);
            return hit.point;
        }
    }
}
