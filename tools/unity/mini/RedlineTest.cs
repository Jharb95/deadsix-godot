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

        // the pause menu: season, weather and the time of day, each with a button on both sides
        var w = roam.Climate;
        var night = (RenderSettings.fogDensity, RenderSettings.sun ? RenderSettings.sun.intensity : 0f);
        Press(Key.Escape);
        Wait(0.1f);
        UnityEngine.UI.Button[] Next() => UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsInactive.Exclude)
            .Where(b => b.gameObject.name == ">").OrderBy(b => b.transform.GetSiblingIndex()).ToArray();
        var next = Next();
        Expect(next.Length >= 3 && Time.timeScale == 0f, "paused, with rows to choose from: " + next.Length);
        Expect(w.Season == 1 && w.TimeLabel == "Night" && w.Night, "it starts as a summer night: " + w.Season + " " + w.TimeLabel);
        next[0].onClick.Invoke();
        Expect(w.Season == 2 && w.Condition == 1, "autumn, and its wet roads: " + w.Season + " " + w.Condition);
        next[0].onClick.Invoke();
        Expect(w.Season == 3 && w.Condition == 3 && WorldLook.Label != "Wet", "winter brings snow: " + w.Season + " " + w.Condition);
        next[1].onClick.Invoke();
        Expect(w.Condition == 0 && w.Season == 3, "the weather row alone: dry again, still winter");
        next[2].onClick.Invoke();
        Expect(w.TimeLabel == "Dawn" && w.Day > 0.05f && w.Day < 1f, "dawn is in between: " + w.Day);
        next[2].onClick.Invoke();
        float winter = RenderSettings.sun ? RenderSettings.sun.transform.eulerAngles.x : 0f;
        Expect(w.TimeLabel == "Day" && w.Day == 1f && !w.Night && Mathf.Abs(w.Hour - 12f) < 0.01f, "then day: " + w.Day);
        next[0].onClick.Invoke();
        next[0].onClick.Invoke();
        Expect(w.Season == 1 && w.TimeLabel == "Day", "round to summer, still noon");
        if (RenderSettings.sun)
            Expect(RenderSettings.sun.transform.eulerAngles.x > winter + 20f, $"the summer sun stands higher: {RenderSettings.sun.transform.eulerAngles.x:0} over {winter:0}");
        next[2].onClick.Invoke();
        next[2].onClick.Invoke();
        Expect(w.Cycle && w.TimeLabel.StartsWith("Cycle"), "past dusk comes the clock: " + w.TimeLabel);
        float stood = w.Hour;
        Wait(0.5f);
        Expect(w.Hour == stood, "which stands still while paused");
        Press(Key.Escape);
        Wait(0.2f);
        Expect(Time.timeScale > 0f, "playing again");
        // a whole day in 24 minutes: watch it at 40 times the speed
        Time.timeScale = 40f;
        bool sawNight = false, sawDay = false, lit = false, unlit = false;
        float least = 1f, most = 0f, last = w.Hour, jump = 0f, before = w.Day;
        for (int i = 0; i < 2200 && !(sawNight && sawDay && w.Hour > stood && w.Hour < stood + 1f && i > 1500); i++)
        {
            Mini.Frame(Frame);
            sawNight |= w.Night;
            sawDay |= !w.Night;
            least = Mathf.Min(least, w.Day);
            most = Mathf.Max(most, w.Day);
            jump = Mathf.Max(jump, Mathf.Abs(w.Day - before));
            before = w.Day;
            lit |= w.Night && car.Drive.Coachwork.Lights;
            unlit |= !w.Night && !car.Drive.Coachwork.Lights;
            last = w.Hour;
        }
        Time.timeScale = 1f;
        Expect(sawNight && sawDay && least == 0f && most == 1f, $"the clock goes through night and day: {least} to {most}, now {last:0.0} h");
        Expect(jump < 0.2f, "without a jump: " + jump);
        Expect(lit && unlit, "and the E30's lights follow it");
        Press(Key.T);
        Wait(0.2f);
        Expect(!w.Cycle && (w.TimeLabel == "Night" || w.TimeLabel == "Day"), "T still sets day or night: " + w.TimeLabel);
        w.SetSeason(1);
        w.SetCondition(1);
        w.SetNight(true);
        Wait(0.2f);
        Expect(Mathf.Abs(RenderSettings.fogDensity - night.Item1) < 1e-6f && (!RenderSettings.sun || Mathf.Abs(RenderSettings.sun.intensity - night.Item2) < 1e-4f),
            $"a summer night is the city as it was: {RenderSettings.fogDensity} {night.Item1}");
    }
}
