using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace DeadSix
{
    /// <summary>
    /// The screen in a raid: the clock, the ways out, what you're busy with, your bag (Tab), the map (M), body cam footage (B),
    /// a cop telling you to stop, and how it all ended.
    /// </summary>
    public class RaidHud : PvpHud
    {
        static readonly Color police = new Color(0.45f, 0.65f, 1f), alarm = new Color(1f, 0.4f, 0.3f), good = new Color(0.45f, 0.95f, 0.55f), bad = new Color(1f, 0.42f, 0.36f);
        static readonly Vector2 top = new Vector2(0.5f, 1f), middle = new Vector2(0.5f, 0.5f), topLeft = new Vector2(0, 1), bottomRight = new Vector2(1, 0);

        /// <summary>For the pause screen.</summary>
        public const string Rules = "Sell your loot at Gold & Pawn, then get to green smoke: a helicopter comes and pulls you out. Die and everything you carry is gone.\nArrested: the loot is gone, but you keep your guns, armor and backpack.";

        static readonly (string, string)[] how =
        {
            ("Go in", "Pack at home, then go into The Trenches with your squad of three. Everybody else in there is after the same loot."),
            ("Loot", "A small white dot shows what you can search when you're close to it: press E. Tab opens your bag, and M the map. Click on the map to place a waypoint: your squad sees it in your color, in the city too. Click it again and it's gone. Click a name in the list beside the map, and your waypoint goes to the nearest place of that kind."),
            ("Safes", "The small light on a safe shows the key it needs. Green keys lie in drawers, tills and bags, purple keys in green safes, gold keys in purple ones. An orange light needs a drill: the trader sells them, and some lie on workbenches. It takes a minute, and everybody hears it."),
            ("The bank", "Its front doors are always locked, and there's no other way in. Only C4 opens them, and you hardly ever find any. Plant it with E and get well back: it goes off after 30 seconds. The vault inside still takes a bank vault drill."),
            ("Tickets", "You find lottery tickets now and then, not in first aid cabinets. Right click one in your bag to scratch it. A winner is worth money once you get it out."),
            ("Get out", "Walk into green smoke and a helicopter comes. After 20 seconds its rope is down: hold on to it with E, and it pulls you up. On the rope you can still be shot. Once you sit inside and its doors are shut nothing can happen to you any more, and everything you carry is yours."),
            ("Sell", "Only Gold & Pawn in The Trenches buys what you find: it's on the map. Press E at its counter. You're paid in cash, in your bag, and the raid goes on around you meanwhile. Cash becomes your money once you're out. Die on the way and whoever finds you takes it. What you bring home unsold waits in your stash until you carry it back in."),
            ("The other way out", "There are hidden hatches in the back alleys. They only show on the small map, and only when you're close. C4 opens one in seconds. Climb down and you're out, without waiting."),
            ("Go down", "Without health you go down on hands and knees. You can crawl, and a squadmate can help you up with E, which takes 7 seconds. After a minute you bleed out. If you're wanted, a cop can arrest you there."),
            ("Die", "Everything you're carrying is gone, and somebody else can take it from your body."),
            ("The police", "Rob something or shoot somebody and you're wanted. When a cop tells you to stop, press X for hands up. You lose the loot, but keep your guns, armor, backpack and pocket ammo."),
            ("Body cam", "Kill somebody and the map shows the way they came and where their squad was. Press B to see it through their camera."),
            ("Be a cop", "Choose it at the door. Press X to order wanted people to stop, then arrest them with E: with their hands up, or on the ground after you shot them. Arrests pay best. If you die, you're back after 10 seconds, then 30, then 45. A kill or an arrest makes it 10 again."),
        };

        RaidGame Raid => (RaidGame)game;
        Transform screens;
        BodyCam cam;
        Text wanted, loot, heal, tip, jobWords;
        readonly List<Text> ways = new List<Text>();
        GameObject job, order, down;
        Image jobBar, orderBar, downBar, giveBar;
        Text downWords;
        float orderLeft, heliPart;
        BagScreen bag;
        ScratchTicket ticket;
        Transform mapSheet, result;
        MapMarks marks;
        RectTransform sign;                              // says what the mouse is on, on the big map
        Text signWords, keys;
        readonly List<Text> mapNames = new List<Text>();
        readonly List<(Vector2 at, Text words, string name, Color color)> mapList = new List<(Vector2, Text, string, Color)>();    // what the pictures mean, beside the map. at: its picture, from the middle of the map

        public bool Bag => bag;
        public bool MapOpen => mapSheet;
        public bool Scratching => ticket;
        protected override bool HasTable => false;

        public override void Build(Hud hud, PvpGame game)
        {
            base.Build(hud, game);
            screens = Ui.Canvas("Raid screens", 5);
            wanted = hud.Words("Wanted", 22, TextAnchor.MiddleCenter, top, new Vector2(0, -62), new Vector2(400, 30));
            loot = hud.Words("Carrying", 24, TextAnchor.LowerLeft, Vector2.zero, new Vector2(40, 104), new Vector2(500, 34));
            loot.color = MenuScreen.gold;
            heal = hud.Words("Heal", 20, TextAnchor.LowerLeft, Vector2.zero, new Vector2(40, 76), new Vector2(500, 28));
            heal.color = new Color(0.6f, 0.95f, 0.68f);
            tip = hud.Words("Keys", 18, TextAnchor.LowerRight, bottomRight, new Vector2(-40, 140), new Vector2(800, 28));

            var back = hud.Box("Job", new Color(0.04f, 0.05f, 0.07f, 0.8f), middle, middle, new Vector2(0, -130), new Vector2(340, 62));
            job = back.gameObject;
            jobWords = In(back, "", 22, 12);
            jobBar = Bar(back, MenuScreen.gold);
            back = hud.Box("Order", new Color(0.06f, 0.12f, 0.30f, 0.92f), top, top, new Vector2(0, -300), new Vector2(700, 150));
            order = back.gameObject;
            In(back, "POLICE! HANDS UP!", 44, 38);
            In(back, "Press X to surrender. You lose the loot, but keep your guns and armor.", 20, -14);
            orderBar = Bar(back, new Color(1f, 0.35f, 0.25f));
            back = hud.Box("Down", new Color(0.20f, 0.03f, 0.03f, 0.9f), middle, middle, new Vector2(0, -230), new Vector2(620, 128));
            down = back.gameObject;
            In(back, "YOU'RE DOWN", 38, 32);
            downWords = In(back, "", 20, -12);
            downWords.rectTransform.sizeDelta = new Vector2(600, 56);
            downBar = Bar(back, new Color(1f, 0.35f, 0.25f));
            giveBar = Bar(back, Color.white);
            down.SetActive(false);
            job.SetActive(false);
            order.SetActive(false);
            cam = BodyCam.Make(hud, Raid);
        }

        /// <summary>A line in the middle of a panel.</summary>
        Text In(Image panel, string words, int size, float y)
        {
            var t = hud.Words("Words", size, TextAnchor.MiddleCenter, middle, new Vector2(0, y), new Vector2(panel.rectTransform.sizeDelta.x, size * 1.6f));
            t.transform.SetParent(panel.transform, false);
            t.text = words;
            return t;
        }

        /// <summary>At the bottom of a panel. Its width says how far along it is, see Fill.</summary>
        Image Bar(Image panel, Color color)
        {
            Image Strip(Color c)
            {
                var i = hud.Box("Bar", c, Vector2.zero, Vector2.zero, new Vector2(16, 16), new Vector2(panel.rectTransform.sizeDelta.x - 32, 8));
                i.transform.SetParent(panel.transform, false);
                i.rectTransform.pivot = new Vector2(0, 0.5f);
                i.rectTransform.anchoredPosition = new Vector2(16, 16);
                return i;
            }
            Strip(new Color(1, 1, 1, 0.15f));
            return Strip(color);
        }

        static void Fill(Image bar, float part) =>
            bar.rectTransform.sizeDelta = new Vector2((((RectTransform)bar.transform.parent).sizeDelta.x - 32) * Mathf.Clamp01(part), 8);

        protected override void Scores() { }
        public override void Refresh() { }

        // ================================================================= every frame
        protected override void Update()
        {
            base.Update();
            if (!Raid.running)
                clock.text = "";
            var inside = Raid.Inside;
            foreach (var t in ways.Append(wanted).Append(loot).Append(heal).Append(tip))
                t.enabled = inside;
            orderLeft -= Time.deltaTime;
            order.SetActive(inside && orderLeft > 0f && !Raid.handsUp && !Raid.downed);
            down.SetActive(inside && Raid.downed);
            Fill(orderBar, orderLeft / RaidBot.OrderTime);
            var heli = inside ? Raid.HeliNews(out heliPart) : "";
            job.SetActive(inside && (heli != "" || Raid.job != null));
            DrawMap();
            CloseWhenEmpty();
            if (!inside)
                return;
            if (Raid.job != null)
            {
                jobWords.text = Raid.job.words;
                Fill(jobBar, Raid.job.t / Raid.job.time);
            }
            else if (heli != "")
            {
                jobWords.text = heli;
                Fill(jobBar, heliPart);
            }
            if (Raid.downed)
            {
                downWords.text = $"{(Raid.HelpAround ? "Crawl to your squad, they can help you up" : "Nobody can help you up")}     {Mathf.CeilToInt(Raid.bleeds)} s\nHold X to give up";
                Fill(downBar, Raid.bleeds / RaidGame.BleedOut);
                Fill(giveBar, Raid.GivingIn);
            }
            var hot = ((Raider)Raid.Me).Is(Raider.Wanted);
            wanted.text = Raid.cop ? "ON DUTY" : hot ? "WANTED" : "Not wanted";
            wanted.color = Raid.cop ? police : hot ? alarm : new Color(1, 1, 1, 0.5f);
            loot.text = Raid.cop ? "Pay  " + Ui.Money(Raid.pay) : "Carrying  " + Ui.Money(Items.Total(Raid.kit.Everything));
            var best = Raid.You.vitals.health < Raid.You.vitals.Most - 1f ? Raid.BestHeal() : null;
            heal.text = best == null ? "" : $"[H] {Items.Title(best)}  \u00d7{Raid.kit.Count(best)}";
            tip.text = "[Tab] Bag     [M] Map" + (Raid.cop ? "     [X] Order to stop" : hot && !Raid.downed ? "     [X] Hands up" : "") +
                (Raid.route != null ? $"     [B] Body cam  {Mathf.CeilToInt(Raid.route.left)}" : "");
            Ways();
        }

        /// <summary>The open exits: which way to turn, and how far.</summary>
        void Ways()
        {
            const string arrows = "\u2191\u2197\u2192\u2198\u2193\u2199\u2190\u2196";
            while (ways.Count < Raid.exits.Count)
            {
                var t = hud.Words("Exit", 20, TextAnchor.UpperLeft, topLeft, new Vector2(40, -64 - ways.Count * 27), new Vector2(500, 28));
                t.color = Color.Lerp(ExitZone.green, Color.white, 0.25f);
                ways.Add(t);
            }
            var you = Raid.You.transform;
            for (var i = 0; i < ways.Count; i++)
            {
                if (i >= Raid.exits.Count)
                {
                    ways[i].text = "";
                    continue;
                }
                var to = Raid.exits[i].transform.position - you.position;
                to.y = 0f;
                var turn = Mathf.DeltaAngle(you.eulerAngles.y, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
                ways[i].text = $"{arrows[(Mathf.RoundToInt(turn / 45f) + 8) % 8]}  {Raid.exits[i].title}  {to.magnitude:0} m";
            }
        }

        public void ShowOrder(float seconds) => orderLeft = seconds;

        // ================================================================= the bag, the map and the body cam
        public void CloseAll()
        {
            PutTicketAway();
            if (ticket)
                Destroy(ticket.gameObject);
            ticket = null;
            if (bag)
                Destroy(bag.gameObject);
            if (pawn)
                Destroy(pawn.gameObject);
            pawn = null;
            if (mapSheet)
                Destroy(mapSheet.gameObject);
            bag = null;
            mapSheet = null;
            mapNames.Clear();
            mapList.Clear();
        }

        ShopScreen pawn;

        /// <summary>The pawn shop buys what you carry. Money there's no room for lands at your feet.</summary>
        public void OpenPawn() => pawn = ShopScreen.OpenPawn(screens, Raid.kit, rolls =>
        {
            foreach (var roll in rolls)
                Raid.Drop(roll);
            hud.Big("", "Your inventory is full: the money is on the ground in front of you", 5f, MenuScreen.gold);
        }, Raid.CloseMenu);

        /// <summary>b: the container next to it, or null.</summary>
        public void OpenBag(LootBox b)
        {
            (closes, heard, closeIn) = (b && !b.empty, false, Closes);
            bag = BagScreen.Open(screens, Raid.kit, b ? new BoxSide(Raid, b) : new Ground(Raid), s =>
            {
                s.keepAGun = true;
                s.searching = b && !b.searched;
                s.use = id =>
                {
                    Raid.CloseMenu();
                    Raid.Heal(id);
                };
                s.scratch = _ => Raid.Scratch();
            });
            if (b)
                b.searched = true;
        }

        public void OpenTicket() => ticket = ScratchTicket.Open(screens, () => Raid.kit.Count("ticket"), () => Raid.kit.Take("ticket", 1) > 0, prize =>
        {
            var s = new Stack { id = Tickets.Winner, n = 1, mag = prize };
            if (Raid.kit.Add(s) == 0)
                return;
            Raid.Drop(s);
            hud.Big("", "Your inventory is full: the winning ticket is on the ground in front of you", 5f, MenuScreen.gold);
        }, Raid.CloseMenu);

        /// <summary>Before anything happens to what you carry: the ticket you're scratching counts too.</summary>
        public void PutTicketAway()
        {
            if (ticket && ticket.PutAway() is var prize && prize > 0)
                hud.Big("", $"Your lottery ticket won {Ui.Money(prize)}", 4f, MenuScreen.gold);
        }

        public void NoRoom()
        {
            if (bag)
                bag.Full();
            else
                hud.Big("", "Your inventory is full", 2f);
        }

        public void BoxChanged(LootBox b)
        {
            if (!bag || Raid.lookingIn != b)
                return;
            bag.Refresh();
            if (closes && !heard && b.stacks.Count == 0)
                hud.Big("", "Nothing in " + RaidGame.The(b), 1.5f);
            heard = true;
        }

        const float Closes = 0.35f;                     // seconds, so you see the last thing go
        bool closes, heard;                             // it closes by itself, unless you knew it was empty when you opened it; and the host said what's in it
        float closeIn;

        /// <summary>Nothing left in there: back to the game. If something is put back meanwhile, it stays open.</summary>
        void CloseWhenEmpty()
        {
            if (!bag || !closes || !heard || !Raid.lookingIn || Raid.lookingIn.stacks.Count > 0 || ItemSlot.Dragging)
                closeIn = Closes;
            else if ((closeIn -= Time.unscaledDeltaTime) <= 0f)
                Raid.CloseMenu();
        }

        const float Side = 860f, Icon = 32f, Pin = 10f, CarSign = 13f; // of the big map, on the screen

        public void OpenMap()
        {
            mapSheet = Ui.Dim(screens, 0.15f);          // you may be walking, so you have to see where
            const float List = 270f, Line = 32f;
            var sheet = Ui.Sheet(mapSheet, Side + 40 + List, Side + 74);
            var paper = new GameObject("Map", typeof(RawImage)).GetComponent<RawImage>();
            paper.transform.SetParent(sheet, false);
            paper.texture = Raid.Map.Picture;
            paper.color = new Color(1.6f, 1.6f, 1.6f);
            paper.raycastTarget = false;
            var r = paper.rectTransform;
            r.anchorMin = r.anchorMax = r.pivot = middle;
            r.anchoredPosition = new Vector2(-List * 0.5f, 17);
            r.sizeDelta = Vector2.one * Side;
            foreach (var p in CityMap.Now.places)
                Picture(paper.transform, p).anchoredPosition = new Vector2(p.at.x - Raid.Map.Center.x, p.at.z - Raid.Map.Center.z) * (Side / Raid.Map.Metres);
            // what they mean, in the order of the places: the big ones first
            Ui.Words(sheet, "THE TRENCHES", Side + 38, 14, List - 30, 26, MenuScreen.gold, true);
            var y = 56f;
            foreach (var p in CityMap.Now.places.GroupBy(p => p.name).Select(g => g.First()))
            {
                var i = Picture(sheet, p);
                i.anchorMin = i.anchorMax = new Vector2(0, 1);
                i.anchoredPosition = new Vector2(Side + 54, -y - Line * 0.5f);
                var words = Ui.Words(sheet, p.needs, Side + 80, y + 3, List - 80, 18);
                mapList.Add((new Vector2(Side * 0.5f + 34f, Side * 0.5f + 20f - y - Line * 0.5f), words, p.name, words.color));       // the map is 17 above the middle of the sheet, and the list's width to the left
                y += Line;
            }
            RectTransform Picture(Transform on, CityFile.Mark p)
            {
                var i = hud.Icon(RaidGame.MapIcon(p), middle, Vector2.zero, Icon);
                i.transform.SetParent(on, false);
                return i.rectTransform;
            }
            var go = new GameObject("Marks", typeof(CanvasRenderer), typeof(MapMarks));
            go.transform.SetParent(paper.transform, false);
            marks = go.GetComponent<MapMarks>();
            marks.raycastTarget = false;
            marks.rectTransform.sizeDelta = Vector2.zero;
            var box = Style.Round(MenuScreen.Box(paper.transform, 0, 0, 0, 34, new Color(0.03f, 0.04f, 0.05f, 0.95f)), 6f);
            box.raycastTarget = false;
            box.name = "Sign";
            sign = box.rectTransform;
            sign.anchorMin = sign.anchorMax = middle;
            signWords = Ui.Words(sign, "", 0, 3, 400, 18, null, true);
            keys = Ui.Words(sheet, "", 20, Side + 38, Side + List - 10, 18, MenuScreen.dim);
            keys.supportRichText = true;
        }

        Vector2 At(Vector3 p) => new Vector2(p.x - Raid.Map.Center.x, p.z - Raid.Map.Center.z) * (Side / Raid.Map.Metres);

        /// <summary>The name of the place under the mouse, next to it.</summary>
        void NameWhatYouPointAt()
        {
            Vector2 mouse = sign.parent.InverseTransformPoint(UnityEngine.InputSystem.Mouse.current?.position.ReadValue() ?? Vector2.zero);
            var on = CityMap.Now.places.OrderBy(p => (At(p.at) - mouse).sqrMagnitude).First();
            var car = Raid.MyCar && (At(Raid.MyCar.transform.position) - mouse).magnitude < CarSign * 1.2f;       // it's on top of the places
            var there = car || (At(on.at) - mouse).magnitude < Icon * 0.6f;
            sign.gameObject.SetActive(there);
            if (!there)
                return;
            sign.SetAsLastSibling();                     // over names that came later
            signWords.text = car ? "Your car" : on.needs;
            var wide = signWords.preferredWidth + 24f;
            sign.sizeDelta = new Vector2(wide, sign.sizeDelta.y);
            signWords.rectTransform.anchoredPosition = new Vector2(12, signWords.rectTransform.anchoredPosition.y);
            var left = mouse.x + 18f + wide > Side * 0.5f;
            sign.pivot = new Vector2(left ? 1f : 0f, 0.5f);
            sign.anchoredPosition = mouse + new Vector2(left ? -14f : 18f, 0);
        }

        /// <summary>A click with the left button or the wheel puts your waypoint there. On the one you have: it's gone.</summary>
        void PlaceWaypoint()
        {
            var m = UnityEngine.InputSystem.Mouse.current;
            if (m == null || !m.leftButton.wasPressedThisFrame && !m.middleButton.wasPressedThisFrame)
                return;
            Vector2 mouse = sign.parent.InverseTransformPoint(m.position.ReadValue());
            if (Mathf.Max(Mathf.Abs(mouse.x), Mathf.Abs(mouse.y)) > Side * 0.5f)
                return;
            Sfx.Play("ui_click", -8f);
            if (Raid.MyMark is Vector3 old && (At(old) + new Vector2(0, Pin) - mouse).magnitude < Pin * 2f)
                Raid.PlaceMark(null);
            else
                Raid.PlaceMark(Raid.Map.Center + new Vector3(mouse.x, 0, mouse.y) * (Raid.Map.Metres / Side));
        }

        const float ListWide = 240f, ListLine = 32f;    // of a line in the list beside the map, from the left of its picture

        /// <summary>The line of the list beside the map that the mouse is on, or -1.</summary>
        int ListLineAt(Vector2 screenPoint)
        {
            Vector2 on = sign.parent.InverseTransformPoint(screenPoint);
            for (var i = 0; i < mapList.Count; i++)
            {
                var mouse = on - mapList[i].at;
                if (mouse.x > -ListLine * 0.5f && mouse.x < ListWide - ListLine * 0.5f && Mathf.Abs(mouse.y) < ListLine * 0.5f)
                    return i;
            }
            return -1;
        }

        /// <summary>
        /// The list beside the map: the line under the mouse lights up, and a click with the left button on it puts your waypoint
        /// on the nearest place of that kind, from where you stand. Again on the same one: it's gone, like on the map itself.
        /// </summary>
        void PickFromList()
        {
            var m = UnityEngine.InputSystem.Mouse.current;
            var on = m == null ? -1 : ListLineAt(m.position.ReadValue());
            for (var i = 0; i < mapList.Count; i++)
                mapList[i].words.color = i == on && Raid.Inside ? MenuScreen.gold : mapList[i].color;
            if (on < 0 || !Raid.Inside || !m.leftButton.wasPressedThisFrame)
                return;
            float Far(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
            var you = Raid.You.transform.position;
            var near = CityMap.Now.places.Where(p => p.name == mapList[on].name).OrderBy(p => Far(p.at, you)).First();
            Sfx.Play("ui_click", -8f);
            Raid.PlaceMark(Raid.MyMark is Vector3 old && Far(old, near.at) < 1f ? (Vector3?)null : near.at);
        }

        /// <summary>The line below the map: who has which color.</summary>
        string Colors()
        {
            var squad = Raid.fighters.Where(f => Raid.Me != null && f.team == Raid.Me.team && (f.alive || f == Raid.Me))
                .OrderBy(f => f == Raid.Me ? 0 : 1).Select(f => $"<color=#{ColorUtility.ToHtmlStringRGB(Raid.MateColor(f))}>{(f == Raid.Me ? "You" : f.name)}</color>");
            return $"Click: waypoint     Click a name: the nearest one     {string.Join("  ", squad)}     Green: exits     Red: body cam{(Raid.cop ? "     Orange: alarm" : "")}";
        }

        void DrawMap()
        {
            if (!mapSheet)
                return;
            if (Raid.Inside)
                PlaceWaypoint();
            PickFromList();
            NameWhatYouPointAt();
            keys.text = Colors();
            var used = 0;
            void Name(Vector3 p, string words, Color color)
            {
                marks.Disc(At(p), 11f, new Color(0, 0, 0, 0.6f));
                marks.Disc(At(p), 8f, color);
                if (used == mapNames.Count)
                {
                    var t = hud.Words("Map name", 20, TextAnchor.MiddleCenter, middle, Vector2.zero, new Vector2(260, 28));
                    t.transform.SetParent(marks.transform.parent, false);
                    mapNames.Add(t);
                }
                var name = mapNames[used++];
                name.text = words;
                name.color = Color.Lerp(color, Color.white, 0.4f);
                var room = Side * 0.5f - words.Length * 5f - 8f;             // a gate at the edge: its name stays on the map
                name.rectTransform.anchoredPosition = new Vector2(Mathf.Clamp(At(p).x, -room, room), At(p).y + 24f);
            }
            marks.Clear();
            if (Raid.route != null)
            {
                var way = Raid.route.list[0].at;
                for (var i = 1; i < way.Length; i++)
                    marks.Line(At(way[i - 1]), At(way[i]), 4f, new Color(1f, 0.35f, 0.2f, 0.25f + 0.75f * i / way.Length));
                foreach (var who in Raid.route.list.Skip(1))
                    Name(who.at[who.at.Length - 1], who.name, new Color(1f, 0.35f, 0.25f));
            }
            foreach (var e in Raid.exits)
                Name(e.transform.position, e.title, ExitZone.green);
            if (Raid.callAt is Vector3 call)
                Name(call, "Alarm", new Color(1f, 0.7f, 0.2f));
            foreach (var f in Raid.fighters)
                if (f != Raid.Me && Raid.Me != null && f.team == Raid.Me.team && f.alive && f.body)
                    marks.Arrow(At(f.At), f.body.now.yaw * Mathf.Deg2Rad, 10f, Raid.MateColor(f));
            marks.Arrow(At(Raid.You.transform.position), Raid.You.transform.eulerAngles.y * Mathf.Deg2Rad, 14f, Color.black);
            marks.Arrow(At(Raid.You.transform.position), Raid.You.transform.eulerAngles.y * Mathf.Deg2Rad, 12f, Raid.Me != null ? Raid.MateColor(Raid.Me) : Color.white);
            foreach (var (who, at) in Raid.Marks)
                marks.Pin(At(at), Pin, Raid.MateColor(who));
            if (Raid.MyCar && Raid.Me != null)
                marks.Car(At(Raid.MyCar.transform.position), CarSign, Raid.MateColor(Raid.Me));
            marks.SetVerticesDirty();
        }

        public void NewFootage()
        {
            cam.Stop();
            if (Raid.route == null)
                return;
            Sfx.Play("power_drop", -12f, 1.4f);
            var mates = Raid.route.list.Count - 1;
            Line($"Body cam: {Raid.route.list[0].name} came this way.{(mates > 0 ? $" {mates} more in the squad" : "")}");
        }

        /// <summary>False if you weren't watching any.</summary>
        public bool StopFootage()
        {
            var was = cam.Playing;
            cam.Stop();
            return was;
        }

        public void ToggleFootage()
        {
            if (cam.Playing)
                cam.Stop();
            else if (Raid.route != null)
                cam.Play(Raid.route);
        }

        // ================================================================= the end, and help
        /// <summary>How the mode works, over whatever is on the canvas.</summary>
        public static void Help(Transform canvas, Action closed)
        {
            const float Wide = 1240f, Row = 80f;
            var all = Ui.Dim(canvas, 0.72f);
            var sheet = Ui.Sheet(all, Wide, 110 + how.Length * Row);
            Ui.Words(sheet, "HOW IT WORKS", Ui.Edge, 16, 600, 36, null, true);
            for (var i = 0; i < how.Length; i++)
            {
                Ui.Words(sheet, how[i].Item1, Ui.Edge, 76 + i * Row, 150, 22, MenuScreen.gold, true);
                Ui.Note(sheet, how[i].Item2, 180, 80 + i * Row, Wide - 210, 76, 19);
            }
            Ui.Button(sheet, "Got it", Wide - Ui.Edge - 200, 20, 200, 48, Style.main, () =>
            {
                Destroy(all.gameObject);
                closed?.Invoke();
            });
        }

        public void ShowResult(int found)
        {
            cam.Stop();
            var by = Raid.byWhom;
            var (title, color, words) = Raid.how switch
            {
                "left" => ("YOU GOT OUT", good, $"Through: {by}. Everything you carried is yours."),
                "lost" => ("RAID OVER", good, $"{by}. You keep everything you carried."),
                "shift" => ("SHIFT OVER", police, "Good work, officer."),
                "arrested" => ("ARRESTED", police, $"By {by}. The loot is gone, but your guns, armor, backpack and pocket ammo are still yours."),
                "lockdown" => ("LOCKED DOWN", police, "Time ran out and the police arrested everybody. The loot is gone, but you keep your gear."),
                "died" => ("KILLED" + (by != "" ? " BY " + by.ToUpperInvariant() : ""), bad, "Everything you carried stays in The Trenches."),
                _ => ("YOU GAVE UP", bad, "Everything you carried stays in The Trenches."),
            };
            result = Ui.Dim(screens, 0.8f);
            var gotOut = Raid.how == "left" || Raid.how == "lost";
            var things = Raid.cop ? new List<Stack>() : gotOut ? Raid.carriedOut ?? Raid.kit.Loot : Raid.seized;
            if (gotOut && Raid.banked > 0)
                words += $" The {Ui.Money(Raid.banked)} in cash is in your money now.";
            const int across = 10;
            var rows = Mathf.Min((things.Count + across - 1) / across, 3);
            var sheet = Ui.Sheet(result, 880, 330 + rows * (ItemSlot.Size + ItemSlot.Gap) + (rows > 0 ? 36 : 0) + (Raid.OthersInside ? 66 : 0));
            Ui.Words(sheet, title, Ui.Edge, 18, 830, 42, color, true);
            Ui.Note(sheet, words, Ui.Edge, 88, 830, 56);
            var y = 146f;
            if (Raid.cop)
                Ui.Words(sheet, "Pay   " + Ui.Money(Raid.pay), Ui.Edge, y, 800, 30, MenuScreen.gold, true);
            else if (gotOut)
                Ui.Words(sheet, $"You came out {Ui.Money(Mathf.Abs(found))} {(found >= 0 ? "richer" : "poorer")} than you went in", Ui.Edge, y, 800, 26, MenuScreen.gold, true);
            else if (things.Count > 0)
                Ui.Words(sheet, "The police took " + Ui.Money(Items.Total(things)), Ui.Edge, y, 800, 26, MenuScreen.gold, true);
            y += 54;
            if (rows > 0)
            {
                Ui.Words(sheet, gotOut ? "What you carried out" : "What they took", Ui.Edge, y - 4, 400, 18, MenuScreen.dim);
                y += 32;
                for (var i = 0; i < Mathf.Min(things.Count, rows * across); i++)
                    ItemSlot.Make(sheet, Ui.Edge + i % across * (ItemSlot.Size + ItemSlot.Gap), y + i / across * (ItemSlot.Size + ItemSlot.Gap)).Show(things[i]);
                y += rows * (ItemSlot.Size + ItemSlot.Gap) + 4;
            }
            Ui.Words(sheet, $"Kills {Raid.Me?.kills ?? 0}     Time inside {Mathf.RoundToInt((RaidGame.RaidTime - Raid.timeLeft) / 60f)} min", Ui.Edge, y, 800, 18, MenuScreen.dim);
            y += 36;
            if (Raid.OthersInside)
            {
                Ui.Note(sheet, "Your friends are still in the city. If you go home now the raid ends for them too, and they keep what they're carrying. You can wait here and watch.", Ui.Edge, y, 830, 60);
                y += 66;
            }
            Ui.Button(sheet, "Go home", Ui.Edge, y, 260, 54, Style.main, Raid.GoHome);
            if (Net.Online)
                Ui.Button(sheet, "Watch the others", Ui.Edge + 272, y, 260, 54, Style.plain, () => Watch(sheet));
        }

        /// <summary>Out of the way, with a small button to come back.</summary>
        void Watch(Transform sheet)
        {
            sheet.gameObject.SetActive(false);
            var dim = result.GetComponent<Image>();
            dim.enabled = false;
            Image home = null;
            home = Ui.Button(result, "Back", 40, 980, 200, 54, Style.plain, () =>
            {
                Destroy(home.gameObject);
                sheet.gameObject.SetActive(true);
                dim.enabled = true;
            });
        }

        // ================================================================= the other half of the bag
        /// <summary>A container, a body or a bag in the city.</summary>
        class BoxSide : BagScreen.OtherSide
        {
            readonly RaidGame raid;
            readonly LootBox box;

            public BoxSide(RaidGame raid, LootBox box) => (this.raid, this.box) = (raid, box);

            public override string Title => box ? box.title : "";
            public override int Size => LootBox.Room;
            public override IReadOnlyList<Stack> List
            {
                get
                {
                    if (!box)
                        return Array.Empty<Stack>();
                    if (!box.stacks.SequenceEqual(known))
                        Arrange();
                    return squares;
                }
            }

            public override void Take(int i, int n, string where, int slot)
            {
                if (i < List.Count && List[i] is Stack s)
                    raid.Take(box, box.stacks.IndexOf(s), n, where, slot);
            }

            // the box itself is a list without gaps. Here everything keeps its square while it's open, so nothing moves under your
            // mouse when you take something out
            readonly List<Stack> squares = new List<Stack>();
            readonly List<int> freed = new List<int>();     // squares something was taken from, the last one at the end
            List<Stack> known = new List<Stack>();

            void Arrange()
            {
                known = box.stacks.ToList();
                var left = box.stacks.ToList();
                var old = squares.ToArray();
                for (var i = 0; i < squares.Count; i++)
                    squares[i] = null;
                // with friends the host sends the whole list again, so the same thing isn't always the same object
                foreach (var same in new Func<Stack, Stack, bool>[] { (a, b) => a == b, (a, b) => a.id == b.id && a.n == b.n && a.mag == b.mag && a.armor == b.armor, (a, b) => a.id == b.id })
                    for (var i = 0; i < old.Length; i++)
                    {
                        if (old[i] == null || squares[i] != null)
                            continue;
                        var at = left.FindIndex(s => same(old[i], s));
                        if (at < 0)
                            continue;
                        squares[i] = left[at];
                        left.RemoveAt(at);
                    }
                for (var i = 0; i < old.Length; i++)
                    if (old[i] != null && squares[i] == null)
                        freed.Add(i);
                foreach (var s in left)
                {
                    // where the last thing came out: that's this one coming back, or what you gave for it
                    freed.RemoveAll(i => squares[i] != null);
                    var free = freed.Count > 0 ? freed[freed.Count - 1] : squares.IndexOf(null);
                    if (free < 0)
                        squares.Add(s);
                    else
                        squares[free] = s;
                }
            }

            public override void Give(Stack s, int at) => raid.Give(box, s);
            public override bool Drops => true;
            public override void Drop(Stack s) => raid.Drop(s);
        }

        /// <summary>Nothing open: what you let go of falls on the ground.</summary>
        class Ground : BagScreen.OtherSide
        {
            readonly RaidGame raid;

            public Ground(RaidGame raid) => this.raid = raid;

            public override bool Drops => true;
            public override void Drop(Stack s) => raid.Drop(s);
        }
    }
}
