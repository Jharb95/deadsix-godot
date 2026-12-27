using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

namespace DeadSix
{
    /// <summary>
    /// What the debug menu puts in the city: cars, and extra cops and robbers. The extra people come after the normal ones in
    /// the list of fighters. They act like all the others, but don't come back when they're gone. Robbers you spawn together
    /// are a squad of their own.
    /// </summary>
    public partial class RaidGame
    {
        const int Gangs = 12, MostExtra = 40;       // squads of spawned robbers, and spawned people at the same time
        const int AllTeams = Squads + 1 + Gangs;    // the squads, the police, then the gangs
        const float Beside = 0.9f;                  // metres between people who are spawned together
        const float Level = 0.08f;                   // metres: a car isn't put half on a sidewalk

        readonly List<int> extras = new List<int>();        // the team of each fighter after the normal ones
        readonly List<Car> spawned = new List<Car>();
        int spawnMany = 3;

        bool Extra(Fighter f) => fighters.IndexOf(f) >= Slots;

        void ListenForSpawns()
        {
            Net.FromHost("car", (by, m) => AddCar(m));
            Net.FromHost("no cars", (by, m) => NoCars());
        }

        void SpawnButtons()
        {
            debug.Section("Spawn in front of you");
            debug.Row(CarKind.All.Select(k => (k.name, (Action)(() => SpawnCar(k)))).ToArray());
            debug.Slide("How many people", 1, 8, () => spawnMany, to => spawnMany = Mathf.RoundToInt(to), to => to.ToString("0"));
            debug.Row(("Cops", () => SpawnPeople(Cops, false)), ("Robbers", () => SpawnPeople(FreeGang(), false)), ("Wanted robbers", () => SpawnPeople(FreeGang(), true)));
            debug.Row(("Remove these cars", () => Tell(new Msg("no cars"))), ("Remove these people", RemoveExtras));
        }

        // ================================================================= people (host)
        /// <summary>A gang nobody is left of, or else the one with the fewest people.</summary>
        int FreeGang() => Enumerable.Range(Cops + 1, Gangs).OrderBy(t => Crew(t).Count(f => f.alive)).First();

        void SpawnPeople(int team, bool wanted)
        {
            var spots = SpotsAhead(spawnMany);
            if (spots.Count == 0)
            {
                hud.Say("No room for anybody here");
                return;
            }
            if (team != Cops && !Crew(team).Any(f => f.alive))
                ForgetSquad(team);
            var fresh = new List<int>();
            foreach (var _ in spots)
            {
                var slot = Enumerable.Range(Slots, extras.Count).Where(i => !fighters[i].alive && !fresh.Contains(i)).DefaultIfEmpty(-1).First();
                if (slot < 0 && extras.Count >= MostExtra)
                    break;
                if (slot < 0)
                {
                    slot = fighters.Count;
                    extras.Add(team);
                    fighters.Add(new Raider());
                }
                extras[slot - Slots] = team;
                PutBot(slot);
                fighters[slot].flags = Raider.Away;
                fresh.Add(slot);
            }
            if (fresh.Count < spawnMany)
                hud.Say(fresh.Count < spots.Count ? $"No more than {MostExtra} at the same time" : $"There was only room for {fresh.Count}");
            if (fresh.Count == 0)
                return;
            SendRoster();
            for (var i = 0; i < fresh.Count; i++)
            {
                var f = R(fighters[fresh[i]]);
                PutAt(f, spots[i], player.move.yaw + 180f);
                if (wanted)
                    MakeWanted(f, "");
            }
        }

