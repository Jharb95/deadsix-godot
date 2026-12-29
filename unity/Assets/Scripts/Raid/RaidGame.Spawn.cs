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
        readonly List<JumpRamp> ramps = new List<JumpRamp>();
        int spawnMany = 3;

        bool Extra(Fighter f) => fighters.IndexOf(f) >= Slots;

        void ListenForSpawns()
        {
            Net.FromHost("car", (by, m) => AddCar(m));
            Net.FromHost("ramp", (by, m) => AddRamp(m));
            Net.FromHost("no cars", (by, m) => NoCars(false));
        }

        void SpawnButtons()
        {
            debug.Section("Spawn in front of you");
            if (!Net.Online) debug.Row(("Redline E30", () => SpawnCar(CarKind.Redline)));
            if (Net.PrivateRaid && Net.IsHost)
            {
                var cars = new List<(string, Action)>
                {
                    ("E30 Classic", () => SpawnCar(CarKind.Redline)),
                    ("E30 Stage 2", () => SpawnCar(CarKind.Redline, Redline.PowerSpec.Stage2))
                };
                if (Net.CanUseClub) cars.Add(("E30 Club", () => SpawnCar(CarKind.Redline, Redline.PowerSpec.Club)));
                debug.Row(cars.ToArray());
            }
            debug.Row(CarKind.All.Select(k => (k.name, (Action)(() => SpawnCar(k)))).ToArray());
            debug.Row(("Jump ramp", SpawnRamp), ("Remove these cars and ramps", () => Tell(new Msg("no cars"))));
            debug.Slide("How many people", 1, 8, () => spawnMany, to => spawnMany = Mathf.RoundToInt(to), to => to.ToString("0"));
            debug.Row(("Cops", () => SpawnPeople(Cops, false)), ("Robbers", () => SpawnPeople(FreeGang(), false)), ("Wanted robbers", () => SpawnPeople(FreeGang(), true)));
            debug.Row(("Remove these people", RemoveExtras));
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
        void SpawnCar(CarKind kind, Redline.PowerSpec spec = Redline.PowerSpec.Classic)
        {
            if (Net.PrivateRaid && (!Net.IsHost || spec == Redline.PowerSpec.Club && !Net.CanUseClub)) return;
            if (kind == CarKind.Redline && !Net.PrivateRaid && (Net.Online || spawned.Any(c => c && c.kind == kind))) {
                hud.Say("An E30 is already in this session.");
                return;
            }
            if (kind == CarKind.Redline && Net.PrivateRaid && spawned.Count(c => c && c.kind == kind && Of(c).owner == 0) >= RaidGame.Squad)
            {
                hud.Say("Clear the spawned cars before adding another E30.");
                return;
            }
            foreach (var side in new[] { -90f, 0f })
                foreach (var far in new[] { 5f, 6.5f, 8f, 10f, 12f })
                {
                    var yaw = player.move.yaw + side;
                    if (!RoomFor(kind.size, player.transform.position + Quaternion.Euler(0, player.move.yaw, 0) * Vector3.forward * far, yaw, out var at))
                        continue;
                    if (spawned.Count < MostCars)
                        Tell(PutCar(new Msg("car"), kind, at, new Vector3(0, yaw, 0), 0, spec));
                    return;
                }
            hud.Say("No room for a car here. Look along a street");
        }

        /// <summary>Straight ahead of you, so you can drive up it from where you stand.</summary>
        void SpawnRamp()
        {
            foreach (var side in new[] { 0f, 90f, -90f })           // or else across, along the street you're looking over
                foreach (var far in new[] { 9f, 12f, 16f, 20f, 25f })
                    if (RoomFor(JumpRamp.size, player.transform.position + Quaternion.Euler(0, player.move.yaw, 0) * Vector3.forward * far, player.move.yaw + side, out var at, 0.2f))
                    {
                        Tell(new Msg("ramp").Put(at).Put(player.move.yaw + side));
                        return;
                    }
            hud.Say("No room for a ramp here. Look along a street");
        }

        void AddRamp(Msg m)
        {
            var ramp = JumpRamp.Make(m.Vector(), m.Float());
            Hole(ramp.gameObject, JumpRamp.size);
            ramps.Add(ramp);
        }

        /// <summary>It fits there, and you can see the place from where you are.</summary>
        bool RoomFor(Vector3 size, Vector3 near, float yaw, out Vector3 at, float level = Level) =>
            Fits(size, near, yaw, out at, level) && Bot.Clear(player.transform.position + Vector3.up * 1.4f, at + Vector3.up * (Mathf.Min(size.x / 2f, 1.05f) + 0.3f));

        internal static bool Fits(Vector3 size, Vector3 near, float yaw, out Vector3 at, float level = Level)
        {
            at = near;
            var turn = Quaternion.Euler(0, yaw, 0);
            var half = size / 2f;
            float low = float.MaxValue, high = float.MinValue;
            foreach (var corner in new[] { Vector3.zero, new Vector3(-half.x, 0, -half.z), new Vector3(half.x, 0, -half.z), new Vector3(-half.x, 0, half.z), new Vector3(half.x, 0, half.z) })
            {
                if (!Physics.Raycast(near + turn * corner + Vector3.up * 1.5f, Vector3.down, out var ground, 4f, 1 << Layers.World))
                    return false;
                (low, high) = (Mathf.Min(low, ground.point.y), Mathf.Max(high, ground.point.y));
            }
            if (high - low > level)
                return false;
            at.y = high;
            // round shapes as wide as a car; something wider needs two next to each other
            var round = Mathf.Min(half.x, 1.05f);
            var middle = at + Vector3.up * (round + 0.3f);
            var end = turn * Vector3.forward * (half.z - 0.4f);
            foreach (var side in half.x > round ? new[] { round - half.x, half.x - round } : new[] { 0f })
            {
                var row = middle + turn * Vector3.right * side;
                if (Physics.CheckCapsule(row - end, row + end, round + 0.1f, 1 << Layers.World | 1 << Layers.Body))
                    return false;
            }
            return true;
        }

        static Msg PutCar(Msg m, CarKind kind, Vector3 at, Vector3 turn, int owner, Redline.PowerSpec spec = Redline.PowerSpec.Classic)
        {
            // Private raid IDs are separate from the save catalogue. An owned Falke
            // uses its Redline upgrade but the stock F1 Falke stays available.
            var id = kind.id;
            if (Net.PrivateRaid && owner != 0 && spec == Redline.PowerSpec.Club && !Net.ClubDriver(owner))
                spec = Redline.PowerSpec.Classic;
            if (Net.PrivateRaid && (kind == CarKind.Redline || owner != 0 && id == "falke"))
                id = spec == Redline.PowerSpec.Club ? "e30club" : spec == Redline.PowerSpec.Stage2 ? "e30stage2" : "e30";
            else if (!Net.Online && kind == CarKind.Redline)
                id = "e30";
            return m.Put(id).Put(at).Put(turn).Put(owner);
        }

        /// <summary>For somebody who comes in later.</summary>
        void PutCars(Msg m)
        {
            m.Put((byte)spawned.Count);
            foreach (var c in spawned)
                if (c)
                    PutCar(m, c.kind, c.transform.position, c.transform.eulerAngles, Of(c).owner,
                        c.Drive.Sim ? c.Drive.Sim.Spec : Redline.PowerSpec.Classic);
                else
                    m.Put("").Put(Vector3.zero).Put(Vector3.zero).Put(0);           // one that's gone keeps its number
            m.Put((byte)ramps.Count);
            foreach (var r in ramps)
                m.Put(r.transform.position).Put(r.transform.eulerAngles.y);
            PutPassengers(m);
        }

        void ReadCars(Msg m)
        {
            NoCars(true);
            for (var left = (int)m.Byte(); left > 0; left--)
                AddCar(m, true);
            for (var left = (int)m.Byte(); left > 0; left--)
                AddRamp(m);
            ReadPassengers(m);
        }

        void AddCar(Msg m, bool snapshot = false)
        {
            var id = m.Text();
            bool redline = !Net.Online && id == "e30" || Net.PrivateRaid && (id == "e30" || id == "e30club" || id == "e30stage2");
            var kind = redline ? CarKind.Redline : CarKind.Get(id);
            var (at, turn, owner) = (m.Vector(), m.Vector(), m.Int());
            // A late snapshot can include a shared Classic that an authorized
            // guest upgraded after the host placed it.
            if (Net.PrivateRaid && id == "e30club" && (owner != 0 ? !Net.ClubDriver(owner) : !snapshot && !Net.ClubDriver(Net.Host1)))
                id = "e30";
            if (kind == null)
            {
                spawned.Add(null);
                return;
            }
            if (!Net.Online && owner != 0 && owner == Net.MyId && kind.id == "falke" &&
                !spawned.Any(c => c && c.kind == CarKind.Redline)) kind = CarKind.Redline;
            var car = Car.Make(kind, at, turn.y, null, true);
            if (car.Drive.Sim && Net.PrivateRaid)
                car.Drive.Sim.SetSpec(id == "e30club" ? Redline.PowerSpec.Club : id == "e30stage2" ? Redline.PowerSpec.Stage2 : Redline.PowerSpec.Classic);
            car.transform.rotation = Quaternion.Euler(turn);        // somebody may have left it on its side
            Hole(car.gameObject, kind.size);
            spawned.Add(car);
            InstallPassengerDoor(car);
            Of(car).owner = owner;
            if (owner == 0)
                return;
            if (owner == Net.MyId)
                yours = car;
            if (owner != Net.MyId)
                car.whose = Find(owner)?.name is string name && name != "" ? name : "somebody";
            else if (Inside && !player.move.seat)
                car.StartIn(player);
        }

        /// <summary>Computer players walk around it. While it moves they don't, that would be a lot of work.</summary>
        static void Hole(GameObject around, Vector3 size)
        {
            var hole = around.AddComponent<NavMeshObstacle>();
            hole.center = Vector3.up * size.y / 2f;
            hole.size = size;
            hole.carving = true;
        }

        /// <summary>own: also the ones people brought from home.</summary>
        void NoCars(bool own)
        {
            for (var i = 0; i < spawned.Count; i++)
                if (spawned[i] && (own || Of(spawned[i]).owner == 0))
                    CarGone(i);
            if (own)
                spawned.Clear();
            foreach (var r in ramps)
                if (r)
                    Destroy(r.gameObject);
            ramps.Clear();
        }
    }
}
