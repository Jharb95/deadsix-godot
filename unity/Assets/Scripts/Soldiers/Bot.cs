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
            if (walks)
            {
                stuck += dt;
                if (Vector3.Dot(way, off) < 0f)
                    off = Quaternion.Euler(0, side * now.speed * dt / Room * Mathf.Rad2Deg, 0) * off;
            }
            var to = new Vector3(who.x, now.at.y, who.z) + off * Room;
            var up = Vector3.up * 0.5f;
            if (!Clear(now.at + up, to + off * 0.25f + up))
            {
                side = -side;                           // a wall there: wait, and try the other side
                if (walks)
                    now.at = wasAt;
                return;
            }
            to.y = Ground(to.y);
            if (now.speed <= 0f)
                now.speed = Mathf.Min(Walk, Flat(to - now.at).magnitude / dt);      // so its feet move
            now.at = to;
        }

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
