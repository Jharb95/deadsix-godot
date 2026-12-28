using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace DeadSix
{
    /// <summary>
    /// A computer player in a raid. Fighting comes from PvpBot. What it does the rest of the time:
    ///   squads  search containers together, then head for an exit. If a person is in the squad, they follow them
    ///   cops    walk around the city, go where an alarm rings, and only bother wanted people: first "hands up", and shots only
    ///           for somebody who shoots or won't listen
    /// </summary>
    public class RaidBot : PvpBot
    {
        public const float OrderTime = 4.5f;        // seconds you get to put your hands up
        public const float CuffTime = 3f;
        public const float GivesUpFor = 16f;
        const float SurrenderRange = 30f;           // metres: somebody who gives up calls out to the cops around them
        const float OrderRange = 22f, CuffRange = 1.6f;     // metres
        const float CarOrderRange = 45f;            // somebody in a car is told to stop from further away: they're gone in a moment
        const float Late = 150f;                    // this many seconds before the end they go for an exit
        const float Avoids = 11f;                   // metres: other computer players and cops
        const float Hunts = 32f;                    // and people
        const float Keep = 3.5f;                    // metres between squadmates on the move
        const float CrawlSpeed = 0.9f;                 // metres a second on hands and knees
        const float HelpRange = 1.5f;
        const float ForgetsAfter = 5f;              // seconds, the same as PvpBot

        public float givingUp;                      // hands up for this many more seconds
        public int searched;

        public RaidGame raid;
        int quota;
        LootBox box;
        float searching;
        ExitZone wayOut;
        public ExitZone climbs;                     // its squad goes up this helicopter's rope
        float waiting, rest, cuffing, curious, fleeing;
        Vector3? alarm, beat;                       // cops: where one rings, and where they walk to
        readonly Dictionary<int, float> orders = new Dictionary<int, float>();      // cops: who, and seconds they still have. Below 0: may be shot
        bool following;

        bool Cop => me.team == RaidGame.Cops;
        Raider Self => (Raider)me;

        void Start()
        {
            pathEvery = Random.Range(0.8f, 1.2f);   // the city is big, and finding the way through it takes a while
            quota = Random.Range(6, 13);
        }

        protected override void Think(float dt)
        {
            if (rope != null)
                return;                             // it hangs on the helicopter's rope, see Soldier
            if (RaidGame.Downed(me) && raid.running)
            {
                Crawl(dt);
                return;
            }
            if (raid.frozen)
            {
                now.speed = 0f;
                return;
            }
            curious -= dt;
            now.crouch = Mathf.MoveTowards(now.crouch, 0f, dt * 4f);
            if (givingUp > 0f && raid.running)
            {
                givingUp -= dt;
                now.speed = now.pitch = 0f;
                now.doing = Doing.HandsUp;
                now.progress = -1f;
                return;
            }
            base.Think(dt);
        }

        // ================================================================= on the ground
        float downFor, helping;

        public void GoDown()
        {
            downFor = givingUp = helping = fleeing = 0f;
            loading = -1f;
            box = null;
            goal = raid.AwayFrom(enemy != null && enemy.Here ? enemy.At : now.at, now.at);
            NewWay();
        }

        /// <summary>Towards somebody who can help, or away from whoever did this. Next to a cop it stays where it is.</summary>
        void Crawl(float dt)
        {
            downFor += dt;
            (now.speed, now.pitch, now.crouch) = (0f, 0f, 1f);
            now.doing = Doing.Crawl;
            now.progress = -1f;
            facing = false;
            if (downFor < RaidGame.DownFor || raid.frozen || raid.CopNear(now.at, 4f))
                return;
            var mate = raid.Mate(me, false);
            if (mate == null)
                WalkTo(goal, CrawlSpeed, dt);
            else if (Flat(mate.At - now.at).magnitude > 1.8f)
                WalkTo(mate.At, CrawlSpeed, dt);
        }

        /// <summary>Somebody of the squad is on the ground: go there and help them up.</summary>
        bool Helps(float dt)
        {
            var who = raid.Mate(me, true);
            if (who == null)
            {
                helping = 0f;
                return false;
            }
            var to = Flat(who.At - now.at);
            if (to.magnitude > HelpRange)
            {
                helping = 0f;
                WalkTo(who.At, Run, dt);
                return true;
            }
            now.yaw = YawTo(to);
            now.crouch = Mathf.MoveTowards(now.crouch, 1f, dt * 8f);
            helping += dt;
            if (helping < RaidGame.HelpTime)
                return true;
            helping = 0f;
            raid.BotHelps(Self, who);
            return true;
        }

        public override void HurtBy(Fighter who)
        {
            givingUp = 0f;                          // shot anyway
            if (who == null)
                return;
            if (Cop)
                orders[who.id] = -1f;
            else
                raid.Quarrel(me.team, who.team);
            base.HurtBy(who);
        }

        /// <summary>Something loud over there.</summary>
        public void Hears(Vector3 at)
        {
            if (sees || lost < ForgetsAfter || curious > 0f || givingUp > 0f || Crawls)
                return;
            curious = Random.Range(5f, 12f);
            if (Cop)
                alarm = at;
            else if (Random.value < 0.3f && raid.LeaderOf(me.team) is Raider lead && lead.bot)
            {
                lastSeen = at;
                lost = 0f;
            }
        }

        /// <summary>Cops: another one sees a wanted driver over there. Whoever isn't busy runs that way.</summary>
        public void Chase(Vector3 at)
        {
            if (sees || givingUp > 0f || Crawls)
                return;
            alarm = at;
            (waiting, lost) = (0f, ForgetsAfter);
        }

        public void CalledTo(Vector3 at) => alarm = at + new Vector3(Random.Range(-4f, 4f), 0, Random.Range(-4f, 4f));

        // ================================================================= in a fight
        /// <summary>
        /// Robbers came for the loot. They leave others alone unless they run into each other or somebody starts it, or the whole
        /// city would be dead after a minute.
        /// </summary>
        protected override float PicksFights(Fighter who)
        {
            if (Cop || who == enemy || raid.Quarrels(me.team, who.team))
                return base.PicksFights(who);
            if (who.team == RaidGame.Cops)
                return 0f;                          // nobody starts with the police
            return who.bot ? Avoids : Hunts;
        }

        /// <summary>A cop told it to stop, and it won't give up: make a run for it, or shoot.</summary>
        public void WontStop(Vector3 cop)
        {
            if (Random.value < 0.75f)
            {
                fleeing = Random.Range(6f, 11f);
                goal = raid.AwayFrom(cop, now.at);
                NewWay();
                box = null;
            }
            else
                raid.Quarrel(me.team, RaidGame.Cops);
        }

        /// <summary>Cops: a robber who gave up or lies on the ground doesn't have to be in front of them.</summary>
        protected override bool Notices(Fighter e, float far) => base.Notices(e, far) || Cop && far < SurrenderRange && raid.CanBeTaken(e);

        float TimeLeft(Fighter who) => orders.TryGetValue(who.id, out var left) ? left : OrderTime;

        /// <summary>Cops: has this one been told to stop, and didn't they?</summary>
        protected override bool MayShoot(Fighter who)
        {
            if (!Cop)
                return true;
            if (raid.CanBeTaken(who))
                return false;
            var rides = who.Ride;
            if (rides)
                raid.Radio(who);                    // the whole police hears where a wanted driver is
            if (Time.time - who.lastShot < 1.6f || raid.Quarrels(RaidGame.Cops, who.team))
                orders[who.id] = -1f;
            var left = TimeLeft(who);
            if (left < 0f)
                return true;
            // once somebody driving has been told to stop, driving off is not listening
            if (Vector3.Distance(now.at, who.At) > (rides ? CarOrderRange : OrderRange) && !(rides && left < OrderTime))
                return false;
            if (left == OrderTime)
                raid.Order(Self, (Raider)who);
            orders[who.id] = left - Time.deltaTime;
            return false;
        }

        protected override void Dodge(float dt)
        {
            box = null;
            if (!Cop)
            {
                base.Dodge(dt);
                return;
            }
            var far = Flat(enemy.At - now.at).magnitude;
            if (raid.CanBeTaken(enemy))
            {
                if (far > CuffRange)
                {
                    cuffing = 0f;
                    WalkTo(enemy.At, Walk, dt);
                    return;
                }
                cuffing += dt;
                if (cuffing < CuffTime)
                    return;
                cuffing = 0f;
                raid.Arrest(Self, (Raider)enemy);
                return;
            }
            cuffing = 0f;
            if (TimeLeft(enemy) < 0f)
                base.Dodge(dt);
            else if (far > 9f)
                WalkTo(enemy.At, far > OrderRange ? Run : Walk, dt);
        }

        // ================================================================= the rest of the time
        protected override void Roam(float dt)
        {
            if (lost < ForgetsAfter)
                box = null;
            base.Roam(dt);
        }

        protected override void Idle(float dt)
        {
            if (Cop)
            {
                Patrol(dt);
                return;
            }
            if (climbs && Climbs(dt) || Helps(dt))
                return;
            if (fleeing > 0f)
            {
                fleeing -= dt;
                WalkTo(goal, Run, dt);
                return;
            }
            var lead = raid.LeaderOf(me.team);
            if (lead != null && lead != me)
                StayWith(lead, dt);
            else
                Rob(dt);
        }

        /// <summary>Each squadmate has a place of its own around the leader.</summary>
        void StayWith(Raider lead, float dt)
        {
            var spot = lead.At + Quaternion.Euler(0, 34f + 120f * (Mathf.Abs(me.id) % RaidGame.Squad), 0) * Vector3.forward * 2.4f;
            var gap = Flat(lead.At - now.at).magnitude;
            if (gap > Keep + 1f)
                following = true;
            else if (gap < Keep - 0.6f || Flat(spot - now.at).magnitude < 0.7f)
                following = false;
            if (following)
                WalkTo(spot, gap > 7f ? Run : Walk, dt);
            else if (gap < 1f)
                WalkTo(spot, Walk * 0.6f, dt);      // don't stand in each other's way
            else
                LookAbout(dt, 1.5f, 4f);
        }

        void LookAbout(float dt, float least, float most)
        {
            rest -= dt;
            if (rest > 0f)
                return;
            rest = Random.Range(least, most);
            now.yaw += Random.Range(-85f, 85f);
        }

        /// <summary>To the rope, and up. False if it's gone.</summary>
        bool Climbs(float dt)
        {
            if (!climbs.Called || !climbs.heli.Ready)
            {
                climbs = null;
                return false;
            }
            var to = climbs.RopeSpot;
            if (Flat(to - now.at).magnitude > 1f)
                WalkTo(to, Run, dt);
            else
            {
                now.yaw = YawTo(Flat(to - now.at) + transform.forward * 0.05f);
                raid.HoldRope(climbs, Self);
            }
            return true;
        }

        void Rob(float dt)
        {
            if (!wayOut && (searched >= quota || raid.timeLeft < Late))
                wayOut = raid.NearestExit(now.at);
            if (wayOut)
            {
                if (Flat(wayOut.transform.position - now.at).magnitude > 2f)
                {
                    WalkTo(wayOut.transform.position, Run, dt);
                    waiting = 0f;
                    return;
                }
                waiting += dt;
                LookAbout(dt, 1.5f, 4f);
                if (!wayOut.Called && waiting > 1f)
                    raid.CallHeli(wayOut);
                else if (wayOut.Called && wayOut.heli.Ready)
                    raid.SquadClimbs(me.team, wayOut);
                return;
            }
            if (!box)
            {
                box = raid.NextBox(me.team, now.at);
                searching = 0f;
                NewWay();
                if (!box)
                {
                    searched = quota;
                    return;
                }
            }
            if (Flat(box.Front - now.at).magnitude > 0.9f)
            {
                WalkTo(box.Front, Run, dt);
                if (now.speed <= 0f)
                    box = null;                     // no way to get there; NextBox doesn't give it twice
                return;
            }
            now.yaw = YawTo(box.transform.position - now.at);
            now.crouch = Mathf.MoveTowards(now.crouch, 1f, dt * 8f);
            searching += dt;
            if (searching < 4f)
                return;
            searched++;
            raid.BotSearched(Self, box);
            box = null;
        }

        void Patrol(float dt)
        {
            if (alarm is Vector3 at)
            {
                if (Flat(at - now.at).magnitude > 3f)
                {
                    WalkTo(at, Run, dt);
                    if (now.speed > 0f)
                        return;
                }
                alarm = null;
                rest = 1.7f;
                waiting = 6f;
            }
            if (waiting > 0f)
            {
                waiting -= dt;
                LookAbout(dt, 1.2f, 2f);
                return;
            }
            if (!(beat is Vector3 there) || Flat(there - now.at).magnitude < 1.5f)
            {
                beat = raid.Beat(now.at);
                waiting = Random.Range(1f, 4f);
                NewWay();
                return;
            }
            WalkTo(there, Walk * 0.6f, dt);
            if (now.speed <= 0f)
                beat = null;
        }
    }
}
