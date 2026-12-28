using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DeadSix
{
    /// <summary>No-limit Texas hold'em for six. The rules are in Holdem.cs. You buy chips to play with, and take what's left of them when you leave.</summary>
    public class PokerTable : CasinoTable
    {
        const int You = 0, Small = 25, Big = 50;
        static readonly int[] buyIns = { 1000, 2500, 5000 };

        protected override string Title => "Poker";
        protected override string Rules => $"No limit Texas hold'em. Blinds {Ui.Money(Small)} and {Ui.Money(Big)}. Best five of seven cards wins. Leaving folds your hand. You can choose before your turn.";
        protected override float Cloth => 0.755f;
        protected override Vector3 Seat => places[You].chair;
        protected override (Vector3, Vector3, float) View => (new Vector3(-0.14f, 1.70f, -1.05f), new Vector3(-0.03f, 0.755f, -0.02f), 54f);
        protected override string Stake => me != null && !gone ? $"Your chips: {Ui.Money(me.stack)}" : waiting > 0 ? $"Your chips: {Ui.Money(waiting)}" : "";

        // clockwise, as the cards go round. Cards, bet and chips are on the cloth: x and z
        static readonly (Vector3 chair, float yaw, Vector2 cards, Vector2 bet, Vector2 chips)[] places =
        {
            (new Vector3(-0.45f, 0, -0.98f), 0f, new Vector2(-0.45f, -0.37f), new Vector2(-0.40f, -0.215f), new Vector2(-0.30f, -0.38f)),
            (new Vector3(-1.60f, 0, 0), 90f, new Vector2(-0.95f, 0), new Vector2(-0.72f, 0), new Vector2(-0.95f, -0.16f)),
            (new Vector3(-0.72f, 0, 0.98f), 180f, new Vector2(-0.72f, 0.37f), new Vector2(-0.60f, 0.215f), new Vector2(-0.87f, 0.36f)),
            (new Vector3(0.72f, 0, 0.98f), 180f, new Vector2(0.72f, 0.37f), new Vector2(0.60f, 0.215f), new Vector2(0.57f, 0.38f)),
            (new Vector3(1.60f, 0, 0), -90f, new Vector2(0.95f, 0), new Vector2(0.72f, 0), new Vector2(0.95f, 0.16f)),
            (new Vector3(0.45f, 0, -0.98f), 0f, new Vector2(0.45f, -0.37f), new Vector2(0.40f, -0.215f), new Vector2(0.60f, -0.38f)),
        };

        Holdem game;
        readonly PokerBot[] bots = new PokerBot[6];
        readonly Guest[] guests = new Guest[6];
        readonly List<Glide>[] cards = Enumerable.Range(0, 6).Select(_ => new List<Glide>()).ToArray();
        readonly ChipPile[] bets = new ChipPile[6], stacks = new ChipPile[6];
        readonly string[] did = new string[6];
        string line = "";                                           // what the dealer said last
        readonly List<Glide> board = new List<Glide>();
        ChipPile pot;
        Transform puck;
        Holdem.Player me;                                           // you, in the hand being played
        bool gone;                                                  // you left while all in: the hand is played to its end
        int waiting, counted, raise;                                // waiting: chips for the next hand; counted: your chips as Profile knows them
        bool asked, shown;
        enum Early { Nothing, Fold, Call }
        Early early;                                                // what you chose before your turn: it's played the moment your turn comes
        int earlyPays;                                              // and what a call cost when you chose it. If that changes, the choice is gone

        Vector3 At(Vector2 p, float up = 0f) => On(p.x, p.y, up);
        Vector3 Dealer => On(0f, 0.40f, 0.03f);
        Vector3 Pot => On(0f, -0.055f);
        Vector3 BoardAt(int i) => On((i - 2) * 0.076f, 0.07f);
        static string Name(int seat) => seat == You ? "You" : Guest.names[4 + seat];

        protected override void Guests()
        {
            game = new Holdem(6, Small, Big, dice);
            for (var s = 1; s < 6; s++)
            {
                bots[s] = new PokerBot(dice);
                game.seats[s] = new Holdem.Player { name = Name(s), stack = (40 + dice.Next(120)) * Holdem.Chip };
                guests[s] = Guest.Make(4 + s, transform, places[s].chair, places[s].yaw, new SoldierBody.Chair { seat = 0.47f, edge = 0.79f, away = 0.40f });
            }
            puck = Felt.Disc("Dealer button", transform, 0.026f, 0.008f, new Color(0.92f, 0.90f, 0.84f));
            puck.localPosition = Puck(5);
            Chips();
        }

        Vector3 Puck(int seat) => At(Vector2.Lerp(places[seat].bet, places[seat].chips, 0.45f) + (places[seat].chips - places[seat].cards) * 0.35f, 0.004f);

        // ================================================================= your chips
        protected override void Sat() => Ask();

        /// <summary>How much you want to play with.</summary>
        void Ask()
        {
            asked = true;
            screen.Hand(null, "");
            screen.Board(null);
            screen.Say("Buy your chips", Me.cash < buyIns[0] ? $"You need at least {Ui.Money(buyIns[0])}" : "You take what's left of them back when you leave the table");
            screen.Row(buyIns.Select(b => (Ui.Money(b), TableScreen.green, b <= Me.cash ? (System.Action)(() => Buy(b)) : null)).ToArray());
        }

        void Buy(int money)
        {
            if (waiting > 0 || !Move(money))
                return;
            waiting = money;
            Sound("chips_push", At(places[You].chips));
            screen.Row();
            screen.Say("You're in with the next hand");
            ShowMoney();
        }

        /// <summary>Profile knows how many chips you have on the table.</summary>
        void Count()
        {
            if (me == null || gone)
                return;
            Me.atTable += me.stack - counted;
            counted = me.stack;
            Me.Save();
            ShowMoney();
        }

        protected override void Up()
        {
            if (waiting > 0)
                Move(-waiting);
            waiting = 0;
            asked = false;
            early = Early.Nothing;
            if (me == null)
                return;
            var allIn = me.AllIn;
            Me.atTable -= counted;
            Me.cash += counted;
            counted = me.stack = 0;
            if (game.over || !me.In)
            {
                me = null;
                return;
            }
            if (allIn)
            {
                gone = true;                                        // nothing left to decide: you hear how it ended
                return;
            }
            if (game.turn == You)
                game.Fold();
            me.folded = true;
            Throw(You);
        }

        void Chips()
        {
            for (var s = 0; s < 6; s++)
            {
                var p = game.seats[s];
                if (!stacks[s])
                    stacks[s] = ChipPile.Make(transform, At(places[s].chips), places[s].yaw, true);
                stacks[s].Set(p?.stack ?? 0);
                if (!bets[s])
                    bets[s] = ChipPile.Make(transform, At(places[s].bet), places[s].yaw);
                bets[s].Set(p?.bet ?? 0);
            }
            Count();
        }

        void Say(string words, string more = "")
        {
            if (Here && !asked)
                screen.Say(line = words, more);
        }

        /// <summary>Your cards on the screen, and what they make.</summary>
        void ShowCards()
        {
            if (!Here || asked)
                return;
            screen.Board(game.board, game.PotNow);
            var has = me != null && me.In && me.cards.Count == 2;
            screen.Hand(has ? me.cards : null, has && game.board.Count >= 3 ? "You have " + PokerHand.Name(game.Strength(You)) : "");
        }

        // ================================================================= a hand
        protected override IEnumerator Round()
        {
            // who's in
            if (me != null && (me.stack == 0 || !Here))
            {
                me = null;
                if (Here)
                    Ask();
            }
            gone = shown = false;
            early = Early.Nothing;
            if (waiting > 0)
            {
                me = new Holdem.Player { name = "You", stack = waiting };
                counted = waiting;
                waiting = 0;
                asked = false;
            }
            game.seats[You] = me;
            for (var s = 1; s < 6; s++)
                if (game.seats[s].stack < Big * 4)
                    game.seats[s].stack += (60 + dice.Next(60)) * Holdem.Chip;      // they buy more
            for (var s = 0; s < 6; s++)
                did[s] = "";

            game.Begin();
            puck.gameObject.GetComponent<Glide>().Go(Puck(game.button), Quaternion.identity, 0.6f, 0.03f);
            Say("A new hand", $"{Who(game.button)} the dealer button");
            Sound("card_shuffle", Dealer, -10f);
            yield return Wait(2.2f);
            (did[game.smallAt], did[game.bigAt]) = ("small blind", "big blind");
            Chips();
            ChipSound(Pot);
            yield return Wait(0.4f);
            foreach (var (seat, card) in game.Deal())
            {
                var n = cards[seat].Count;
                var side = Quaternion.Euler(0, places[seat].yaw, 0) * new Vector3((n - 0.5f) * 0.034f, n * 0.0006f, 0);
                cards[seat].Add(Deal(card, Dealer, At(places[seat].cards) + side, places[seat].yaw + (n - 0.5f) * 9f, false, 0.32f));
                yield return Wait(0.13f);
            }
            yield return Wait(0.3f);
            ShowCards();

            while (true)
            {
                while (game.turn >= 0 && game.Left > 1)
                    yield return Act();
                yield return Collect();
                if (game.Left < 2 || game.board.Count == 5)
                    break;
                if (game.RunsOut && !shown)
                    yield return Show(true);
                yield return Street();
            }
            if (game.Left > 1 && !shown)
                yield return Show(false);
            yield return PayOut();
        }

        static string Who(int seat) => seat == You ? "You have" : Name(seat) + " has";
        static string Does(int seat, string mine, string theirs) => seat == You ? "You " + mine : Name(seat) + " " + theirs;

        IEnumerator Act()
        {
            var s = game.turn;
            var p = game.Turn;
            int before = p.bet, called = game.toCall;
            if (s == You)
            {
                var chosen = Here ? early : Early.Nothing;
                early = Early.Nothing;
                if (chosen == Early.Fold)
                    game.Fold();
                else if (chosen == Early.Call && game.ToPay == earlyPays)
                    game.Call();
                else
                {
                    raise = 0;
                    Choices();
                    while (Here && game.turn == You)
                        yield return null;
                }
                if (Here)
                {
                    screen.Row();
                    screen.Side(false);
                }
            }
            else
            {
                Say($"{Name(s)} is thinking", game.PotNow > 0 ? $"Pot {Ui.Money(game.PotNow)}" : "");
                Ahead();
                yield return Wait(me != null && me.In ? Random.Range(0.7f, 1.8f) : Random.Range(0.35f, 0.8f));
                if (game.turn != s || game.Left < 2)
                    yield break;                                    // you left, and that ended it
                bots[s].Act(game);
                guests[s].Reach();
            }
            if (p.folded)
            {
                did[s] = "folds";
                if (cards[s].Count > 0)
                    Throw(s);
            }
            else if (p.bet == before)
                did[s] = "checks";
            else
                did[s] = p.stack == 0 ? "ALL IN" : p.bet > called ? called == 0 ? "bets" : "raises" : "calls";
            Chips();
            if (p.bet > before)
                Sound(p.stack == 0 ? "chips_push" : "chip" + Random.Range(1, 4), At(places[s].bet));
            ShowCards();
            Ahead();
            yield return Wait(0.35f);
        }

        /// <summary>
        /// While the others play, you can already say what you'll do: fold, or check or call what it costs now. It's played the moment your
        /// turn comes. Pressing it again takes it back. A check or call is forgotten when somebody bets or raises before that: you never pay
        /// more than the button said. A fold stays.
        /// </summary>
        void Ahead()
        {
            if (!Here || asked || game.turn == You)
                return;
            if (me == null || gone || !me.In || me.stack == 0 || game.turn < 0 || game.Left < 2)
            {
                early = Early.Nothing;                              // the street is over, or you're not in it: nothing to choose
                screen.Row();
                return;
            }
            var pay = game.Owes(You);
            if (early == Early.Call && pay != earlyPays)
                early = Early.Nothing;
            void Choose(Early what)
            {
                early = early == what ? Early.Nothing : what;
                earlyPays = pay;
                Ahead();
            }
            // in the places of the buttons on your turn, so a click that comes a moment late doesn't do something else
            screen.Row(("PRE-FOLD", early == Early.Fold ? Style.chosen : Style.red, () => Choose(Early.Fold)),
                (pay == 0 ? "PRE-CHECK" : "PRE-CALL " + Ui.Money(pay), early == Early.Call ? Style.chosen : Style.plain, () => Choose(Early.Call)),
                ("RAISE", Style.plain, null));
            screen.Say(line, early == Early.Fold ? "You fold when it's your turn" : early == Early.Call ? pay == 0 ? "You check when it's your turn" : $"You call {Ui.Money(pay)} when it's your turn" : $"Pot {Ui.Money(game.PotNow)}");
        }

        /// <summary>Your cards or somebody's go to the dealer.</summary>
        void Throw(int seat) => Sweep(cards[seat], Dealer);

        void Choices()
        {
            if (!Here)
                return;
            var pay = game.ToPay;
            screen.Say(pay > 0 ? $"{Ui.Money(pay)} to call" : "Your turn", $"Pot {Ui.Money(game.PotNow)}");
            var may = game.Raise(out var least, out var most);
            if (raise == 0)
                raise = Mathf.Min(Mathf.Max(least, game.toCall + Big * 2), most);
            raise = Mathf.Clamp(raise, least, most);
            screen.Row(("FOLD", Style.red, () => game.Fold()),
                (pay == 0 ? "CHECK" : pay == me.stack ? "ALL IN " + Ui.Money(pay) : "CALL " + Ui.Money(pay), Style.plain, () => game.Call()),
                (raise == most ? "ALL IN " + Ui.Money(most) : (game.toCall == 0 ? "BET " : "RAISE TO ") + Ui.Money(raise), TableScreen.green, may ? () => game.RaiseTo(raise) : null));
            var side = screen.Side(may);
            if (!may)
                return;
            void Set(string words, float x, float y, float wide, int to) => Ui.Button(side, words, x, y, wide, 50, Style.plain, () =>
            {
                raise = Mathf.Clamp(to / Holdem.Chip * Holdem.Chip, least, most);
                if (to >= most)
                    raise = most;
                Choices();
            }, 18);
            var whole = game.PotNow + pay;                          // a raise by the pot: call first, then as much as is in there
            Ui.Words(side, game.toCall == 0 ? "Your bet" : "Raise to", 286, 18, 120, 18, MenuScreen.dim);
            Set("-", 396, 14, 56, raise - Big);
            Ui.Words(side, Ui.Money(raise), 458, 20, 130, 24, MenuScreen.gold, true).alignment = TextAnchor.MiddleCenter;
            Set("+", 594, 14, 56, raise + Big);
            Set("MIN", 286, 72, 84, least);
            Set("HALF POT", 376, 72, 110, game.toCall + whole / 2);
            Set("POT", 492, 72, 74, game.toCall + whole);
            Set("ALL IN", 572, 72, 78, most);
        }

        /// <summary>What nobody called goes back, and the rest to the middle.</summary>
        IEnumerator Collect()
        {
            var (seat, back) = game.GiveBack();
            if (back > 0)
            {
                Say($"{Ui.Money(back)} that nobody called {(seat == You ? "comes back to you" : "goes back to " + Name(seat))}");
                Chips();
                yield return Wait(0.5f);
            }
            var any = false;
            for (var s = 0; s < 6; s++)
                if (bets[s].money > 0)
                {
                    any = true;
                    Push(bets[s].money, At(places[s].bet), Pot, true);
                    bets[s].Set(0);
                }
            if (any)
                yield return Wait(0.45f);
            if (!pot)
                pot = ChipPile.Make(transform, Pot, 0f);
            pot.Set(game.PotNow);
        }

        IEnumerator Street()
        {
            for (var s = 0; s < 6; s++)
                if (did[s] != "folds" && did[s] != "ALL IN" && !shown)
                    did[s] = "";
            var first = game.board.Count;
            var news = game.Street();
            var burned = Deal(game.burned[game.burned.Count - 1], Dealer, On(-0.30f + game.burned.Count * 0.012f, 0.30f, game.burned.Count * 0.0005f), 8f, false);
            board.Add(burned);
            yield return Wait(0.35f);
            for (var i = 0; i < news.Length; i++)
            {
                board.Add(Deal(news[i], Dealer, BoardAt(first + i), 0f, true));
                yield return Wait(0.25f);
            }
            Say(first == 0 ? "The flop" : first == 3 ? "The turn" : "The river", $"Pot {Ui.Money(game.PotNow)}");
            ShowCards();
            if (shown)
                Hands();
            yield return Wait(shown ? 1.6f : 0.6f);
        }

        /// <summary>Everybody who's left turns their cards over, whoever bet last first.</summary>
        IEnumerator Show(bool early)
        {
            shown = true;
            Say(early ? "Nobody can bet any more: the cards are shown" : "Showdown");
            foreach (var s in game.ShowOrder())
            {
                for (var i = 0; i < cards[s].Count; i++)
                    if (cards[s][i])
                    {
                        var side = Quaternion.Euler(0, places[s].yaw, 0) * new Vector3((i - 0.5f) * 0.067f, i * 0.0006f, 0);
                        cards[s][i].Go(At(places[s].cards) + side, Lying(places[s].yaw, true), 0.35f, 0.05f);
                    }
                Sound("card_flip", At(places[s].cards));
                yield return Wait(0.55f);
            }
            Hands();
            yield return Wait(0.8f);
        }

        void Hands()
        {
            for (var s = 0; s < 6; s++)
                if (game.seats[s] != null && game.seats[s].In && game.board.Count >= 3)
                    did[s] = PokerHand.Name(game.Strength(s));
        }

        IEnumerator PayOut()
        {
            var showdown = game.Left > 1;
            var mine = game.seats[You];
            var pots = game.Pay();
            for (var i = 0; i < pots.Count; i++)
            {
                var w = pots[i].winners;
                var name = pots.Count == 1 ? "the pot" : i == 0 ? "the main pot" : pots.Count == 2 ? "the side pot" : $"side pot {i}";
                var who = w.Count == 1 ? Does(w[0], "win", "wins") : string.Join(" and ", w.OrderBy(s => s).Select(Name)) + " share";
                var best = showdown ? PokerHand.Name(game.Strength(w[0])) : "";     // two hands can have the same name, and still one of them wins
                var kicker = pots[i].players.Any(s => !w.Contains(s) && showdown && PokerHand.Name(game.Strength(s)) == best) ? " and the better high card" : "";
                Say($"{who} {name}, {Ui.Money(pots[i].money)}", !showdown ? "Everybody else folded" : pots[i].players.Count > 1 ? $"with {best}{kicker}" : "nobody else is in it");
                pot.Set(pots.Skip(i + 1).Sum(p => p.money));
                foreach (var s in w)
                    Push(pots[i].money / w.Count, Pot, At(places[s].chips), true, 0.6f);
                Sound("chips_push", Pot);
                yield return Wait(showdown ? 2.6f : 1.4f);
            }
            if (gone && mine != null)
            {
                Win(mine.stack);
                mine.stack = 0;
                me = null;
                gone = false;
            }
            Chips();
            ShowCards();
            yield return Wait(0.4f);
            for (var s = 0; s < 6; s++)
            {
                Throw(s);
                did[s] = "";
            }
            Sweep(board, Dealer);
            pot.Set(0);
            if (Here && !asked)
            {
                screen.Hand(null, "");
                screen.Board(System.Array.Empty<Card>());
            }
            yield return Wait(0.7f);
        }

        protected override void Seen(Camera cam, bool mouse)
        {
            for (var s = 0; s < 6; s++)
            {
                var p = game.seats[s];
                if (p == null)
                    continue;
                var at = At(places[s].cards) + Quaternion.Euler(0, places[s].yaw, 0) * (s is 1 or 4 ? new Vector3(-0.15f, 0, 0.03f) : new Vector3(0, 0, s == You || s == 5 ? 0.10f : -0.10f));
                Hang(cam, at, $"{Name(s)}  {Ui.Money(p.stack)}{(did[s] == "" ? "" : "\n" + did[s])}", s == game.turn ? MenuScreen.gold : p.folded ? MenuScreen.dim : (Color?)null);
                if (bets[s].money > 0)
                    Hang(cam, At(places[s].bet) + new Vector3(s == 5 ? -0.075f : 0.075f, 0, 0), Ui.Money(bets[s].money));
            }
            if (pot && pot.money > 0)
                Hang(cam, Pot + new Vector3(0, 0, -0.065f), $"Pot {Ui.Money(pot.money)}", MenuScreen.gold);
        }
    }
}
