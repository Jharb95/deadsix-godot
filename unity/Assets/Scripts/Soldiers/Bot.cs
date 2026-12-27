using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

namespace DeadSix
{
    /// <summary>
    /// A soldier the computer controls: finding the way, and keeping the gun loaded. What it wants is up to the kind of bot,
    /// see PvpBot. Runs on the host; everybody else just sees a Soldier.
    /// </summary>
    public class Bot : Soldier
    {
        public const float Walk = 4.2f, Run = 6.6f;     // metres a second

        protected int mag;                              // rounds left in the gun
        protected float cooldown;                       // until the next shot
        protected float loading = -1f;                  // 0..1, or the shotgun's steps (see ShellReload), or -1
        protected Weapon stats;
        protected bool facing;                          // it's looking at something, so walking doesn't turn it

        protected float pathEvery = 0.3f;               // seconds between two looks for the way; more on big maps
        float newPath;
        NavMeshPath path;
        readonly Vector3[] corners = new Vector3[64];
        int count, next;

        public void Give(string id)
        {
            Arm(id);
            stats = WeaponData.Get(id);
            mag = stats.mag;
            loading = -1f;
        }

        public override void Place(Vector3 at, float yaw)
        {
            base.Place(at, yaw);
            count = 0;
            newPath = 0f;
        }

        // ================================================================= moving
        protected static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);

        /// <summary>Forget the way you were going.</summary>
        protected void NewWay() => newPath = 0f;

