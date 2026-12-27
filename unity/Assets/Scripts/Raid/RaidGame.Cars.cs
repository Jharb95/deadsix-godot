using System.Collections.Generic;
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
        const float Harmless = 4f, HitAgain = 0.7f;     // metres a second, seconds

        class Driven
        {
            public bool mine;                           // this computer moves it
            public ushort said, heard;                  // the number of the last report, so late ones are ignored
            public int by;
        }

        readonly Dictionary<Car, Driven> driving = new Dictionary<Car, Driven>();
        readonly Dictionary<int, float> ranOver = new Dictionary<int, float>();        // when, by who it was
        float tellIn;

        Driven Of(Car c) => driving.TryGetValue(c, out var d) ? d : driving[c] = new Driven();

        void ListenForCars()
        {
            Net.FromAnyone("drive", (by, m) => HeDrives(by, m, false));
            Net.FromAnyone("parked", (by, m) => HeDrives(by, m, true));
        }

        static bool IMove(Car c) => Car.Mine == c || !c.Drive.Parked && !c.Drive.Remote;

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
            if (d.by == by && (short)(number - d.heard) < 0)
                return;                                 // it was overtaken by a newer one
            if (IMove(c))
            {
                var me = Car.Mine == c;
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
        }

        void Drive(float dt)
        {
            tellIn -= dt;
            var tell = tellIn <= 0f;
            if (tell)
                tellIn = TellEvery;
            for (var i = 0; i < spawned.Count; i++)
            {
                var c = spawned[i];
                if (!c)
                    continue;
                var d = Of(c);
                if (c.Drive.Remote && c.Drive.Silent > Lost)
                {
                    c.taken = false;                    // whoever drove it has left the game
                    if (Net.IsHost)
                        c.Drive.Wake();
                }
                var mine = IMove(c);
                if (mine && tell || d.mine && !mine && !c.Drive.Remote)
                    Net.Send(c.Drive.Now().Put(new Msg(mine ? "drive" : "parked").Put((byte)i).Put(++d.said).Put(Car.Mine == c)), Net.Everyone, mine ? Way.Fast : Way.Sure);
                d.mine = mine;
            }
            if (Car.Mine && Car.Mine.Drive.driven)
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
