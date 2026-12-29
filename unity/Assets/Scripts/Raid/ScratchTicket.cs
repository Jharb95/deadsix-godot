using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Random = UnityEngine.Random;

namespace DeadSix
{
    /// <summary>
    /// Scratching a lottery ticket: it lies in the middle of the screen with the game going on around it. Hold the left mouse button
    /// and rub the silver off with the coin. What's under it is in Tickets, the drawings are made by tools/raid/ticket.js.
    /// </summary>
    public class ScratchTicket : MonoBehaviour
    {
        // where everything is on the drawing; the same numbers are in ticket.js
        const float Wide = 460f, Tall = 660f, GridX = 24f, GridY = 160f, GridWide = 412f, GridTall = 309f, Square = GridWide / Tickets.Across;
        const float Below = 104f;                       // the strip under the ticket, with the buttons
        const int DotsWide = 256, DotsTall = 192;       // how finely the game remembers what's rubbed off
        const float Dot = GridWide / DotsWide;
        const float Coin = 17f;                         // half as wide as what one stroke takes off
        const float Enough = 0.62f;                     // of a square, and the rest comes off by itself
        const float Fast = 900f;                        // of the hand, for the loudest scratching
        const int Crumbs = 90;
        static readonly Color dark = new Color(0.115f, 0.10f, 0.2f), red = new Color(0.79f, 0.06f, 0.18f), dim = new Color(0.72f, 0.7f, 0.85f);

        Func<int> count;
        Func<bool> take;
        Action<int> won;
        Action done;

        Tickets ticket;
        bool begun, over, paid;
        readonly bool[] open = new bool[Tickets.Squares];
        readonly float[] pops = new float[Tickets.Squares], worn = new float[DotsWide * DotsTall];
        readonly Color32[] dots = new Color32[DotsWide * DotsTall];
        readonly Text[] numbers = new Text[Tickets.Squares];
        readonly Image[] prizes = new Image[Tickets.Prizes.Length];
        Texture2D mask;
        Material silver;
        RectTransform card, coin;
        Text score, says;
        Transform buttons;
        Sfx.Looped scratching;
        Vector2? last;                                  // where the coin was, on the silver
        float shown, loud, shake, sinceIn;
        bool changed, all, mouseHidden;

        struct Crumb
        {
            public RectTransform at;
            public Image look;
            public Vector2 speed;
            public float left, turn;
        }
        readonly Crumb[] crumbs = new Crumb[Crumbs];
        int nextCrumb;

        /// <param name="count">how many tickets you have</param>
        /// <param name="take">uses one up; false if it's gone</param>
        /// <param name="won">gives you a ticket that pays this much</param>
        /// <param name="done">closes the screen</param>
        public static ScratchTicket Open(Transform canvas, Func<int> count, Func<bool> take, Action<int> won, Action done)
        {
            // nothing darkens the game behind it
            var s = Ui.Dim(canvas, 0f).gameObject.AddComponent<ScratchTicket>();
            s.GetComponent<Image>().raycastTarget = false;
            (s.count, s.take, s.won, s.done) = (count, take, won, done);
            s.Build();
            return s;
        }

        // ================================================================= building it
        static RawImage Picture(Transform on, string name, float x, float y, float wide, float tall)
        {
            var i = new GameObject(name, typeof(RawImage)).GetComponent<RawImage>();
            i.transform.SetParent(on, false);
            i.texture = Resources.Load<Texture2D>("Raid/" + name);
            i.raycastTarget = false;
            var r = i.rectTransform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1);
            r.anchoredPosition = new Vector2(x, -y);
            r.sizeDelta = new Vector2(wide, tall);
            return i;
        }

        static Text Words(Transform on, string words, float x, float y, float wide, float tall, int size, Color color, TextAnchor side = TextAnchor.MiddleCenter)
        {
            var t = MenuScreen.Words(on, words, x, y, wide, tall, size, color, FontStyle.Bold);
            t.alignment = side;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            return t;
        }