        /// <summary>One frame of walking towards a place. now.speed stays 0 if there's no way, or it's there.</summary>
        protected void WalkTo(Vector3 goal, float speed, float dt)
        {
            newPath -= dt;
            if (newPath <= 0f)
            {
                newPath = pathEvery * Random.Range(0.8f, 1.2f);         // so they don't all think in the same frame
                count = next = 0;
                if (NavMesh.SamplePosition(now.at, out var from, 2f, NavMesh.AllAreas) && NavMesh.SamplePosition(goal, out var to, 4f, NavMesh.AllAreas) &&
                    NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, path ??= new NavMeshPath()))
                    count = path.GetCornersNonAlloc(corners);
            }
            while (next < count && (Flat(corners[next] - now.at).magnitude < 0.15f || Skips(next)))
                next++;
            if (next >= count)
                return;
            speed *= Tuning.Of("player_speed");
            var way = Flat(corners[next] - now.at);
            now.at += Vector3.ClampMagnitude(way, speed * dt);
            now.at.y = Ground(corners[next].y);
            now.speed = speed;
            if (!facing)
                now.yaw = YawTo(way);
        }

        // ================================================================= people in the way
        const float Room = 0.95f;                       // metres it stays away from people: closer, and you'd look inside its head
        const float Solid = 0.6f;                       // metres: that near, you can't walk on into one with its back to a wall
        const float Slip = 9f;                          // metres a second, to get out from between you and a wall
        const float Patience = 4f, Squeezes = 1.5f;     // seconds: somebody in a doorway for that long, and it goes through them after all
        float contact = 99f, stuck, squeezing;          // since somebody was in the way, how long they have been, and until it stops squeezing
        float side = 1f;
        Vector3 wasAt;

        protected override bool Person => false;

        /// <summary>Somebody stands on this corner of its way: go for the next one, if there's nothing in between.</summary>
        bool Skips(int corner) => contact < 0.3f && corner + 1 < count && Flat(corners[corner] - now.at).magnitude < Room * 2f &&
            Clear(now.at + Vector3.up * 0.5f, corners[corner + 1] + Vector3.up * 0.5f);

        protected override void KeepOff(float dt)
        {
            if (Person)
                return;
            contact += dt;
            squeezing -= dt;
            if (squeezing <= 0f)
            {
                if (Player.Here && Player.Here.alive)
                    KeepOff(Player.Here.transform.position, dt);
                foreach (var p in people)
                    if (p && p.Alive && !p.silent)
                        KeepOff(p.transform.position, dt);
            }
            if (contact > 0.5f)
                stuck = 0f;
            else if (stuck > Patience)
                (stuck, squeezing) = (0f, Squeezes);
            wasAt = now.at;
        }

        /// <summary>Goes around them in a circle, or steps aside if they walk into it.</summary>
        void KeepOff(Vector3 who, float dt)
        {
            var off = Flat(now.at - who);
            if (off.magnitude >= Room || Mathf.Abs(now.at.y - who.y) > 1.6f)
                return;
            var way = Flat(now.at - wasAt);
            var walks = now.speed > 0f && way.magnitude < 1f;
            if (contact > 0.5f)                         // the shorter way round
                side = way.x * off.z - way.z * off.x > 0f ? -1f : 1f;
            contact = 0f;
            off = off.magnitude > 0.01f ? off.normalized : transform.right;
            var round = off;
            if (walks)
            {
                stuck += dt;
                if (Vector3.Dot(way, off) < 0f)
                    round = Turned(off, side * now.speed * dt / Room * Mathf.Rad2Deg);
            }
            if (Fits(who, round))
                StepTo(who, round, Room, dt);
            else
                SlipPast(who, walks, dt);
        }

        /// <summary>A wall is behind it: along the wall, to the nearest side where there's room. Stays where it is in a corner without one.</summary>
        void SlipPast(Vector3 who, bool walks, float dt)
        {
            if (walks)
                now.at = wasAt;
            var off = Flat(now.at - who);
            var far = Mathf.Clamp(off.magnitude, 0.3f, Room);
            off = off.magnitude > 0.01f ? off.normalized : transform.right;
            var most = Slip * dt / far * Mathf.Rad2Deg;
            var (one, other) = (true, true);                // is that way round still free?
            for (var turn = 0f; turn <= 150f && (one || other); turn += 15f)
                for (var k = 0; k < 2; k++)
                {
                    var way = k == 0 ? side : -side;
                    if (!(k == 0 ? one : other))
                        continue;
                    var there = Turned(off, way * turn);
                    if (turn > 0f && !Clear(Beside(who, Turned(off, way * (turn - 15f)), far) + Vector3.up * 0.5f, Beside(who, there, far * 1.05f) + Vector3.up * 0.5f))
                    {
                        if (k == 0) one = false;
                        else other = false;
                        continue;
                    }
                    if (!Fits(who, there))
                        continue;
                    if (turn > 0f)
                        side = way;                         // and on that way, or it would go back and forth
                    if (turn <= most)
                        StepTo(who, there, Room, dt);
                    else
                        StepTo(who, Turned(off, way * most), far, dt);
                    return;
                }
        }

        static Vector3 Turned(Vector3 way, float angle) => Quaternion.Euler(0, angle, 0) * way;

        Vector3 Beside(Vector3 who, Vector3 off, float far) => new Vector3(who.x, now.at.y, who.z) + off * far;

        /// <summary>Is there room for it on that side of them, without a wall in between?</summary>
        bool Fits(Vector3 who, Vector3 off)
        {
            var up = Vector3.up * 0.5f;
            var to = Beside(who, off, Room);
            return Clear(now.at + up, to + up) && Clear(to + up, to + off * 0.25f + up);
        }

        void StepTo(Vector3 who, Vector3 off, float far, float dt)
        {
            var to = Beside(who, off, far);
            to.y = Ground(to.y);
            if (now.speed <= 0f)
                now.speed = Mathf.Min(Walk, Flat(to - now.at).magnitude / dt);      // so its feet move
            now.at = to;
        }

        /// <summary>Your speed, without the part that would take you into a bot that can't get out of your way.</summary>
        public static Vector3 Blocks(Vector3 you, Vector3 velocity, float dt)
        {
            foreach (var b in bots)
            {
                if (!b.InTheWay(you, you + velocity * dt))
                    continue;
                var to = Flat(b.Feet - you).normalized;
                velocity -= to * Mathf.Max(0f, Vector3.Dot(velocity, to));
            }
            return velocity;
        }

        /// <summary>Did that step take you into one after all? A wall can push you to the side.</summary>
        public static bool Into(Vector3 from, Vector3 to)
        {
            foreach (var b in bots)
                if (b.InTheWay(from, to))
                    return true;
            return false;
        }

        bool InTheWay(Vector3 from, Vector3 to)
        {
            if (!Alive || Crawls || Sits || squeezing > 0f || Mathf.Abs(Feet.y - from.y) > 1.6f)
                return false;
            var far = Flat(Feet - to).magnitude;
            return far < Solid && far < Flat(Feet - from).magnitude - 0.0001f;
        }

        static readonly HashSet<Bot> bots = new HashSet<Bot>();
        void OnEnable() => bots.Add(this);
        void OnDisable() => bots.Remove(this);

        float Ground(float likely)
        {
            var top = new Vector3(now.at.x, Mathf.Max(now.at.y, likely) + 0.8f, now.at.z);
            return Physics.Raycast(top, Vector3.down, out var hit, 3f, 1 << Layers.World) ? hit.point.y : likely;
        }

        protected static float YawTo(Vector3 way) => Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;

        /// <summary>Where it looks and shoots from.</summary>
        protected Vector3 Sees => now.at + Vector3.up * 1.5f;

        public static bool Clear(Vector3 a, Vector3 b) => !Physics.Linecast(a, b, 1 << Layers.World);

        // ================================================================= the gun
        /// <summary>Keeps the gun loaded. True while that keeps its hands busy.</summary>
        protected bool Load(float dt)
        {
            cooldown -= dt;
            if (loading >= 0f)
            {
                var before = loading;
                if (stats.LoadsShells)
                {
                    loading = ShellReload.Advance(before, dt, stats.mag - mag, false);
                    if (ShellReload.WentIn(before, loading))
                    {
                        mag++;
                        Sfx.PlayAt($"{stats.id}_shell{mag % 2 + 1}", Sees, -8f);
                    }
                    return true;
                }
                loading += dt / stats.reload;
                if (loading >= 1f)
                {
                    loading = -1f;
                    mag = stats.mag;
                    Sfx.PlayAt(stats.id + "_in", Sees, -8f);
                }
                return true;
            }
            if (mag > 0)
                return false;
            if (!stats.LoadsShells || cooldown <= 0f)               // the shotgun's last shot has to be pumped out first
                StartLoading();
            return true;
        }

        protected void StartLoading()
        {
            loading = !stats.LoadsShells ? 0f : mag <= 0 ? ShellReload.Open : ShellReload.Reach;
            if (!stats.LoadsShells)
                Sfx.PlayAt(stats.id + "_out", Sees, -8f);
        }

        /// <summary>Sets what the others see it doing: loading its gun, or `otherwise`.</summary>
        protected void Show(Doing otherwise)
        {
            now.progress = loading;
            now.doing = loading >= 0f ? Doing.Reload : otherwise;
            if (mag <= 0)
                now.doing |= Doing.Empty;
        }
    }
}
