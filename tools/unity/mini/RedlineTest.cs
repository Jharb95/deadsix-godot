// The Redline E30 next to the cars you can own: a practice one in the garage, a try from the debug menu when you own the Falke,
// and Free Roam. The Falke itself stays what it was.
using System;
using System.Linq;
using DeadSix;
using DeadSixGraphics;
using UnityEngine;
using UnityEngine.InputSystem;

static partial class Program
{
    static void Redline()
    {
        FreshHome("redline");
        StartHome();
        Click("Got it");
        Wait(0.2f);
        var garage = Only<Garage>();
        Expect(garage.cars.Count(c => c.kind == CarKind.Redline) == 1 && garage.cars.All(c => c.kind == CarKind.Redline || Profile.Me.Owns(c.kind.id)),
            "without a Falke of your own, a practice E30 stands in the garage");

        var me = Profile.Me;
        me.cash = 200000;
        me.BuyCar("falke");
        StartHome();
        if (!Controls.enabled)
            Click("Got it");
        garage = Only<Garage>();
        var falke = garage.cars.Single(c => c.kind.id == "falke");
        Expect(falke.kind == CarKind.Get("falke") && !falke.Drive.Sim, "once you own the Falke, it's the Falke that stands there");
        garage.TestRedline();
        Wait(0.5f);
        Expect(Car.Mine && Car.Mine.kind == CarKind.Redline && Car.Mine.Drive.Sim, "the debug menu puts you in an E30 to try");
        Expect(garage.cars.Count(c => c && c.kind.id == "falke") == 1, "which takes the Falke's place for now");
        Wait(1f);
        Expect(Profile.Me.Owns("falke") && Profile.Me.Drives?.id == "falke" && Profile.Me.cars.Length == 1, "and what you own stays the same");

        // ---- Free Roam
        Expect(WorldLook.Label == "Original", "the game looks as it did until you choose another look: " + WorldLook.Label);
        FreeRoamGame.Launch();
        FreeRoamGame roam = null;
        Until("Free Roam is there", () =>
        {
            if ((roam = Only<FreeRoamGame>()) && roam.Ready && roam.Vehicle)
                return true;
            System.Threading.Thread.Sleep(2);
            return false;
        }, 120f);
        Wait(1f);
        var car = roam.Vehicle;
        Expect(Car.Mine == car && car.kind == CarKind.Redline && car.Drive.Sim, "you start in the E30");
        var from = car.transform.position;
        Expect(car.Drive.Model == "E30 Classic", "the Classic first: " + car.Drive.Model);
        var t = HoldUntil(new[] { Key.W }, () => car.Drive.Velocity.magnitude > 15f, 20f);
        Console.WriteLine($"  E30 Classic: 54 km/h after {t:0.0} s, {(car.transform.position - from).magnitude:0} m down the road");
        Expect(t < 15f && car.Drive.Sim.Running, "it drives");
        Expect(!float.IsNaN(car.transform.position.x + car.transform.position.y + car.transform.rotation.x) && car.transform.position.y > -2f, "and stays on the road: " + car.transform.position);
        HoldUntil(new[] { Key.S, Key.Space }, () => car.Drive.Velocity.magnitude < 0.3f, 20f);
        Wait(1.5f);
        Press(Key.B);
        Wait(0.3f);
        Expect(car.Drive.Model == "E30 Club", "B changes to the Club: " + car.Drive.Model);
        Press(Key.F5);
        Wait(0.2f);
        Expect(roam.Climate.Condition == 1 && WorldLook.Label == "Wet" && car.Drive.Sim.PavementGrip < 1f, "F5 makes the road wet");
        HoldUntil(new[] { Key.S, Key.Space }, () => car.Drive.Velocity.magnitude < 0.3f, 20f);
        Wait(0.5f);
        Press(Key.E);
        Wait(2.5f);
        Expect(!Car.Mine && !car.Drive.Sim.Running, "get out and the engine is off");
        Expect(Mathf.Abs(Time.fixedDeltaTime - 0.02f) < 1e-6f, "and the game's own clock is back: " + Time.fixedDeltaTime);
    }
}
