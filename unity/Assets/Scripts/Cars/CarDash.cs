using UnityEngine;
using UnityEngine.UI;

namespace DeadSix
{
    /// <summary>
    /// What you see of your car at the bottom left while you sit in it: speed, gear and revs, the handbrake, and the turbo if it has one.
    /// After the instruments dalbarq1 made for tools/handling-lab.
    /// </summary>
    public class CarDash
    {
        const float Wide = 320f, High = 158f, Left = 40f, Low = 150f;        // of a screen 1080 high; it stands above what you carry
        const int Lights = 23;
        const float Step = 12.2f, Along = 25f;
        static readonly Color sun = new Color32(255, 188, 53, 255), back = new Color32(10, 20, 31, 221), faint = new Color(1f, 1f, 1f, 0.19f), quiet = new Color32(192, 206, 221, 255), hot = new Color(1f, 0.36f, 0.19f),
            ink = new Color32(12, 20, 29, 255);

        readonly Hud hud;
        readonly GameObject panel, boostPanel;
        readonly Text name, speed, gear, brake, boost, boostTitle;
        readonly Image[] revs, blows;
        Car shown;
        int kmh = -1, percent = -1;

        public CarDash(Hud hud)
        {
            this.hud = hud;
            panel = Panel("Dashboard", Low, High);
            name = Words(panel, 18, TextAnchor.MiddleLeft, new Vector2(Along, High - 34f), new Vector2(200, 26), quiet);
            brake = Words(panel, 18, TextAnchor.MiddleRight, new Vector2(Wide - Along - 130f, High - 34f), new Vector2(130, 26), sun);
            brake.text = "HANDBRAKE";
            speed = Words(panel, 78, TextAnchor.MiddleLeft, new Vector2(Along - 2f, 32f), new Vector2(200, 92), Color.white);
            Put(panel, hud.Box("Gear back", Color.white, Vector2.zero, Vector2.zero, new Vector2(Wide - Along - 29f, 84f), new Vector2(58, 34)));
            gear = Words(panel, 26, TextAnchor.MiddleCenter, new Vector2(Wide - Along - 58f, 67f), new Vector2(58, 34), ink);
            Words(panel, 16, TextAnchor.MiddleCenter, new Vector2(Wide - Along - 58f, 40f), new Vector2(58, 24), Color.white).text = "KM/H";
            revs = Row(panel, 23f);

            boostPanel = Panel("Turbo", Low + High + 8f, 58f);
            boostTitle = Words(boostPanel, 18, TextAnchor.MiddleLeft, new Vector2(Along, 27f), new Vector2(100, 26), Color.white);
            boost = Words(boostPanel, 18, TextAnchor.MiddleRight, new Vector2(Wide - Along - 190f, 27f), new Vector2(190, 26), quiet);
            blows = Row(boostPanel, 15f);
            panel.SetActive(false);
            boostPanel.SetActive(false);
        }

        GameObject Panel(string what, float low, float high)
        {
            var i = hud.Box(what, back, Vector2.zero, Vector2.zero, new Vector2(Left + Wide / 2f, low + high / 2f), new Vector2(Wide, high));
            return i.gameObject;
        }

        static void Put(GameObject on, Graphic g) => g.transform.SetParent(on.transform, false);

        Text Words(GameObject on, int size, TextAnchor side, Vector2 at, Vector2 room, Color color)
        {
            var t = hud.Words("Words", size, side, Vector2.zero, at, room);
            t.color = color;
            Put(on, t);
            return t;
        }

        Image[] Row(GameObject on, float at)
        {
            var row = new Image[Lights];
            for (var i = 0; i < Lights; i++)
                Put(on, row[i] = hud.Box("Light", faint, Vector2.zero, Vector2.zero, new Vector2(Along + 4.5f + i * Step, at), new Vector2(9, 7)));
            return row;
        }

        static void Light(Image[] row, float share, int red)
        {
            var on = Mathf.RoundToInt(share * Lights);
            for (var i = 0; i < Lights; i++)
            {
                var c = i >= on ? faint : i >= red ? hot : sun;
                if (row[i].color != c)
                    row[i].color = c;
            }
        }

        /// <summary>Every frame.</summary>
        public void Show()
        {
            var car = Car.Mine && Car.Mine.Drive && Car.Mine.Seated ? Car.Mine : null;
            if (car != shown)
            {
                shown = car;
                panel.SetActive(car);
                boostPanel.SetActive(car && !car.Passenger && (car.Drive.HasTurbo || car.Drive.Sim));
                boostTitle.text = "TURBO";
                kmh = percent = -1;
                if (car)
                    name.text = $"{car.kind.name.ToUpperInvariant()}  /  {(car.kind.front > 0f ? "AWD" : "RWD")}";
            }
            if (!car)
                return;
            var d = car.Drive;
            var sim = d.Sim;
            var now = Mathf.RoundToInt(d.Velocity.magnitude * 3.6f);
            if (now != kmh)
                speed.text = (kmh = now).ToString();
            if (car.Passenger)
            {
                name.text = "PASSENGER  /  " + d.Model.ToUpperInvariant();
                gear.text = "PAX";
                brake.enabled = d.handbrake;
                Light(revs, d.Revs, 20);
                return;
            }
            var g = sim ? sim.Gear<0 ? "R" : sim.Gear==0 ? "N" : (sim.Manual ? "M" : "D")+sim.Gear :
                now <= 1 ? "N" : d.Speed < 0f ? "R" : d.Gear.ToString();
            if (gear.text != g)
                gear.text = g;
            if (brake.enabled != d.handbrake)
                brake.enabled = d.handbrake;
            Light(revs, d.Revs, 20);
            if (sim) {
                name.text = d.Model.ToUpperInvariant() + (d.Recorder.Active ? "   /   REC" : sim.Assist ? "" : "   /   RAW");
                boostTitle.text = sim.Club ? "TURBO" : sim.Stage2 ? "S14   /   2.5" : "S14   /   2.3";
                boost.color = sim.Nitrous > 0f ? sun : quiet;
                boost.text = sim.Club ? $"{sim.Boost:P0}    NOS  {sim.Bottle*8f:F1} s" : sim.Stage2 ?
                    $"{sim.Rpm:0} RPM   /   225 whp" : $"{sim.Rpm:0} RPM    /    270 PS";
                Light(blows, sim.Club ? sim.Boost : sim.Throttle, Lights);
                return;
            }
            if (!d.HasTurbo)
                return;
            var more = Mathf.RoundToInt(d.Boost * d.Setup.turboGain * 100f);
            if (more != percent)
            {
                percent = more;
                boost.text = more > 0 ? $"+{more}% POWER" : "Hold SHIFT + W";
                boost.color = more > 0 ? sun : quiet;
            }
            Light(blows, d.Boost, Lights);
        }
    }
}