        /// <summary>Places to stand in front of you, that you can see from where you are, the middle first.</summary>
        List<Vector3> SpotsAhead(int many)
        {
            var found = new List<Vector3>();
            var turn = Quaternion.Euler(0, player.move.yaw, 0);
            var from = player.transform.position;
            foreach (var far in new[] { 6f, 7.5f, 9f, 4.5f, 3f })
                foreach (var side in new[] { 0f, 1.5f, -1.5f, 3f, -3f })
                {
                    if (found.Count >= many)
                        return found;
                    if (!NavMesh.SamplePosition(from + turn * new Vector3(side, 0, far), out var hit, 1.2f, NavMesh.AllAreas))
                        continue;
                    var at = hit.position;
                    if (Bot.Clear(from + Vector3.up * 1.4f, at + Vector3.up * 1.2f) && Vector3.Distance(from, at) > 2f && found.All(p => Vector3.Distance(p, at) > Beside) &&
                        !fighters.Exists(f => f.alive && f.Here && Vector3.Distance(f.At, at) < Beside))
                        found.Add(at);
                }
            return found;
        }

        void RemoveExtras()
        {
            foreach (var f in fighters.Skip(Slots))
                TakeOut(f);
            SendRoster();
        }

        // ================================================================= cars
        /// <summary>Across your way, with the driver's door towards you, or else pointing away from you.</summary>
        void SpawnCar(CarKind kind)
        {
            foreach (var side in new[] { -90f, 0f })
                foreach (var far in new[] { 5f, 6.5f, 8f, 10f, 12f })
                {
                    var yaw = player.move.yaw + side;
                    if (!RoomForCar(kind, player.transform.position + Quaternion.Euler(0, player.move.yaw, 0) * Vector3.forward * far, yaw, out var at))
                        continue;
                    Tell(PutCar(new Msg("car"), kind, at, yaw));
                    return;
                }
            hud.Say("No room for a car here. Look along a street");
        }

        bool RoomForCar(CarKind kind, Vector3 near, float yaw, out Vector3 at)
        {
            at = near;
            var turn = Quaternion.Euler(0, yaw, 0);
            var half = kind.size / 2f;
            float low = float.MaxValue, high = float.MinValue;
            foreach (var corner in new[] { Vector3.zero, new Vector3(-half.x, 0, -half.z), new Vector3(half.x, 0, -half.z), new Vector3(-half.x, 0, half.z), new Vector3(half.x, 0, half.z) })
            {
                if (!Physics.Raycast(near + turn * corner + Vector3.up * 1.5f, Vector3.down, out var ground, 4f, 1 << Layers.World))
                    return false;
                (low, high) = (Mathf.Min(low, ground.point.y), Mathf.Max(high, ground.point.y));
            }
            if (high - low > Level)
                return false;
            at.y = high;
            var middle = at + Vector3.up * (half.x + 0.3f);
            var end = turn * Vector3.forward * (half.z - 0.4f);
            return Bot.Clear(player.transform.position + Vector3.up * 1.4f, middle) && !Physics.CheckCapsule(middle - end, middle + end, half.x + 0.1f, 1 << Layers.World | 1 << Layers.Body);
        }

        static Msg PutCar(Msg m, CarKind kind, Vector3 at, float yaw) => m.Put(kind.id).Put(at).Put(yaw);

        /// <summary>For somebody who comes in later.</summary>
        void PutCars(Msg m)
        {
            m.Put((byte)spawned.Count);
            foreach (var c in spawned)
                PutCar(m, c.kind, c.transform.position, c.transform.eulerAngles.y);
        }

        void ReadCars(Msg m)
        {
            NoCars();
            for (var left = (int)m.Byte(); left > 0; left--)
                AddCar(m);
        }

        void AddCar(Msg m)
        {
            var kind = CarKind.Get(m.Text());
            var (at, yaw) = (m.Vector(), m.Float());
            if (kind == null)
                return;
            var car = Car.Make(kind, at, yaw, null, true);
            var hole = car.gameObject.AddComponent<NavMeshObstacle>();      // computer players walk around it
            hole.center = Vector3.up * kind.size.y / 2f;
            hole.size = kind.size;
            hole.carving = true;
            spawned.Add(car);
        }

        void NoCars()
        {
            foreach (var c in spawned)
                if (c)
                    Destroy(c.gameObject);
            spawned.Clear();
        }
    }
}
