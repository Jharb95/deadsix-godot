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
            while (next < count && Flat(corners[next] - now.at).magnitude < 0.15f)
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
