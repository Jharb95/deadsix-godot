using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DeadSix
{
    /// <summary>Blackjack for five, you in the middle. The rules are in Blackjack.cs. Nobody hurries you: the cards wait for your bet.</summary>
    public class BlackjackTable : CasinoTable
    {
        const int You = 2, Least = 25, Most = 5000;
        const float Shift = 0.019f, Climb = 0.012f;                 // each card lies this much to the right of and above the one before
        static readonly int[] others = { 0, 1, 3 };                 // the last seat stays free

        protected override string Title => "Blackjack";
        protected override string Rules => $"Bets from {Ui.Money(Least)} to {Ui.Money(Most)}. Six decks. Blackjack pays 3 to 2. The dealer stands on every 17.";
        protected override float Cloth => 0.92f;
        protected override Vector3 Seat => Stool(You);
        protected override (Vector3, Vector3, float) View => (new Vector3(0, 1.70f, -0.86f), new Vector3(0, 0.92f, 0.03f), 51f);
        protected override string Stake => played > 0 ? $"In play: {Ui.Money(played)}" : bet > 0 ? $"Your bet: {Ui.Money(bet)}" : "";

        Blackjack game;
        readonly Dictionary<Blackjack.Hand, List<Glide>> cards = new Dictionary<Blackjack.Hand, List<Glide>>();
        readonly Dictionary<Blackjack.Hand, ChipPile> bets = new Dictionary<Blackjack.Hand, ChipPile>();
        readonly Dictionary<Blackjack.Hand, string> ends = new Dictionary<Blackjack.Hand, string>();
        readonly List<Glide> bank = new List<Glide>();
        readonly Guest[] guests = new Guest[5];
        ChipPile mine;                                              // your bet before the cards
        int bet, last, played;                          // last: what you bet before; played: in play now
        bool betting, go, holeUp;
        Blackjack.Move? choice;
        bool? insure;

        static float Angle(int seat) => (2 - seat) * 34f;           // the first to act sits at the dealer's left
        static Vector3 Stool(int seat) => new Vector3(Mathf.Sin(Angle(seat) * Mathf.Deg2Rad) * 1.5f, 0, 0.40f - Mathf.Cos(Angle(seat) * Mathf.Deg2Rad) * 1.45f);
        static Vector3 Side(int seat) => Quaternion.Euler(0, -Angle(seat), 0) * Vector3.right;

        Vector3 Shoe => On(0.70f, 0.33f, 0.09f);
        Vector3 Used => On(-0.74f, 0.40f, 0.03f);
        Vector3 Bank => On(0f, 0.46f, 0.02f);
        Vector3 Pot => On(0f, 0.258f);

        Vector3 BetAt(int seat, int hand = 0, int of = 1)
        {
            var a = Angle(seat) * Mathf.Deg2Rad;
            return On(Mathf.Sin(a) * 0.80f, 0.44f - Mathf.Cos(a) * 0.72f) + Side(seat) * ((hand - (of - 1) / 2f) * 0.10f);
        }

        Vector3 CardAt(int seat, int hand, int of, int card)
        {
            var a = Angle(seat) * Mathf.Deg2Rad;
            var turn = Quaternion.Euler(0, -Angle(seat), 0);
            return On(Mathf.Sin(a) * 0.60f, 0.44f - Mathf.Cos(a) * 0.555f, card * 0.0007f + hand * 0.004f)
                + turn * new Vector3((hand - (of - 1) / 2f) * 0.115f + (card - 0.5f) * Shift, 0, card * Climb);
        }

        Vector3 DealerAt(int card) => On(-0.035f + card * 0.070f, 0.345f, card * 0.0004f);

        protected override void Guests()
        {
            game = new Blackjack(5, dice);
            foreach (var s in others)
                guests[s] = Guest.Make(s, transform, Stool(s), -Angle(s), new SoldierBody.Chair { seat = 0.76f, edge = 0.95f, away = 0.42f, feet = 0.24f });
        }

        // ================================================================= your buttons
        protected override void Sat()
        {
            if (betting)
                Bets();
            else
                screen.Say("They're still playing", "You're in with the next hand");
        }

        protected override void Up()
        {
            if (bet > 0)
                Move(-bet);
            bet = 0;
            Clear(mine);
            (choice, insure) = (null, null);
        }

        void Bets()
        {
            if (bet == 0)
                screen.Say("Place your bet", $"The table takes {Ui.Money(Least)} to {Ui.Money(Most)}");
            else
                screen.Say($"Your bet is {Ui.Money(bet)}", "Press DEAL when you're ready");
            screen.Chips(Mathf.Min(Me.cash, Most - bet), Add);
            screen.Row(("Take back", Style.plain, bet > 0 ? () => Add(-bet) : null),
                ("Same bet", Style.plain, bet == 0 && last > 0 && last <= Me.cash ? () => Add(last) : null),
                ("DEAL", TableScreen.green, bet >= Least ? () => go = true : null));
            ShowMoney();
        }

        void Add(int money)
        {
            if (!betting || bet + money > Most || !Move(money))
                return;
            bet += money;
            if (!mine)
                mine = ChipPile.Make(transform, BetAt(You), 0f);
            mine.Set(bet);
            ChipSound(BetAt(You));
            Bets();
        }

        void Choices()
        {
            var h = game.Playing(You);
            var hands = game.seats[You].hands;
            var which = hands.Count > 1 ? $"Hand {hands.IndexOf(h) + 1} of {hands.Count}: " : "";
            screen.Say($"{which}{Words(h)} against {(Blackjack.Worth(game.dealer[0]) == 1 ? "an ace" : "a " + Card.Name(game.dealer[0].rank))}", "What do you do?");
            (string, Color, System.Action) Button(string words, Color color, Blackjack.Move move) =>
                (words, color, game.Can(You, move, Me.cash) ? () => choice = move : null);
            // SPLIT and DOUBLE are only there when you can: STAND and HIT stay where they are, at the right
            var row = new List<(string, Color, System.Action)>();
            if (game.Can(You, Blackjack.Move.Split, Me.cash))
                row.Add(Button("SPLIT", Style.plain, Blackjack.Move.Split));
            if (game.Can(You, Blackjack.Move.Double, Me.cash))
                row.Add(Button("DOUBLE", Style.plain, Blackjack.Move.Double));
            row.Add(Button("STAND", Style.red, Blackjack.Move.Stand));
            row.Add(Button("HIT", TableScreen.green, Blackjack.Move.Hit));
            screen.Row(row.ToArray());
        }

        static string Words(Blackjack.Hand h) => h.Natural ? "Blackjack" : (h.Soft && h.Total < 21 ? "soft " : "") + h.Total;

        // ================================================================= a hand
        protected override IEnumerator Round()
        {
            game.Clear();
            ends.Clear();
            holeUp = go = false;
            betting = true;
            foreach (var s in others)
            {
                yield return Wait(0.25f);
                game.Bet(s, Felt.worth[2] * new[] { 1, 2, 2, 4, 4, 8 }[dice.Next(6)]);
                var h = game.seats[s].hands[0];
                guests[s].Reach();
                bets[h] = Push(h.bet, BetAt(s) + Quaternion.Euler(0, -Angle(s), 0) * new Vector3(0, 0, -0.2f), BetAt(s), false);
            }
            if (Here)
                Bets();
            for (var left = 4f; Here ? !go : left > 0f; left -= Time.deltaTime)
                yield return null;
            betting = false;
            if (Here)
            {
                game.Bet(You, bet);
                var h = game.seats[You].hands[0];
                (bets[h], mine) = (mine, null);
                (played, last) = (bet, bet);
                Me.atTable -= bet;                                  // it's in play now
                Me.Save();
                bet = 0;
                screen.Chips(0, null);
                screen.Row();
                screen.Say("No more bets");
                ShowMoney();
            }

            foreach (var (seat, card) in game.Deal())
            {
                Place(seat, card, seat >= 0 || bank.Count == 0);
                yield return Wait(0.30f);
            }
            yield return Wait(0.35f);

            if (game.OffersInsurance)
                yield return Insurance();
            var over = false;
            if (game.Peeks)
            {
                Say("The dealer looks at the other card");
                yield return Wait(1.1f);
                over = game.DealerNatural;
            }
            if (played > 0 && game.seats[You].insurance > 0 && !over)
                Say("No blackjack: the insurance is lost");
            if (!over)
                for (var s = 0; s < 5; s++)
                    if (game.seats[s].In)
                        yield return PlaySeat(s);

            TurnOver(bank[1], 0f);
            holeUp = true;
            yield return Wait(0.7f);
            while (!over && game.DealerMustPlay && game.DealerDraws)
            {
                Place(-1, game.DrawForDealer(), true);
                yield return Wait(0.8f);
            }
            yield return Settle();
            if (game.NeedsShuffle)
            {
                Say("The cut card is out: the dealer shuffles all six decks");
                Sound("card_shuffle", Shoe);
                yield return Wait(2.6f);
                game.shoe.Shuffle();
            }
        }

        void Say(string words, string more = "")
        {
            if (Here)
                screen.Say(words, more);
        }

        void Place(int seat, Card card, bool up)
        {
            if (seat < 0)
            {
                bank.Add(Deal(card, Shoe, DealerAt(bank.Count), 0f, up));
                return;
            }
            var h = game.seats[seat].hands[0];
            Give(seat, h, card);
        }

        void Give(int seat, Blackjack.Hand h, Card card)
        {
            if (!cards.TryGetValue(h, out var all))
                cards[h] = all = new List<Glide>();
            var hands = game.seats[seat].hands;
            all.Add(Deal(card, Shoe, CardAt(seat, hands.IndexOf(h), hands.Count, all.Count), -Angle(seat), true));
        }

        IEnumerator Insurance()
        {
            if (!Here || played == 0)
                yield break;
            var price = Mathf.Min(played / 2, Me.cash);
            insure = null;
            screen.Say("Insurance?", $"It costs {Ui.Money(price)} and pays 2 to 1 if the dealer has a blackjack");
            screen.Row(("NO", Style.red, () => insure = false), ("YES", TableScreen.green, price > 0 ? () => insure = true : null));
            while (Here && insure == null)
                yield return null;
            if (!Here)
                yield break;
            screen.Row();
            if (insure != true)
                yield break;
            Me.cash -= price;
            game.seats[You].insurance = price;
            played += price;
            Me.Save();
            ShowMoney();
            insured = Push(price, BetAt(You) + Vector3.back * 0.15f, On(0.10f, -0.045f), false);
        }

        ChipPile insured;

        IEnumerator PlaySeat(int s)
        {
            if (s != You || Here)
                yield return Wait(0.3f);
            while (game.Playing(s) is Blackjack.Hand h)
            {
                Blackjack.Move move;
                if (s != You)
                {
                    yield return Wait(Random.Range(0.6f, 1.2f));
                    move = game.Advice(s, 100000);
                    guests[s].Reach();
                }
                else if (Here && played > 0)
                {
                    choice = null;
                    if (!game.Can(s, Blackjack.Move.Hit, 0))
                        choice = Blackjack.Move.Stand;
                    else
                        Choices();
                    while (Here && choice == null)
                        yield return null;
                    move = Here ? choice.Value : Blackjack.Move.Stand;
                    if (Here)
                        screen.Row();
                }
                else
                    move = Blackjack.Move.Stand;                    // you left
                yield return Do(s, h, move);
            }
        }

        IEnumerator Do(int s, Blackjack.Hand h, Blackjack.Move move)
        {
            var hands = game.seats[s].hands;
            if (s == You && (move == Blackjack.Move.Double || move == Blackjack.Move.Split))
            {
                Me.cash -= h.bet;
                played += h.bet;
                Me.Save();
            }
            var before = h.bet;
            game.Do(s, move);
            if (s == You)
                ShowMoney();
            var from = BetAt(s) + Quaternion.Euler(0, -Angle(s), 0) * new Vector3(0, 0, -0.2f);
            switch (move)
            {
                case Blackjack.Move.Hit:
                    Give(s, h, h.cards[h.cards.Count - 1]);
                    break;
                case Blackjack.Move.Double:
                    Push(before, from, bets[h].transform.localPosition, true, 0.3f);
                    yield return Wait(0.3f);
                    bets[h].Set(h.bet);
                    Give(s, h, h.cards[h.cards.Count - 1]);
                    break;
                case Blackjack.Move.Split:
                    var other = hands[hands.IndexOf(h) + 1];
                    cards[other] = new List<Glide> { cards[h][1] };
                    cards[h].RemoveAt(1);
                    bets[other] = Push(other.bet, from, BetAt(s, hands.IndexOf(other), hands.Count), false);
                    for (var i = 0; i < hands.Count; i++)           // they all make room
                    {
                        if (!bets.TryGetValue(hands[i], out var pile))      // lost already
                            continue;
                        pile.Glide.Go(BetAt(s, i, hands.Count), Quaternion.identity, 0.35f);
                        for (var c = 0; c < cards[hands[i]].Count; c++)
                            cards[hands[i]][c].Go(CardAt(s, i, hands.Count, c), Lying(-Angle(s), true), 0.35f);
                    }
                    yield return Wait(0.45f);
                    Give(s, h, h.cards[1]);
                    yield return Wait(0.4f);
                    Give(s, other, other.cards[1]);
                    break;
                default:
                    yield break;
            }
            yield return Wait(0.45f);
            if (!h.Bust)
                yield break;
            ends[h] = "BUST";
            if (s == You)
                Say($"{h.Total}: that's too many");
            Lose(h);
            yield return Wait(0.5f);
        }

        void Lose(Blackjack.Hand h)
        {
            if (bets.TryGetValue(h, out var pile) && pile)
            {
                pile.Glide.Go(Bank, Quaternion.identity, 0.45f, 0f, true);
                ChipSound(Bank);
            }
            bets.Remove(h);
        }

        IEnumerator Settle()
        {
            int back = 0, bankHas = Blackjack.Value(game.dealer, out _);
            var dealer = game.DealerNatural ? "The dealer has a blackjack" : bankHas > 21 ? $"The dealer has {bankHas}: too many" : $"The dealer has {bankHas}";
            Say(dealer);
            var secure = game.SettleInsurance(You);
            back += secure;
            if (insured)
            {
                if (secure > 0)
                    Push(secure, Bank, BetAt(You) + Vector3.back * 0.2f, true);
                insured.Glide.Go(Bank, Quaternion.identity, 0.4f, 0f, true);
                insured = null;
            }
            yield return Wait(0.5f);
            for (var s = 0; s < 5; s++)
                foreach (var h in game.seats[s].hands)
                {
                    var pays = game.Settle(h);
                    if (s == You)
                        back += pays;
                    if (h.Bust)
                        continue;
                    ends[h] = h.end switch { Blackjack.End.Blackjack => "BLACKJACK", Blackjack.End.Won => "WINS", Blackjack.End.Push => "PUSH", _ => "LOSES" };
                    if (h.end == Blackjack.End.Lost)
                        Lose(h);
                    else if (pays > h.bet)
                        bets[h].Set(pays);
                    if (h.end != Blackjack.End.Lost)
                        ChipSound(BetAt(s));
                    yield return Wait(0.18f);
                }
            if (played > 0)
            {
                var won = back - played;
                played = 0;
                Win(back);
                Say(won > 0 ? $"You win {Ui.Money(won)}" : won < 0 ? $"You lose {Ui.Money(-won)}" : "Push: your bet comes back", dealer);
                if (won > 0 && Here)
                    Sound("chips_push", BetAt(You));
            }
            yield return Wait(Here ? 2.2f : 1.5f);
            for (var s = 0; s < 5; s++)
                foreach (var h in game.seats[s].hands)
                    if (bets.TryGetValue(h, out var pile))
                        pile.Glide.Go(BetAt(s) + Quaternion.Euler(0, -Angle(s), 0) * new Vector3(0, 0, -0.24f), Quaternion.identity, 0.45f, 0f, true);
            foreach (var c in cards.Values)
                Sweep(c, Used);
            Sweep(bank, Used);
            cards.Clear();
            bets.Clear();
            ends.Clear();
            holeUp = false;
            yield return Wait(0.6f);
        }

        protected override void Seen(Camera cam, bool mouse)
        {
            if (played + bet > 0)                                   // what you have riding on this hand: under the dealer's cards, over the lettering
                Hang(cam, Pot, $"Pot {Ui.Money(played > 0 ? played : bet)}", MenuScreen.gold);
            if (bank.Count > 0)
                Hang(cam, DealerAt(0) + new Vector3(0.035f * Mathf.Max(1, bank.Count - 1), 0, 0.085f), "Dealer " + (holeUp ? Blackjack.Value(game.dealer, out _) : Blackjack.Value(game.dealer.Take(1), out _)), MenuScreen.gold);
            for (var s = 0; s < 5; s++)
            {
                var hands = game.seats[s].hands;
                for (var i = 0; i < hands.Count; i++)
                {
                    if (!cards.TryGetValue(hands[i], out var all) || all.Count < 1)
                        continue;
                    var words = ends.TryGetValue(hands[i], out var end) ? $"{hands[i].Total} {end}" : Words(hands[i]);
                    var turn = hands.Count > 1 && game.Playing(s) == hands[i] && s == You;
                    Hang(cam, CardAt(s, i, hands.Count, 0) + Quaternion.Euler(0, -Angle(s), 0) * new Vector3(Shift / 2f, 0, 0.074f + all.Count * Climb), words, end is "WINS" or "BLACKJACK" ? MenuScreen.gold : turn ? Style.On(Style.plain) : (Color?)null);
                }
            }
        }
    }
}
