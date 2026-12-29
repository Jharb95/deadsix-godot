using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// Driving in a raid. The computer of whoever sits in a car works out how it moves, until it stands still again, and tells the others
    /// about 20 times a second. When two people get into the same car at the same moment, the one who came into the game first keeps it.
    /// It also runs people over.
    /// </summary>
    public partial class RaidGame
    {
        const float TellEvery = 0.05f, Lost = 1.5f;     // seconds; after the second nobody seems to be driving it any more
        const int MostCars = 250;                       // their number is sent as a byte
        const float Harmless = 4f, HitAgain = 0.7f;     // metres a second, seconds

        class Driven
        {
            public bool mine;                           // this computer moves it
            public ushort said, heard;                  // the number of the last report, so late ones are ignored
            public int by;
            public bool leaving;
            public int passenger;                      // set only by the host, zero means empty
            public int owner;                           // who brought it from home; 0: the debug menu
        }

        readonly Dictionary<Car, Driven> driving = new Dictionary<Car, Driven>();
        readonly Dictionary<int, float> ranOver = new Dictionary<int, float>();        // when, by who it was
        float tellIn;
        Car yours;                                      // the one you brought, or got into last

        /// <summary>Your car, for the maps and the screen (Waypoints.cs). null while you sit in it, or without one.</summary>
        public Car MyCar => Inside && !Car.Mine && yours ? yours : null;

        Driven Of(Car c) => driving.TryGetValue(c, out var d) ? d : driving[c] = new Driven();

        void ListenForCars()
        {
            Net.FromAnyone("my car", (by, m) =>
            {
                var id = m.Text();
                BringCar(Find(by), Net.PrivateRaid && id == "e30" ? CarKind.Redline : CarKind.Get(id));
            });
            Net.FromHost("car gone", (by, m) => CarGone(m.Byte()));
            Net.FromAnyone("drive", (by, m) => HeDrives(by, m, false));
            Net.FromAnyone("parked", (by, m) => HeDrives(by, m, true));
            Net.FromAnyone("glass", HearGlass);
            if (Net.PrivateRaid)
            {
                Net.FromAnyone("ask passenger", (by, m) => SeatRequest(by, m.Byte(), m.Bool()));
                Net.FromHost("passenger seat", (by, m) => SetPassenger(m.Byte(), m.Int()));
                Net.FromHost("seat unavailable", (by, m) => hud.Say("Wait for your driver to stop and try the right door again."));
            }
            CarGlass.Broke -= TellGlass;
            CarGlass.Broke += TellGlass;
        }

        // ================================================================= broken car windows
        /// <summary>A bullet on this computer cracked or broke a car window: the others see the same.</summary>
        void TellGlass(CarGlass glass, int pane, Vector3 at)
        {
            var driven = glass.GetComponent<Car>();
            var number = driven ? spawned.IndexOf(driven) : glass.Number;
            if (number >= 0)
                Net.Send(new Msg("glass").Put((bool)driven).Put((ushort)number).Put((byte)pane).Put(at));
        }

        void HearGlass(int by, Msg m)
        {
            var driven = m.Bool();
            var number = m.Short();
            var pane = m.Byte();
            var at = m.Vector();
            if (by == Net.MyId)
                return;
            var glass = !driven ? CarGlass.Parked(number) : number < spawned.Count && spawned[number] ? spawned[number].GetComponent<CarGlass>() : null;
            if (glass)
                glass.Break(pane, at, Vector3.zero, false);
        }

        static bool IMove(Car c) => c.DrivingHere || !c.Passenger && !c.Drive.Parked && !c.Drive.Remote;

        void HeDrives(int by, Msg m, bool parked)
        {
            var i = m.Byte();
            var number = m.Short();
            var sits = m.Bool();
            var r = CarDrive.Report.Read(m);
            if (by == Net.MyId || i >= spawned.Count || !spawned[i])
                return;
            var c = spawned[i];
            var d = Of(c);
            if (!AllowRedlineReport(c, m, by, sits)) return;
            if (Net.PrivateRaid && (d.owner != 0 && by != d.owner && (sits || by != Net.Host1 || c.taken)
                || d.passenger == by || sits && driving.Any(pair => pair.Value.passenger == by)))
                return;
            if (d.by == by && (short)(number - d.heard) < 0)
                return;                                 // it was overtaken by a newer one
            if (IMove(c))
            {
                var me = c.DrivingHere;
                if (me && !sits || me == sits && Net.MyId < by)
                    return;                             // it's yours, and they'll hear that
                if (me)
                    c.ThrowOut();
            }
            (d.by, d.heard, d.mine) = (by, number, false);
            if (parked)
                c.Drive.StopHearing(r);
            else
                c.Drive.Hear(r);
            c.taken = sits;
            ReadRedline(c, m, sits, by);
        }

        // ================================================================= your own car (host)
        /// <summary>
        /// The car somebody chose at home stands where a street begins, at the edge of the map, and they start behind the wheel. Nobody else can drive it, and
        /// they can't drive anybody else's: no switching cars during a raid. It leaves the city when they do.
        /// </summary>
        void BringCar(Fighter f, CarKind kind)
        {
            if (!Net.IsHost || f == null || kind == null || !f.alive || f.team == Cops)
                return;
            for (var i = 0; i < spawned.Count; i++)     // from the last time they were here
                if (spawned[i] && Of(spawned[i]).owner == f.id)
                    Tell(new Msg("car gone").Put((byte)i));
            if (spawned.Count >= MostCars || !StreetFor(f, kind, out var at, out var yaw))
            {
                Debug.LogWarning($"No place for a {kind.name}");
                return;
            }
            starts[f.team][0] = at;                     // the rest of the squad comes in here too
            Tell(PutCar(new Msg("car"), kind, at, new Vector3(0, yaw, 0), f.id));
            if (People(f.team) > 1)
                return;
            var side = 0;
            foreach (var o in Crew(f.team))             // and whoever stands somewhere else already comes along
                if (o.bot && o.alive && o.body is PvpBot b)
                    b.Place(OnGround(at + Quaternion.Euler(0, yaw, 0) * new Vector3(side++ % 2 == 0 ? 2.6f : -2.6f, 0, -1f)), yaw);
        }

        /// <summary>
        /// Where the streets come into the city, at the edges of the map: a point on the edge, one further in, and how wide the road is. From
        /// tools/city/layout.json, with x the other way around.
        /// </summary>
        internal static readonly (float x, float z, float toX, float toZ, float wide)[] waysIn =
        {
            (240f, -17.9f, 209.7f, -21.3f, 13.5f), (-240f, 39f, -216.3f, 30.8f, 13.5f),                 // Harbor Road
            (240f, -126.2f, 212.8f, -123.7f, 10f), (-240f, -87.4f, -170f, -98f, 10f),                   // Mill Street
            (240f, 100.3f, 208.8f, 102.5f, 10f), (-240f, 166.1f, -200f, 170f, 10f),                     // Quarry Street
            (131.5f, -200f, 135.8f, -171.9f, 9.5f), (75.9f, 200f, 74f, 172.3f, 9.5f),                   // Kiln Lane
            (-109.6f, -200f, -106.6f, -172.6f, 12f), (-113.9f, 200f, -118f, 152f, 12f),                 // Grand Avenue
        };

        /// <summary>
        /// The beginning of a street, with the nose towards the city. Not next to an open exit. Friends start on the same street, and everybody
        /// else as far away as it gets.
        /// </summary>
        bool StreetFor(Fighter f, CarKind kind, out Vector3 at, out float yaw)
        {
            Physics.SyncTransforms();                   // the last car may have come a moment ago
            var friend = fighters.Find(o => o != f && !o.bot && o.team == f.team && o.alive && o.Here);
            float Score((float x, float z, float, float, float) w)
            {
                var p = new Vector3(w.x, 0, w.z);
                var exit = exits.Count > 0 ? exits.Min(e => Vector3.Distance(p, e.transform.position)) : 999f;
                var others = fighters.Where(o => o.team != f.team && o.alive && o.Here).Select(o => Vector3.Distance(p, o.At)).DefaultIfEmpty(300f).Min();
                var score = friend != null ? -Vector3.Distance(p, friend.At) : Mathf.Min(others, 60f) + Random.value * 30f;
                return exit < 60f && friend == null ? score - 1000f : score;
            }
            foreach (var w in waysIn.OrderByDescending(Score).ToArray())
            {
                var way = new Vector3(w.toX - w.x, 0, w.toZ - w.z).normalized;
                yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
                var right = new Vector3(way.z, 0, -way.x);
                for (var far = 9f; far < 40f; far += 3f)            // the first metres are barriers
                    foreach (var side in new[] { w.wide / 4f, 0f, -w.wide / 4f })
                    {
                        var p = new Vector3(w.x, 0, w.z) + way * far + right * side;
                        // On single-lane streets leave a short acceleration and braking zone
                        // between teammates, even when the second one arrives in front.
                        if (Net.PrivateRaid && spawned.Any(c => c &&
                            Mathf.Abs(Vector3.Dot(c.transform.position - p, right)) < 3.3f &&
                            Mathf.Abs(Vector3.Dot(c.transform.position - p, way)) < 14.5f)) continue;
                        if (!Fits(kind.size, p + way * 6f, yaw, out _) || !Fits(kind.size, p, yaw, out at)) continue;
                        // A narrow lane can fit the car but trap a squadmate between the doors.
                        // Leave standing room at both handles, including beside earlier arrivals.
                        if (Net.PrivateRaid && Physics.CheckBox(at + Vector3.up * 1.05f,
                            new Vector3(kind.size.x * .5f + 1.65f, .85f, 1.25f), Quaternion.Euler(0, yaw, 0),
                            1 << Layers.World, QueryTriggerInteraction.Ignore)) continue;
                        return true;
                    }
            }
            (at, yaw) = (f.At, 0f);
            return false;
        }

        void CarGone(int i)
        {
            if (i >= spawned.Count || !spawned[i])
                return;
            if (spawned[i].Passenger) spawned[i].ThrowOut();
            driving.Remove(spawned[i]);
            Destroy(spawned[i].gameObject);
            spawned[i] = null;                          // the others keep their numbers
        }

        void Drive(float dt)
        {
            if (Car.Mine && !Car.Mine.Passenger)
                yours = Car.Mine;
            tellIn -= dt;
            var tell = tellIn <= 0f;
            if (tell)
                tellIn = TellEvery;
            foreach (var f in fighters)
                if (f.body)
                {
                    f.body.ride = null;
                    f.body.passenger = false;
                }
            for (var i = 0; i < spawned.Count; i++)
            {
                var c = spawned[i];
                if (!c)
                    continue;
                var d = Of(c);
                if (c.taken && Find(d.by) is Fighter sits && sits.body)
                    sits.body.ride = c;
                if (Net.IsHost && d.owner != 0 && !(Find(d.owner) is Fighter o && o.alive))
                {
                    Tell(new Msg("car gone").Put((byte)i));
                    continue;
                }
                if (c.Drive.Remote && c.Drive.Silent > Lost)
                {
                    c.taken = false;                    // whoever drove it has left the game
                    if (Net.IsHost)
                        c.Drive.Wake();
                }
                if (Net.PrivateRaid && d.passenger != 0) FollowDriver(c, i, d);
                var mine = IMove(c);
                if (mine && tell || d.mine && !mine && !c.Drive.Remote)
                    Net.Send(PutRedline(c, c.Drive.Now().Put(new Msg(mine ? "drive" : "parked").Put((byte)i).Put(++d.said).Put(c.DrivingHere))), Net.Everyone, mine ? Way.Fast : Way.Sure);
                d.mine = mine;
            }
            if (Car.Mine && !Car.Mine.Passenger && Car.Mine.Drive.driven)
                RunOver(Car.Mine);
        }

        void RunOver(Car c)
        {
            var going = c.Drive.Velocity;
            if (going.magnitude < Harmless)
                return;
            var half = c.kind.size / 2f;
            foreach (var f in fighters)
            {
                if (f == Me || !f.alive || !f.body || f.body.Sits || ranOver.TryGetValue(f.id, out var when) && Time.time - when < HitAgain)
                    continue;
                var at = c.transform.InverseTransformPoint(f.At + Vector3.up * 0.9f);
                if (Mathf.Abs(at.x) > half.x + 0.3f || Mathf.Abs(at.z) > half.z + 0.35f || at.y < -0.4f || at.y > c.kind.size.y + 0.7f)
                    continue;
                // how fast it comes at them: standing next to a car that goes by is harmless
                var hard = Vector3.Dot(going, (f.At - c.transform.position).normalized);
                if (hard < Harmless)
                    continue;
                ranOver[f.id] = Time.time;
                Fx.Blood(f.Chest, going.normalized, false);
                Sfx.PlayAt("car_land", f.Chest, 0f, Random.Range(1.1f, 1.3f));
                IHit(f, (hard - 3f) * 9f, false, false, (going.normalized + Vector3.up * 0.35f).normalized, Limb.None);
            }
        }
    }
}