        void Build()
        {
            card = new GameObject("Ticket", typeof(RectTransform)).GetComponent<RectTransform>();
            card.SetParent(transform, false);
            card.anchorMin = card.anchorMax = card.pivot = new Vector2(0.5f, 0.5f);
            card.sizeDelta = new Vector2(Wide, Tall + Below);
            foreach (var (grow, dark) in new[] { (22f, 0.10f), (12f, 0.16f), (4f, 0.26f) })
                Style.Round(MenuScreen.Box(card, -grow, 8 - grow, Wide + 2 * grow, Tall + 2 * grow, new Color(0, 0, 0, dark)), 14f + grow).raycastTarget = false;
            Picture(card, "ticket", 0, 0, Wide, Tall);
            for (var i = 0; i < numbers.Length; i++)
                numbers[i] = Words(card, "", GridX + i % Tickets.Across * Square, GridY + i / Tickets.Across * Square, Square, Square, 46, dark);
            var on = Picture(card, "ticket_silver", GridX, GridY, GridWide, GridTall);
            mask = new Texture2D(DotsWide, DotsTall, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            silver = new Material(Resources.Load<Shader>("Shaders/Silver"));
            silver.SetTexture("_Worn", mask);
            on.material = silver;

            Words(card, "YOUR SCORE", GridX + 16, 482, 160, 42, 18, dim, TextAnchor.MiddleLeft);
            score = Words(card, "0", GridX, 482, GridWide - 16, 42, 30, MenuScreen.gold, TextAnchor.MiddleRight);
            var each = GridWide / prizes.Length;
            for (var i = 0; i < prizes.Length; i++)
            {
                var p = Tickets.Prizes[i];
                var box = prizes[i] = Style.Round(MenuScreen.Box(card, GridX + i * each + 1.5f, 532, each - 3, 56, Color.clear), 7f);
                box.raycastTarget = false;
                Words(box.transform, p.from.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + "+", 0, 5, each - 3, 18, 12, dim);
                Words(box.transform, Ui.Money(p.prize), 0, 25, each - 3, 24, p.prize > 9999 ? 15 : 17, Color.white);
            }

            var strip = Style.Rim(Style.Round(MenuScreen.Box(card, 0, Tall + 12, Wide, Below - 12, Style.panel), 14f), 14f);
            says = Words(strip.transform, "", 0, 6, Wide, 34, 18, MenuScreen.white);
            buttons = strip.transform;

            for (var i = 0; i < Crumbs; i++)
            {
                var c = MenuScreen.Box(card, 0, 0, 5, 3, Color.clear);
                c.raycastTarget = false;
                c.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                crumbs[i] = new Crumb { at = c.rectTransform, look = c };
                c.gameObject.SetActive(false);
            }
            coin = Picture(card, "ticket_coin", 0, 0, 66, 66).rectTransform;
            coin.pivot = new Vector2(0.24f, 0.2f);       // you scratch with its lower left edge
            scratching = Sfx.Loop(gameObject, "scratch", -3f);
            if (scratching)
                scratching.volume = 0f;
            New();
        }

        /// <summary>The next ticket out of your bag.</summary>
        void New()
        {
            ticket = new Tickets();
            (begun, over, paid, all, changed, last, shown, sinceIn) = (false, false, false, false, true, null, 0f, 0f);
            Array.Clear(open, 0, open.Length);
            Array.Clear(pops, 0, pops.Length);
            Array.Clear(worn, 0, worn.Length);
            for (var i = 0; i < numbers.Length; i++)
            {
                var n = ticket.under[i];
                numbers[i].text = n > 0 ? n.ToString() : "x" + -n;
                numbers[i].color = n > 0 ? dark : red;
            }
            ShowPrizes();
            Say("Hold the left mouse button and rub the silver off", MenuScreen.white);
            Buttons(("Scratch it all  [F]", Style.plain, () => ScratchAll()), ("Put it away", Style.plain, Close));
            Sfx.Play("rustle", -8f);
        }

        void Say(string words, Color color)
        {
            says.text = words;
            says.color = color;
        }

        void Buttons(params (string words, Color color, Action does)[] row)
        {
            foreach (Transform t in buttons)
                if (t.GetComponent<Button>())
                    Destroy(t.gameObject);
            var wide = (Wide - 24f - 8f * (row.Length - 1)) / row.Length;
            for (var i = 0; i < row.Length; i++)
                Ui.Button(buttons, row[i].words, 12 + i * (wide + 8), 44, wide, 38, row[i].color, row[i].does, 18);
        }

        // ================================================================= every frame
        void Update()
        {
            var dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            sinceIn += dt;
            Slide();
            if (!over)
            {
                if (Controls.Pressed(Key.F))
                    ScratchAll();
                Rub(dt);
                Finish(dt);
            }
            else
                last = null;
            Score(dt);
            Fall(dt);
            if (scratching)
            {
                loud = Mathf.MoveTowards(loud, 0f, dt * 5f);
                scratching.volume = loud * 0.75f;
                scratching.pitch = 0.92f + 0.2f * loud;
            }
            if (!changed)
                return;
            changed = false;
            for (var i = 0; i < dots.Length; i++)
            {
                var v = (byte)(worn[i] * 255f);
                dots[i] = new Color32(v, v, v, 255);
            }
            mask.SetPixels32(dots);
            mask.Apply(false);
        }

        /// <summary>It comes up from below, and jolts a little when a multiplier or a prize turns up.</summary>
        void Slide()
        {
            var t = 1f - Mathf.Clamp01(sinceIn / 0.28f);
            shake = Mathf.MoveTowards(shake, 0f, Time.unscaledDeltaTime * 3f);
            card.anchoredPosition = new Vector2(Mathf.Sin(sinceIn * 70f) * shake * 6f, -900f * t * t * t);
            card.localRotation = Quaternion.Euler(0, 0, -5f * t * t + Mathf.Sin(sinceIn * 55f) * shake * 0.8f);
        }

        /// <summary>The coin follows the mouse, and takes off what's under it while the button is down.</summary>
        void Rub(float dt)
        {
            var m = Mouse.current;
            if (m == null)
                return;
            // from the top left corner of the ticket, y down
            var p = card.InverseTransformPoint(m.position.ReadValue());
            var at = new Vector2(p.x + Wide * 0.5f, (Tall + Below) * 0.5f - p.y);
            var near = at.x > -30f && at.x < Wide + 30f && at.y > 0f && at.y < Tall;
            HideMouse(near);
            coin.gameObject.SetActive(near);
            coin.anchoredPosition = new Vector2(at.x, -at.y);
            silver.SetVector("_Coin", new Vector4((at.x - GridX) / GridWide, 1f - (at.y - GridY) / GridTall));
            var on = at - new Vector2(GridX, GridY);
            if (!near || !m.leftButton.isPressed || sinceIn < 0.25f)
            {
                last = null;
                coin.localRotation = Quaternion.RotateTowards(coin.localRotation, Quaternion.identity, 200f * dt);
                return;
            }
            var from = last ?? on;
            last = on;
            var way = on - from;
            if (way.sqrMagnitude < 0.25f)
                return;
            coin.localRotation = Quaternion.Euler(0, 0, Mathf.Clamp(-way.x * 1.2f, -16f, 16f));
            var off = Stroke(from, on);
            if (off <= 0f)
                return;
            loud = Mathf.Max(loud, Mathf.Clamp(way.magnitude / dt / Fast, 0.25f, 1f));
            for (var n = Mathf.Min(Mathf.CeilToInt(off / 45f), 4); n > 0; n--)
                Throw(Vector2.Lerp(from, on, Random.value) + new Vector2(GridX, GridY), way.normalized * Random.Range(20f, 130f) + Random.insideUnitCircle * 60f, false);
        }

        /// <summary>
        /// Takes the silver off along a line, in thin streaks like a real coin: going over it again gets the rest. Returns how
        /// many dots came off.
        /// </summary>
        float Stroke(Vector2 a, Vector2 b)
        {
            var way = b - a;
            var length = way.magnitude;
            var side = new Vector2(-way.y, way.x) / length;
            int x0 = Mathf.Max(Mathf.FloorToInt((Mathf.Min(a.x, b.x) - Coin) / Dot), 0), x1 = Mathf.Min(Mathf.CeilToInt((Mathf.Max(a.x, b.x) + Coin) / Dot), DotsWide - 1);
            int y0 = Mathf.Max(Mathf.FloorToInt((Mathf.Min(a.y, b.y) - Coin) / Dot), 0), y1 = Mathf.Min(Mathf.CeilToInt((Mathf.Max(a.y, b.y) + Coin) / Dot), DotsTall - 1);
            var off = 0f;
            for (var y = y0; y <= y1; y++)
                for (var x = x0; x <= x1; x++)
                {
                    var p = new Vector2((x + 0.5f) * Dot, (y + 0.5f) * Dot) - a;
                    var along = Mathf.Clamp(Vector2.Dot(p, way) / length, 0f, length);
                    var d = (p - way / length * along).magnitude;
                    if (d >= Coin)
                        continue;
                    var across = Vector2.Dot(p, side);
                    var streak = 0.72f + 0.5f * Mathf.PerlinNoise(across * 0.55f + 50f, along * 0.02f + a.x * 0.013f);
                    var i = (DotsTall - 1 - y) * DotsWide + x;          // Unity counts rows of a picture from the bottom
                    var now = Mathf.Min(1f, worn[i] + Mathf.Clamp01((1f - d / Coin) * 3f) * streak * 0.62f);
                    if (now > worn[i])
                    {
                        off += now - worn[i];
                        worn[i] = now;
                        changed = true;
                    }
                }
            if (off > 0f)
                Begin();
            return off;
        }

        /// <summary>From here on this ticket is used, also when you close the screen.</summary>
        void Begin()
        {
            if (begun)
                return;
            begun = true;
            Buttons(("Scratch the rest  [F]", Style.plain, () => ScratchAll()));
        }

        public void ScratchAll()
        {
            if (over || all)
                return;
            Begin();
            all = true;
        }

        /// <summary>A square that's mostly clear opens, and loses what's left of its silver. When all are open, that's your score.</summary>
        void Finish(float dt)
        {
            const int w = DotsWide / Tickets.Across, h = DotsTall / Tickets.Down;
            var left = 0;
            for (var s = 0; s < open.Length; s++)
            {
                int x0 = s % Tickets.Across * w, y0 = (Tickets.Down - 1 - s / Tickets.Across) * h;
                if (!open[s])
                {
                    var clear = 0;
                    for (var y = y0 + 12; y < y0 + h - 12; y += 2)
                        for (var x = x0 + 12; x < x0 + w - 12; x += 2)
                            clear += worn[y * DotsWide + x] > 0.5f ? 1 : 0;
                    if (clear > Enough * (w - 24) * (h - 24) / 4)
                        Reveal(s);
                }
                var rest = 0;
                if (open[s] || all && sinceAll > s * 0.09f)
                    for (var y = y0; y < y0 + h; y++)
                        for (var x = x0; x < x0 + w; x++)
                        {
                            var i = y * DotsWide + x;
                            if (worn[i] >= 1f)
                                continue;
                            worn[i] = Mathf.Min(1f, worn[i] + dt * 3.5f);
                            rest++;
                        }
                changed |= rest > 0;
                left += open[s] && rest == 0 ? 0 : 1;
            }
            sinceAll = all ? sinceAll + dt : 0f;
            if (all && left > 0)
                loud = Mathf.Max(loud, 0.7f);
            if (left == 0)
                End();
        }

        float sinceAll;

        void Reveal(int s)
        {
            open[s] = true;
            pops[s] = 1f;
            var n = ticket.under[s];
            var opened = 0;
            foreach (var o in open)
                opened += o ? 1 : 0;
            Sfx.Play(n > 0 ? "points" : "power_double", n > 0 ? -10f : -9f, n > 0 ? 0.85f + opened * 0.04f : 1.15f);
            if (n < 0)
                shake = 0.6f;
            var at = new Vector2(GridX + (s % Tickets.Across + 0.5f) * Square, GridY + (s / Tickets.Across + 0.5f) * Square);
            for (var i = 0; i < 6; i++)
                Throw(at + Random.insideUnitCircle * 30f, Random.insideUnitCircle * 160f, n < 0);
            ShowPrizes();
        }

        /// <summary>The prizes you've reached light up.</summary>
        void ShowPrizes()
        {
            var now = ticket.Score(i => open[i]);
            var best = Tickets.PrizeFor(now);
            for (var i = 0; i < prizes.Length; i++)
            {
                var p = Tickets.Prizes[i];
                prizes[i].color = p.prize == best ? new Color(0.88f, 0.55f, 0.05f) : now >= p.from ? new Color(0.5f, 0.32f, 0.08f, 0.85f) : new Color(1, 1, 1, 0.09f);
            }
        }

        void Score(float dt)
        {
            var goal = ticket.Score(i => open[i]);
            shown = Mathf.MoveTowards(shown, goal, Mathf.Max(Mathf.Abs(goal - shown) * 7f, 90f) * dt);
            score.text = Mathf.RoundToInt(shown).ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
            for (var i = 0; i < pops.Length; i++)
            {
                pops[i] = Mathf.MoveTowards(pops[i], 0f, dt * 3.5f);
                // an even swell from its middle: the words are placed from their top left corner
                var big = 1f + 0.45f * pops[i] * pops[i];
                var r = numbers[i].rectTransform;
                r.localScale = new Vector3(big, big, 1f);
                r.anchoredPosition = new Vector2(GridX + i % Tickets.Across * Square - Square * (big - 1f) * 0.5f, -(GridY + i / Tickets.Across * Square - Square * (big - 1f) * 0.5f));
            }
            if (over && paid && Tickets.PrizeFor(goal) >= 1000 && Random.value < dt * 26f && sinceWin < 2.6f)
                Throw(new Vector2(Random.Range(20f, Wide - 20f), GridY - 20f), new Vector2(Random.Range(-90f, 90f), Random.Range(-220f, -40f)), true);
            sinceWin += dt;
        }

        float sinceWin;

        // ================================================================= crumbs of silver
        void Throw(Vector2 at, Vector2 speed, bool gold)
        {
            ref var c = ref crumbs[nextCrumb];
            nextCrumb = (nextCrumb + 1) % Crumbs;
            c.speed = speed;
            c.left = Random.Range(0.5f, 1.1f);
            c.turn = Random.Range(-500f, 500f);
            c.at.sizeDelta = new Vector2(Random.Range(3f, 8f), Random.Range(2f, 4f));
            c.at.anchoredPosition = new Vector2(at.x, -at.y);
            var light = Random.Range(0.55f, 0.85f);
            c.look.color = gold ? new Color(1f, 0.6f + light * 0.3f, 0.2f) : new Color(light, light, light + 0.02f);
            c.look.gameObject.SetActive(true);
        }

        void Fall(float dt)
        {
            for (var i = 0; i < Crumbs; i++)
            {
                ref var c = ref crumbs[i];
                if (c.left <= 0f)
                    continue;
                c.left -= dt;
                c.speed.y += 900f * dt;                     // y down, like everything on the ticket
                c.at.anchoredPosition += new Vector2(c.speed.x, -c.speed.y) * dt;
                c.at.localRotation = Quaternion.Euler(0, 0, c.turn * c.left);
                var color = c.look.color;
                color.a = Mathf.Clamp01(c.left * 4f);
                c.look.color = color;
                if (c.left <= 0f)
                    c.look.gameObject.SetActive(false);
            }
        }

        // ================================================================= the end of it
        void End()
        {
            over = true;
            sinceWin = 0f;
            HideMouse(false);
            coin.gameObject.SetActive(false);
            var prize = Pay();
            if (prize > 0)
            {
                Say($"You won {Ui.Money(prize)}!  Sell the ticket at Gold & Pawn", MenuScreen.gold);
                Sfx.Play("buy", -4f);
                if (prize >= 1000)
                    Sfx.Play("power_perk", -5f);
                shake = prize >= 1000 ? 1f : 0.5f;
            }
            else
            {
                Say(paid ? "Nothing this time" : "That ticket isn't yours any more", dim);
                Sfx.Play("deny", -14f, 0.9f);
            }
            var more = count();
            if (more > 0)
                Buttons(($"Next ticket  ({more} left)", Style.main, New), ("Done", Style.plain, Close));
            else
                Buttons(("Done", Style.main, Close));
        }

        /// <summary>Uses the ticket up and gives you what it won. Returns that.</summary>
        int Pay()
        {
            if (paid || !take())
                return 0;
            paid = true;
            var prize = ticket.Prize;
            if (prize > 0)
                won(prize);
            return prize;
        }

        /// <summary>
        /// Before the screen goes away, whoever closes it: a ticket you started on is used, and what it won is yours. Returns what
        /// it won if you haven't seen that yet.
        /// </summary>
        public int PutAway()
        {
            HideMouse(false);
            var unseen = begun && !over;
            begun = false;
            return unseen ? Pay() : 0;
        }

        void Close() => done();

        /// <summary>The coin takes the place of the arrow.</summary>
        void HideMouse(bool hidden)
        {
            if (hidden == mouseHidden)
                return;
            mouseHidden = hidden;
            Cursor.visible = !hidden;
        }

        void OnDestroy()
        {
            Destroy(mask);
            Destroy(silver);
        }
    }
}
