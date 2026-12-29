using System.Collections.Generic;
using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// The garage behind the red door of the hideout, where your cars stand. You buy them at the dealership in The Trenches.
    /// The room is part of the scene Home and can be changed there like everything else; Editor/GarageBuilder.cs made it. The cars
    /// come when you press Play, each on its own ParkingSpot.
    /// </summary>
    public class Garage : MonoBehaviour
    {
        /// <summary>Cars are sold at the dealership in The Trenches. With this on, the ones you don't have yet are for sale here too.</summary>
        public static bool sells = false;

        [Tooltip("The door between the hideout and here")] public SwingDoor door;
        [Tooltip("Everything in the garage. Only there while you can see it")] public Transform room;
        [Tooltip("Everything outside the garage doors. Only there while one of them is open, or you're out there")] public TestTrack track;
        [Tooltip("Everything in the hideout. Not there while you're in the garage with the door shut")] public Transform hideout;

        public readonly List<Car> cars = new List<Car>();
        readonly Dictionary<Car, ParkingSpot> spots = new Dictionary<Car, ParkingSpot>();
        HomeGame home;
        GarageGate[] gates = new GarageGate[0];
        Player player;

        public Player Player => player;

        public void Park(HomeGame game)
        {
            home = game;
            gates = GetComponentsInChildren<GarageGate>(true);
            if (track)
                track.Ready(this);
            foreach (var spot in room.GetComponentsInChildren<ParkingSpot>())
            {
                var kind = System.Array.Find(CarKind.All, k => k.id == spot.car);
                if (kind == null)
                {
                    Debug.LogWarning($"There is no car called \"{spot.car}\", so {spot.name} stays empty.");
                    continue;
                }
                var yours = Profile.Me.Owns(kind.id);
                // A practice car only, where your own Falke would stand if you had one. Ownership and raid selection still come from the profile.
                bool demo = !Net.Online && kind.id == "falke" && !sells && !yours;
                if (!yours && !sells && !demo) continue;
                if (demo) kind = CarKind.Redline;
                var car = Car.Make(kind, Vector3.zero, 0f, room, yours || demo);
                car.transform.SetPositionAndRotation(spot.transform.position, spot.transform.rotation);
                cars.Add(car);
                spots[car] = spot;
                if (!yours && !demo)
                    CarForSale.On(car).Sold = Sold;
            }
        }

        public void TestRedline()
        {
            if (Net.Online || !player || Car.Mine) return;
            var coupe = cars.Find(c => c && c.kind == CarKind.Redline);
            if (!coupe)
            {
                // You own the Falke, so that's what stands here: the E30 takes its place until you come back to the garage
                var falke = cars.Find(c => c && c.kind.id == "falke");
                if (!falke) { home.Tell("The E30 is unavailable in this garage."); return; }
                var place = spots[falke];
                coupe = Car.Make(CarKind.Redline, Vector3.zero, 0f, room, true);
                coupe.transform.SetPositionAndRotation(place.transform.position, place.transform.rotation);
                cars.Add(coupe);
                spots[coupe] = place;
                cars.Remove(falke);
                spots.Remove(falke);
                Destroy(falke.gameObject);
            }
            room.gameObject.SetActive(true);
            var spot = spots[coupe].transform;
            coupe.Drive.Place(spot.position,spot.rotation);
            coupe.StartIn(player);
            Show();
            home.Tell(Profile.Me.Owns("falke") ? "E30    /    Garage" : "Practice E30    /    Garage and test track only");
        }

        void Sold(CarForSale sale)
        {
            sale.car.open = true;
            Destroy(sale);
            home.Tell($"The {sale.car.kind.name} is yours. Press E at the driver's door to get in.");
        }

        /// <summary>From now on only what you can see is there: walls don't stop the graphics card from drawing what's behind them.</summary>
        public void Begin(Player p)
        {
            player = p;
            Show();
        }

        void Update()
        {
            if (player)
                Show();
        }

        const float Front = -4.25f;                     // the middle of the wall with the garage doors, from the middle of the garage

        /// <summary>Is this out on the test track?</summary>
        public bool Outside(Vector3 at) => track && transform.InverseTransformPoint(at).z < Front;

        void Show()
        {
            var at = Car.Mine ? Car.Mine.transform.position : player.transform.position;
            bool outside = Outside(at), hidden = !outside && !door.Behind(at), both = !door.Shut;
            bool here = !hidden || both;
            if (here != room.gameObject.activeSelf)
            {
                room.gameObject.SetActive(here);
                if (here)
                    Arrive();
            }
            if (hideout && (hidden || both) != hideout.gameObject.activeSelf)
                hideout.gameObject.SetActive(hidden || both);
            if (!track)
                return;
            var open = outside;
            foreach (var g in gates)
                open |= here && g && !g.Shut;
            if (open != track.gameObject.activeSelf)
            {
                track.gameObject.SetActive(open);
                if (open)
                    track.StandUp();
            }
        }

        void Arrive()
        {
            foreach (var c in cars)                     // back in its place, wherever you left it
                if (c.Drive)
                    c.Drive.Place(spots[c].transform.position, spots[c].transform.rotation);
            foreach (var g in gates)
                if (g)
                    g.ShutNow();
            Physics.SyncTransforms();
            if (cars.Count == 0)
                home.Tell("No cars yet. Harbor City Motors in The Trenches sells them.");
        }
    }
}
