using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DeadSix
{
    // Local sightseeing session. Uses the City's own streets, physical scenery and
    // vehicles, without constructing an extraction roster or opening a raid.
    public sealed class FreeRoamGame : GameBase
    {
        static readonly string[] Roads = { "Harbor Road", "Mill Street", "Quarry Street", "Kiln Lane", "Grand Avenue" };
        const float MapSide = 864f;
        const string DriveKeys = "W S drive and brake     A D steer     SPACE handbrake     SHIFT turbo     V camera     E exit when stopped";
        const string WalkKeys = "WASD walk     SHIFT sprint     SPACE jump     E use driver door";
        const string Navigation = "M city map     F9 reset car     ESC pause";
        readonly List<JumpRamp> ramps = new List<JumpRamp>();
        DebugMenu tools;
        GameObject atlas;
        MapMarks marks;
        SearchDots dots;
        int entry;
        string driving, walking;
        bool showToolsHint, wasNight = true;
        public RoamWeather Climate { get; private set; }
        static readonly string[] WeatherNames={"Dry","Wet","Rain","Snow"};
        const string RedlineKeys = "W S drive / brake     A D steer     SPACE handbrake     SHIFT Club nitrous     V cockpit     C views     E exit\nB Classic / Club     U tune     G assists     L lights     F5 weather     T time     F1 tools     M map     F9 reset     ESC pause";

        public bool Ready => ready && player;
        public Car Vehicle { get; private set; }
        protected override float MapSize => CityMap.Wide;
        protected override Bounds Walkable => new Bounds(new Vector3(0,10,0), new Vector3(CityMap.Wide,60,400));
        protected override string[] Zombies => System.Array.Empty<string>();

        public static void Launch()
        {
            if (!Application.CanStreamedLevelBeLoaded("City"))
            {
                Debug.LogError("Free Roam needs the City scene.");
                return;
            }
            Net.Leave();
            wanted = typeof(FreeRoamGame);
            Loading.Go("City");
        }

        protected override IEnumerator Load()
        {
            var city = CityMap.Now ? CityMap.Now : new GameObject("City").AddComponent<CityMap>();
            yield return city.Load();
            if (!start) start = new GameObject("Start").transform;
            start.SetPositionAndRotation(city.start.at, Quaternion.Euler(0, city.start.yaw, 0));
            CityMap.Flat(true);
        }

        protected override void SetUp()
        {
            CityMap.Flat(false);
            player.view.cullingMask &= ~(1 << Layers.Ghosts);
            player.vitals.god = true;
            hud.Exploration();
            dots = SearchDots.Make(hud, player);
            map.Marking += Mark;
            Help();
        }

        protected override void WarmedUp()
        {
            player.guns.Carry("jericho");
            player.guns.stowed = true;
            OwnBody.Of(player).onFoot = true;
            player.gunView.enabled = false;
        }

        protected override void Begin()
        {
            Climate = gameObject.AddComponent<RoamWeather>();
            Climate.Bind(player.view);
            Physics.SyncTransforms();
            for (int i=0;i<RaidGame.waysIn.Length;i++)
                if (StartCar(CarKind.Redline,i)) return;
            hud.Big("FREE ROAM", "Choose another road with M.", 4f);
        }

        void Help()
        {
            showToolsHint = DebugMenu.Available;
            string second = "\n" + (showToolsHint ? "F1 developer tools     " : "") + Navigation;
            driving = DriveKeys + second;
            walking = WalkKeys + second;
        }

        protected override void Play(float dt)
        {
            if (DebugMenu.Unlock() is string words) { hud.Say(words); Menu(false); }
            if (DebugMenu.Available != showToolsHint) Help();
            if (Climate.Night != wasNight)
            {
                // the clock went past sunrise or sunset: the E30 turns its lights off or on
                wasNight = Climate.Night;
                if (Vehicle) Vehicle.Drive.Climate(Climate.Condition,wasNight,true);
            }
            hud.Help(Car.Mine ? (Car.Mine.Drive.Sim && showToolsHint ? RedlineKeys : Car.Mine.Drive.Sim ? Car.Keys : driving) : walking);
            if (DebugMenu.KeyPressed)
            {
                if (tools && tools.Open) Menu(false);
                else ShowTools();
                return;
            }
            if (Controls.Pressed(Key.M))
            {
                if (atlas && atlas.activeSelf) Menu(false);
                else ShowMap();
                return;
            }
            if (atlas && atlas.activeSelf) DrawMap();
            if (menu) return;
            if (Controls.Pressed(Key.F5)) Weather((Climate.Condition+1)%4);
            if (Controls.Pressed(Key.T)) TimeOfDay();
            if (Controls.Pressed(Key.F9) || (Vehicle && Vehicle.transform.position.y < -12f))
            {
                Travel(entry);
                return;
            }
            var car = Usable.InReach(player) as Car;
            dots.Show(car);
            hud.Prompt(car ? car.Prompt(player) : "");
            if (car && Controls.Use) car.Use(player);
        }

        // GameBase handles Escape. Keep map and tools mutually exclusive.
        protected override void Menu(bool open)
        {
            if (tools) tools.Show(false);
            if (atlas) atlas.SetActive(false);
            hud.Prompt("");
            base.Menu(open);
        }

        // Use the same entrance coordinates and wheel-clearance tests as the raid.
        // Check the full length of the car and the first six metres before moving it.
        static bool Spot(CarKind kind, int index, out Vector3 position, out float yaw)
        {
            var road = RaidGame.waysIn[index];
            var edge = new Vector3(road.x,0,road.z);
            var way = (new Vector3(road.toX,0,road.toZ)-edge).normalized;
            var right = Vector3.Cross(Vector3.up,way);
            yaw = Mathf.Atan2(way.x,way.z)*Mathf.Rad2Deg;
            var offsets = new[] { .25f*road.wide, 0, -.25f*road.wide };
            for (float distance=12;distance<40;distance+=3f)
                foreach (float offset in offsets)
                {
                    var at = edge + way*distance + right*offset;
                    if (RaidGame.Fits(kind.size,at+way*6,yaw,out _) && RaidGame.Fits(kind.size,at,yaw,out position))
                        return true;
                }
            position = default;
            return false;
        }

        bool StartCar(CarKind kind, int index)
        {
            if (!Ready || kind==null || index<0 || index>=RaidGame.waysIn.Length) return false;
            Physics.SyncTransforms();
            if (!Spot(kind,index,out var at,out float yaw)) return false;
            if (Car.Mine) Car.Mine.ThrowOut();
            if (Vehicle && Vehicle.kind != kind)
            {
                Vehicle.gameObject.SetActive(false);
                Destroy(Vehicle.gameObject);
                Vehicle = null;
            }
            if (!Vehicle) {
                Vehicle = Car.Make(kind,at,yaw,null,true);
                Vehicle.Drive.Climate(Climate.Condition,Climate.Night,true);
            }
            else Vehicle.Drive.Place(at,Quaternion.Euler(0,yaw,0));
            entry = index;
            Vehicle.StartIn(player);
            Physics.SyncTransforms();
            CityMap.Now.See(at);
            if (menu) Menu(false);
            hud.Big("FREE ROAM", Roads[entry/2] + "    /    " + Vehicle.Drive.Model, 2.5f);
            return true;
        }

        public bool Travel(int index)
        {
            if (StartCar(Vehicle ? Vehicle.kind : CarKind.Redline,index)) return true;
            if (hud) hud.Say("No clear space there. Choose another entrance.");
            return false;
        }

        public bool SelectCar(string id)
        {
            if (StartCar(CarKind.Get(id),entry)) return true;
            if (hud) hud.Say("No clear space for that car. Try another road.");
            return false;
        }

        void RedlineCar(Redline.PowerSpec spec)
        {
            if (!(Car.Mine && Car.Mine.kind == CarKind.Redline) && !StartCar(CarKind.Redline,entry)) {
                hud.Say("Choose another entrance on the map.");
                return;
            }
            Vehicle.Drive.Sim.SetSpec(spec);
            var sim = Vehicle.Drive.Sim;
            string engine = spec == Redline.PowerSpec.Stage2 ? "Falke tune   /   2.5 L   /   225 whp" :
                spec == Redline.PowerSpec.Club ? $"Turbo   /   {sim.Power}" : $"Naturally aspirated   /   {sim.Litres} L   /   {sim.Power}";
            hud.Big(Vehicle.Drive.Model.ToUpperInvariant(), engine, 2f);
            Menu(false);
        }

        void RedlineTune(bool factory)
        {
            if (Vehicle && Vehicle.Drive.Sim) Vehicle.Drive.Tune(factory);
            else { Redline.E30.FactoryChosen = factory; hud.Say(CarDrive.TuneName(factory) + " for the next E30"); }
            Menu(false);
        }

        void Weather(int condition)
        {
            Climate.SetCondition(condition);
            if (Vehicle) Vehicle.Drive.Climate(condition,Climate.Night,false);
            hud.Say(WeatherNames[condition] + (Vehicle && Vehicle.Drive.Sim ?
                $"    /    E30 grip {Vehicle.Drive.Sim.PavementGrip:P0}" : "    /    original handling"));
        }

        void TimeOfDay()
        {
            Climate.SetNight(!Climate.Night);
            hud.Say(Climate.Night ? "Night" : "Day");
        }

        /// <summary>The pause menu's own rows: the season, the weather, and the hour or a clock that runs.</summary>
        protected override void PauseRows(PauseMenu rows)
        {
            if (!Climate) return;
            rows.Pick("Season", () => RoamWeather.Seasons[Climate.Season], way =>
            {
                Climate.SetSeason((Climate.Season + way + 4) % 4);
                Weather(Climate.Usual);
            });
            rows.Pick("Weather", () => WeatherNames[Climate.Condition], way => Weather((Climate.Condition + way + 4) % 4));
            rows.Pick("Time of day", () => Climate.TimeLabel, way => Climate.SetTime((Climate.TimeChoice + way + 5) % 5));
            // ours, or the one his maker gave it: see Redline.E30.Factory
            if (Vehicle && Vehicle.Drive.Sim)
                rows.Pick("E30 tune", () => CarDrive.TuneName(Vehicle.Drive.Sim.Factory), way => Vehicle.Drive.Tune(!Vehicle.Drive.Sim.Factory, false));
        }

        void ShowTools()
        {
            if (!DebugMenu.Available) return;
            if (!tools)
            {
                tools = DebugMenu.Create(() => Vehicle ? $"{Vehicle.Drive.Model}    /    {Vehicle.Drive.Velocity.magnitude*3.6f:0} km/h    /    {ramps.Count} ramps\n{WeatherNames[Climate.Condition]}    /    {(Climate.Night ? "Night" : "Day")}" : "Free Roam", () => {});
                tools.Category("Cars");
                tools.Section("Redline   /   B for Classic and Club");
                tools.Row(("E30 Classic",()=>RedlineCar(Redline.PowerSpec.Classic)),
                    ("E30 Stage 2",()=>RedlineCar(Redline.PowerSpec.Stage2)),
                    ("E30 Club",()=>RedlineCar(Redline.PowerSpec.Club)));
                tools.Row(("Redline tune",()=>RedlineTune(true)),("Dead Six tune  (U)",()=>RedlineTune(false)));
                tools.Row(("Falke E3",()=>SelectCar("falke")),("Kaze S5",()=>SelectCar("kaze")),("Hoshi RS9",()=>SelectCar("hoshi")));
                tools.Row(("Reset car  (F9)", () => Travel(entry)),("City map  (M)", ShowMap));
                tools.Category("Travel");
                tools.Section("Travel to a street");
                for (int i=0;i<Roads.Length;i++)
                {
                    int index=i*2;
                    tools.Row((Roads[i],() => Travel(index)),("Other end",() => Travel(index+1)));
                }
                tools.Category("Weather");
                tools.Section("Weather   /   E30 tire grip");
                tools.Row(("Dry",()=>Weather(0)),("Wet",()=>Weather(1)),("Rain",()=>Weather(2)),("Snow",()=>Weather(3)));
                tools.Row(("Day / night    T",TimeOfDay),("Lights    L",()=> { if (Vehicle && Vehicle.Drive.Sim) Vehicle.Drive.Coachwork.Lights = !Vehicle.Drive.Coachwork.Lights; else hud.Say("Select an E30 for light controls."); }));
                tools.Category("Stunts");
                tools.Section("Stunts");
                tools.Row(("Add ramp ahead", AddRamp),("Clear ramps", ClearRamps));
                tools.Slide("Game speed",.25f,1f,()=>Speed,v=>Speed=v,v=>v.ToString("0.00")+"x");
                tools.Category("E30");
                tools.Section("E30   /   J manual    [ ] gears    Ctrl clutch");
                tools.Row(("Record / stop    F2",()=>{if (Vehicle && Vehicle.Drive.Sim) Vehicle.Drive.ToggleLog();else hud.Say("Select an E30 to record.");}),
                    ("Mark corner    F4",()=>{if (Vehicle && Vehicle.Drive.Sim && Vehicle.Drive.Recorder.Active) {Vehicle.Drive.Recorder.Mark();hud.Say("Corner marked");}else hud.Say("Start recording the E30 first.");}));
                tools.Category("Player");
                DebugTools.You(tools, this, player, false);
                DebugTools.Models(tools, player);
                DebugTools.Graphics(tools);
                DebugTools.Tuning(tools, hud.Say);
                tools.Close("Close  (F1)",()=>Menu(false));
            }
            Menu(true);
            tools.Show(true);
        }

        void AddRamp()
        {
            if (ramps.Count >= 16) { hud.Say("Clear some ramps first."); return; }
            var origin = Car.Mine ? Car.Mine.transform : player.transform;
            float yaw = origin.eulerAngles.y;
            var forward = Quaternion.Euler(0,yaw,0)*Vector3.forward;
            for (float d=13; d<=25; d+=3)
            {
                if (!RaidGame.Fits(JumpRamp.size,origin.position+forward*d,yaw,out var at,.2f) ||
                    !Bot.Clear(origin.position+Vector3.up*1.4f,at+Vector3.up*1.35f)) continue;
                ramps.Add(JumpRamp.Make(at,yaw));
                Physics.SyncTransforms();
                Menu(false);
                hud.Say("Jump ramp placed ahead.");
                return;
            }
            hud.Say("No room for a ramp. Face down an open street.");
        }

        void ClearRamps()
        {
            foreach (var ramp in ramps) if (ramp) Destroy(ramp.gameObject);
            ramps.Clear();
        }

        void Mark(Minimap small)
        {
            foreach (var place in CityMap.Now.places) small.Place(place,RaidGame.MapIcon(place),place.at);
            if (Vehicle && !Car.Mine) small.Car(Vehicle.transform.position,MenuScreen.gold);
        }

        Vector2 At(Vector3 point) => new Vector2(point.x-map.Center.x,point.z-map.Center.z)*(MapSide/map.Metres);

        void ShowMap()
        {
            if (!atlas) MakeMap();
            Menu(true);
            atlas.SetActive(true);
            DrawMap();
        }

        void MakeMap()
        {
            atlas = Ui.Canvas("Free roam map",12).gameObject;
            var sheet = Ui.Sheet(Ui.Dim(atlas.transform,.72f),MapSide+352,MapSide+48);
            var paper = new GameObject("City",typeof(RawImage)).GetComponent<RawImage>();
            paper.transform.SetParent(sheet,false);
            paper.texture = map.Picture;
            paper.color = new Color(1.6f,1.6f,1.6f);
            paper.raycastTarget=false;
            paper.rectTransform.anchoredPosition = new Vector2(-152,0);
            paper.rectTransform.sizeDelta = Vector2.one*MapSide;
            foreach (var p in CityMap.Now.places)
            {
                var icon = hud.Icon(RaidGame.MapIcon(p),new Vector2(.5f,.5f),Vector2.zero,21);
                icon.transform.SetParent(paper.transform,false);
                icon.rectTransform.anchoredPosition = At(p.at);
            }
            var ink = new GameObject("Positions",typeof(CanvasRenderer),typeof(MapMarks));
            ink.transform.SetParent(paper.transform,false);
            marks = ink.GetComponent<MapMarks>();
            marks.raycastTarget=false;
            marks.rectTransform.sizeDelta=Vector2.zero;
            const float x=MapSide+48;
            Ui.Words(sheet,"THE TRENCHES",x,26,276,36,MenuScreen.white,true);
            Ui.Words(sheet,"FREE ROAM",x,80,276,23,MenuScreen.gold,true);
            Ui.Note(sheet,"Select an entrance to drive from that street.",x,128,277,84,21);
            for (int i=0;i<Roads.Length;i++)
            {
                int index=i*2;
                float y=222+110*i;
                Ui.Words(sheet,Roads[i],x,y,268,22,MenuScreen.white,true);
                Ui.Button(sheet,i<3?"East":"South",x,y+35,130,52,Style.plain,()=>Travel(index));
                Ui.Button(sheet,i<3?"West":"North",x+140,y+35,130,52,Style.plain,()=>Travel(index+1));
            }
            Ui.Button(sheet,"Back   (M)",x,827,270,58,Style.main,()=>Menu(false));
        }

        void DrawMap()
        {
            marks.Clear();
            if (Vehicle && !Car.Mine) marks.Car(At(Vehicle.transform.position),14,MenuScreen.gold);
            var at=At(player.transform.position);
            float yaw=player.transform.eulerAngles.y*Mathf.Deg2Rad;
            marks.Arrow(at,yaw,17,Color.black);
            marks.Arrow(at,yaw,13,MenuScreen.gold);
            marks.SetVerticesDirty();
        }
    }
}
