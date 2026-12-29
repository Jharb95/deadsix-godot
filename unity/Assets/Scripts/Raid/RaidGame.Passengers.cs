using System.Linq;
using UnityEngine;

namespace DeadSix
{
    public partial class RaidGame
    {
        void InstallPassengerDoor(Car car)
        {
            if (!Net.PrivateRaid || car.kind.doors < 2) return;
            var door = car.gameObject.AddComponent<PassengerDoor>();
            door.car = car;
            door.raid = this;
        }

        Fighter DriverOf(Car car, Driven d) => car.DrivingHere ? Me : car.taken ? Find(d.by) : null;

        static bool FitToRide(Fighter f) => f != null && f.alive && !f.bot && f.Here
            && (f.flags & (Raider.Away | Raider.Downed)) == 0;

        bool Available(Car car, Fighter guest)
        {
            if (!Net.PrivateRaid || !FitToRide(guest) || car.kind.doors < 2 ||
                car.Drive.Velocity.sqrMagnitude > 1f || car.transform.up.y < 0.6f) return false;
            var d = Of(car);
            var driver = DriverOf(car, d);
            return d.passenger == 0 && FitToRide(driver) && driver != guest && driver.team == guest.team;
        }

        internal bool CanRide(Car car) => !Car.Mine && Inside && !Riding && !downed && !player.move.seat && Available(car, Me);

        internal void RequestRide(Car car)
        {
            int index = spawned.IndexOf(car);
            if (index >= 0 && CanRide(car))
                Net.Send(new Msg("ask passenger").Put((byte)index).Put(true), Net.Host1);
        }

        void SeatRequest(int by, int i, bool enter)
        {
            if (!Net.IsHost || !Net.PrivateRaid || i >= spawned.Count || !spawned[i]) return;
            var car = spawned[i];
            var d = Of(car);
            if (!enter)
            {
                if (d.passenger == by) TellSeat(i, 0);
                return;
            }
            var person = Find(by);
            if (!Available(car, person) || (person.At - car.RightDoor).sqrMagnitude > 3.6f * 3.6f ||
                person.Ride || driving.Any(pair => pair.Value.passenger == by || DriverOf(pair.Key, pair.Value)?.id == by))
            {
                Net.Send(new Msg("seat unavailable"), by);
                return;
            }
            TellSeat(i, by);
        }

        void TellSeat(int i, int id) => Tell(new Msg("passenger seat").Put((byte)i).Put(id));

        void SetPassenger(int i, int id)
        {
            if (!Net.PrivateRaid || i >= spawned.Count || !spawned[i]) return;
            var car = spawned[i];
            var d = Of(car);
            if (d.passenger == id) return;
            if (car.Passenger) car.ThrowOut();
            d.passenger = id;
            d.leaving = false;
            if (id != Net.MyId) return;
            // The caller can have died or stepped away during the round trip.
            if (!Car.Mine && Inside && !Riding && !downed && !handsUp && !player.move.seat &&
                (player.transform.position - car.RightDoor).sqrMagnitude < 16f)
                car.GetIn(player, true, true);
            else
                ReleaseSeat(i, d);
        }

        void ReleaseSeat(int i, Driven d)
        {
            if (d.leaving) return;
            d.leaving = true;
            Net.Send(new Msg("ask passenger").Put((byte)i).Put(false), Net.Host1);
        }

        void FollowDriver(Car car, int i, Driven d)
        {
            var guest = Find(d.passenger);
            if (Net.IsHost && (!FitToRide(guest) || !FitToRide(DriverOf(car, d))))
            {
                TellSeat(i, 0);
                return;
            }
            if (d.passenger == Net.MyId)
            {
                if (!car.Passenger) ReleaseSeat(i, d);
            }
            else if (guest != null && guest.body)
            {
                guest.body.ride = car;
                guest.body.passenger = true;
            }
        }

        // A late joiner needs the same passenger assignments as the live drivers.
        void PutPassengers(Msg m)
        {
            if (!Net.PrivateRaid) return;
            for (int i = 0; i < spawned.Count; i++)
                if (spawned[i] && Of(spawned[i]).passenger != 0)
                    m.Put((byte)i).Put(Of(spawned[i]).passenger);
            m.Put(byte.MaxValue);
        }

        void ReadPassengers(Msg m)
        {
            if (!Net.PrivateRaid) return;
            for (int i = m.Byte(); i != byte.MaxValue; i = m.Byte())
                SetPassenger(i, m.Int());
        }
    }
}
