using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DeadSix
{
    /// <summary>
    /// Roulette with one zero. The rules are in Roulette.cs, and the ball really rolls (RouletteBall.cs): nothing decides the number
    /// beforehand. Click the cloth to put chips on it.
    /// </summary>
    public class RouletteTable : CasinoTable
    {
        const int MostInside = 1000, MostOutside = 5000;
        const float Slowly = 0.4f;                                    // how fast time goes while the ball lands
        const float Seconds = 25f;                                    // seconds to bet
        const float WheelX = -0.62f, LineX = -0.03f, TopZ = 0.28f;  // on the cloth: the wheel, the zero's line and the edge of the numbers

        protected override string Title => "Roulette";
        protected override string Rules => $"Click the cloth to bet, right click to take it back. At most {Ui.Money(MostInside)} on numbers and {Ui.Money(MostOutside)} on the boxes around them, per spot.";
        protected override float Cloth => 0.92f;
        protected override Vector3 Seat => new Vector3(0.25f, 0, -0.98f);
        protected override (Vector3, Vector3, float) View => !watching
            ? (new Vector3(0.44f, 1.86f, -0.78f), new Vector3(0.44f, 0.92f, -0.055f), 58f)
            : Close ? CloseUp
            : (new Vector3(WheelX + 0.08f, 1.74f, -0.60f), new Vector3(WheelX + 0.02f, 0.95f, -0.035f), 54f);

        /// <summary>The ball has left the track and is about to find its number: your eyes go down to the wheel.</summary>
        public bool Close => watching && rolled && !ball.Rolls;

        /// <summary>
        /// From above the wheel, on your side of it, to the ball. While it still jumps around you see the whole ring of numbers; once it
        /// lies in a pocket there's little more than that pocket and the numbers next to it.
        /// </summary>
        (Vector3, Vector3, float) CloseUp
        {
            get
            {
                var middle = new Vector3(WheelX, Cloth + 0.015f, 0);
                var lies = ball.pocket >= 0;
                // the eyes lean a little towards the ball, so it isn't seen from behind the cone when it's on the far side
                var eye = middle + new Vector3(ball.at.x * 0.45f, lies ? 0.50f : 0.62f, ball.at.z * 0.45f - (lies ? 0.26f : 0.34f));
                if (!lies)
                    return (eye, middle + ball.at * 0.7f, 34f);
                // it rides around with the wheel, and your eyes follow slowly (Follows): look that much ahead, or it's never in the middle
                var w = ball.spin * slow / Follows;
                var ahead = Quaternion.Euler(0, -Mathf.Atan(w) * Mathf.Rad2Deg, 0) * ball.at * Mathf.Sqrt(1f + w * w);
                return (eye, middle + new Vector3(ahead.x, ball.at.y, ahead.z), 19f);
            }
        }
        protected override string Stake => OnCloth > 0 ? $"On the cloth: {Ui.Money(OnCloth)}" : "";

        /// <summary>Its node "Rotor" turns.</summary>
        public Transform wheel;

        readonly RouletteBall ball = new RouletteBall();
        readonly Guest[] guests = new Guest[2];
        readonly Dictionary<(int who, Roulette.Spot spot), (int money, ChipPile pile)> bets = new Dictionary<(int, Roulette.Spot), (int, ChipPile)>();
        readonly List<(Roulette.Spot spot, int money)> before = new List<(Roulette.Spot, int)>();
        readonly List<int> last = new List<int>();
        Transform rotor, marble, marker;
        Sfx.Looped rolling;
        ChipPile hint;
        Roulette.Spot over;
        bool betting, go, watching, spins, inPlay, rolled;
        float left, slow = 1f;
        int chip = 25;

        const int You = -1;
        int OnCloth => bets.Where(b => b.Key.who == You).Sum(b => b.Value.money);
        Vector3 Bank => On(0.35f, 0.44f, 0.02f);
        Vector3 SpotAt(Roulette.Spot s, int who) => On(LineX + s.x, TopZ - s.y) + (who == You ? Vector3.zero : new Vector3(who == 0 ? -0.013f : 0.013f, 0.0002f * (who + 1), 0.012f));

        protected override void Guests()
        {
            for (var i = 0; i < 2; i++)
                guests[i] = Guest.Make(10 + i, transform, new Vector3(i == 0 ? -0.55f : 1.02f, 0, -0.98f), i == 0 ? 14f : -8f, new SoldierBody.Chair { seat = 0.76f, edge = 0.95f, away = 0.42f, feet = 0.24f });
            // glTFast can import the single Rotor node as the prefab root.
            // HubBuilder names that root "roulette wheel". Prefer the serialized
            // transform while supporting imports with a separate Rotor child.
            if (!wheel) wheel = transform.Find("roulette wheel");
            rotor = wheel;
            foreach (var t in (wheel ? wheel : transform).GetComponentsInChildren<Transform>(true))
                if (t.name == "Rotor")
                {
                    rotor = t;
                    break;
                }
            marble = Felt.Marble("Ball", transform, RouletteBall.Ball);
            marker = Felt.Disc("Winning number", transform, 0.014f, 0.045f, new Color(0.83f, 0.66f, 0.30f), true);
            marker.gameObject.SetActive(false);
            rolling = Sfx.Loop(marble.gameObject, "ball_roll", -60f, 1.2f, 14f);
            ball.angle = (float)dice.NextDouble() * Calc.Tau;
            ShowWheel();
        }

        // ================================================================= the wheel
        void Update()
        {
            if (!rotor)
                return;
            if (spins)
            {
                // real hops of a ball this small take a tenth of a second: too quick to follow from close by. So from the ring of numbers
                // inwards the ball and the wheel go in slow motion, until it lies. What number it becomes is the same
                var landing = ball.pocket < 0 && new Vector2(ball.at.x, ball.at.z).magnitude < RouletteBall.Turns;
                slow = Mathf.MoveTowards(slow, landing ? Slowly : 1f, Time.deltaTime * (landing ? 4f : 0.8f));
                ball.Run(Time.deltaTime * slow);
            }
            else
                ball.Idle(Time.deltaTime);
            ShowWheel();
        }

        void ShowWheel()
        {
            var middle = new Vector3(WheelX, Cloth + 0.015f, 0);
            if (rotor) rotor.localRotation = Quaternion.Euler(0, -ball.angle * Mathf.Rad2Deg, 0);
            marble.localPosition = middle + ball.at;
            marble.GetComponent<Renderer>().enabled = spins || last.Count > 0;
            if (rolling)
            {
                rolling.volume = spins && ball.Rolls ? 0.32f * Mathf.Clamp01(ball.speed.magnitude / 3f) : 0f;
                rolling.pitch = Mathf.Lerp(0.75f, 1.2f, Mathf.Clamp01(ball.speed.magnitude / 4f));
            }
            if (ball.hit > 0.12f)
            {
                Sound(ball.hitStud ? "ball_hit1" : "ball_hit2", marble.localPosition, Mathf.Lerp(-24f, -6f, Mathf.Clamp01(ball.hit / 1.2f)));
                ball.hit = 0f;
            }
        }

        // ================================================================= your buttons
        protected override void Sat()
        {
            if (betting)
                left = Mathf.Max(left, Seconds);
            Buttons();
            screen.Numbers(last);
        }

        protected override void Up()
        {
            watching = rolled = false;
            Clear(hint);
            over = null;
            if (!inPlay)
                TakeBack();
        }

        void Buttons()
        {
            if (!Here)
                return;
            if (!betting)
            {
                screen.Chips(0, null);
                screen.Row();
                return;
            }
            chip = chip > Me.cash ? Felt.worth[2] : chip;
            screen.Chips(Me.cash, c =>
            {
                chip = c;
                Buttons();
            }, chip);
            screen.Row(("Take back", Style.plain, OnCloth > 0 ? TakeBack : null),
                ("Same bets", Style.plain, OnCloth == 0 && before.Count > 0 && before.Sum(b => b.money) <= Me.cash ? Again : null),
                ("SPIN NOW", TableScreen.green, () => go = true));
            ShowMoney();
        }

        void Again()
        {
            foreach (var (spot, money) in before)
                if (Move(money))
                    Put(You, spot, money);
            Buttons();
        }

        void TakeBack()
        {
            foreach (var b in bets.Where(b => b.Key.who == You).ToArray())
            {
                Move(-b.Value.money);
                Clear(b.Value.pile);
                bets.Remove(b.Key);
            }
            Buttons();
        }

        void Put(int who, Roulette.Spot spot, int money)
        {
            var key = (who, spot);
            bets.TryGetValue(key, out var b);
            if (!b.pile)
                b.pile = ChipPile.Make(transform, SpotAt(spot, who), 0f);
            b.money += money;
            if (b.money > 0)
            {
                b.pile.Set(b.money);
                bets[key] = b;
            }
            else
            {
                Clear(b.pile);
                bets.Remove(key);
            }
            ChipSound(SpotAt(spot, who));
        }

        /// <summary>A click on the cloth. take: chips come back.</summary>
        public void Click(Roulette.Spot spot, bool take)
        {
            bets.TryGetValue((You, spot), out var b);
            if (take)
            {
                var back = Mathf.Min(chip, b.money);
                if (back > 0 && Move(-back))
                    Put(You, spot, -back);
            }
            else
            {
                var most = spot.Inside ? MostInside : MostOutside;
                if (chip > Me.cash)
                    screen.Say("You don't have that much", "Choose a smaller chip");
                else if (b.money + chip > most)
                    screen.Say($"At most {Ui.Money(most)} here");
                else if (Move(chip))
                    Put(You, spot, chip);
            }
            Buttons();
        }

        protected override void Seen(Camera cam, bool mouse)
        {
            over = null;
            if (betting && mouse && Mouse.current != null)
            {
                Vector2 at = Mouse.current.position.ReadValue();
                // the bar at the bottom isn't the cloth behind it
                if (at.y > (TableScreen.BarTall + 24f) / 1080f * Screen.height)
                {
                    var ray = cam.ScreenPointToRay(at);
                    Vector3 from = transform.InverseTransformPoint(ray.origin), way = transform.InverseTransformDirection(ray.direction);
                    if (way.y < -0.01f)
                    {
                        var hit = from + way * ((Cloth - from.y) / way.y);
                        over = Roulette.Nearest(hit.x - LineX, TopZ - hit.z);
                    }
                }
            }
            if (over == null)
            {
                Clear(hint);
                hint = null;
                return;
            }
            if (Mouse.current.leftButton.wasPressedThisFrame)
                Click(over, false);
            else if (Mouse.current.rightButton.wasPressedThisFrame)
                Click(over, true);
            bets.TryGetValue((You, over), out var b);
            if (!hint)
                hint = ChipPile.Make(transform, Vector3.zero, 0f);
            hint.Set(chip);
            // the chip in your hand, just above what's there
            hint.transform.localPosition = SpotAt(over, You) + Vector3.up * (0.012f + Mathf.Min(16, Felt.Break(b.money, false).Sum()) * Felt.ChipThick);
            Hang(cam, SpotAt(over, You) + new Vector3(0, 0.02f, 0.075f), $"{over.name}\npays {over.pays} to 1{(b.money > 0 ? $", you have {Ui.Money(b.money)}" : "")}");
        }

        // ================================================================= a spin
        protected override IEnumerator Round()
        {
            betting = true;
            go = inPlay = false;
            left = Here ? Seconds : 8f;
            Buttons();
            var plans = new List<(float at, int who)>();
            for (var who = 0; who < 2; who++)
                for (var n = 1 + dice.Next(4); n > 0; n--)
                    plans.Add((1f + (float)dice.NextDouble() * 6f, who));
            plans.Sort();
            for (var t = 0f; !go && left > 0f; t += Time.deltaTime, left -= Time.deltaTime)
            {
                while (plans.Count > 0 && plans[0].at < t)
                {
                    Guess(plans[0].who);
                    plans.RemoveAt(0);
                }
                if (Here)
                    screen.Say("Place your bets", $"The ball rolls in {Mathf.CeilToInt(left)}");
                yield return null;
            }
            betting = false;
            inPlay = true;
            if (OnCloth > 0)
            {
                before.Clear();
                before.AddRange(bets.Where(b => b.Key.who == You).Select(b => (b.Key.spot, b.Value.money)));
                Me.atTable -= OnCloth;                                // it's in play now
                Me.Save();
            }
            if (Here)
                screen.Say("No more bets");
            Buttons();
            watching = true;
            marker.gameObject.SetActive(false);
            yield return Wait(0.7f);
            ball.Launch(() => (float)dice.NextDouble());
            slow = 1f;
            spins = rolled = true;
            while (ball.pocket < 0)
                yield return null;
            Sound("ball_rest", marble.localPosition);
            yield return Wait(0.9f);
            spins = false;
            var number = ball.Number;
            last.Insert(0, number);
            if (last.Count > 10)
                last.RemoveAt(10);
            var words = number == 0 ? "Zero" : $"{number} {Roulette.Color(number)}, {(number % 2 == 0 ? "even" : "odd")}, {(number < 19 ? "low" : "high")}";
            if (Here)
            {
                screen.Say(words);
                screen.Numbers(last);
            }
            yield return Wait(2.2f);                                  // long enough to read the number from close by
            watching = rolled = false;
            var spot = Roulette.spots.First(s => s.numbers.Length == 1 && s.numbers[0] == number);
            marker.localPosition = On(LineX + spot.x, TopZ - spot.y) + new Vector3(0, bets.Where(b => b.Key.spot == spot).Select(b => b.Value.pile.GetComponent<MeshFilter>().sharedMesh.bounds.max.y).DefaultIfEmpty(0f).Max(), 0);
            marker.gameObject.SetActive(true);
            yield return Wait(0.9f);
            // first what lost goes, then what won is paid
            int stake = OnCloth, back = 0;
            var lost = bets.Where(b => Roulette.Pays(b.Key.spot, b.Value.money, number) == 0).ToArray();
            foreach (var b in lost)
            {
                b.Value.pile.Glide.Go(Bank, Quaternion.identity, 0.6f, 0f, true);
                bets.Remove(b.Key);
            }
            if (lost.Length > 0)
                Sound("chips_push", Bank);
            yield return Wait(0.8f);
            foreach (var b in bets.ToArray())
            {
                var pays = Roulette.Pays(b.Key.spot, b.Value.money, number);
                if (b.Key.who == You)
                    back += pays;
                var at = SpotAt(b.Key.spot, b.Key.who);
                Push(pays - b.Value.money, Bank, at + new Vector3(0.045f, 0, 0), false);
                yield return Wait(0.5f);
            }
            if (stake > 0)
            {
                Win(back);
                if (Here)
                    screen.Say(back > stake ? $"You win {Ui.Money(back - stake)}" : back == stake ? "You're even" : $"You lose {Ui.Money(stake - back)}", words);
            }
            yield return Wait(Here && stake > 0 ? 2.2f : 1f);
            foreach (var pile in GetComponentsInChildren<ChipPile>())
                if (pile != hint)
                    pile.Glide.Go(pile.transform.localPosition + new Vector3(0, 0, -0.5f - pile.transform.localPosition.z), Quaternion.identity, 0.5f, 0f, true);
            bets.Clear();
            inPlay = false;
            ShowMoney();
            yield return Wait(0.6f);
            marker.gameObject.SetActive(false);
        }

        /// <summary>One of the others puts something down.</summary>
        void Guess(int who)
        {
            var some = Roulette.spots.Where(s => dice.Next(3) == 0 ? !s.Inside : s.Inside).ToArray();
            guests[who].Reach();
            Put(who, some[dice.Next(some.Length)], Felt.worth[2] * (1 + dice.Next(4)));
        }
    }
}
