using System;
using System.Collections.Generic;
using System.Linq;

namespace DeadSix
{
    /// <summary>
    /// The rules of blackjack as casinos play it from a shoe, without anything you can see (that's BlackjackTable):
    ///   six decks of 52 cards, shuffled again after the hand in which the cut card came out, with a deck and a half left
    ///   everybody gets a card, the dealer gets one face up, everybody a second one, the dealer one face down
    ///   an ace is 11, or 1 if that would be too many; an ace and a ten-card is a blackjack, and pays 3 to 2
    ///   the dealer looks for a blackjack under an ace or a ten first, draws to 16 and stands on every 17
    ///   double down on any two cards, also after a split: one more card, and that's it
    ///   split two cards of the same value, up to four hands. Split aces get one card each, and 21 on them isn't a blackjack
    ///   insurance, up to half your bet, when the dealer shows an ace: pays 2 to 1
    /// </summary>
    public class Blackjack
    {
        public const int Decks = 6, CutAt = 78, MostHands = 4;

        public enum Move { Hit, Stand, Double, Split }
        public enum End { Lost, Push, Won, Blackjack }

        public class Hand
        {
            public readonly List<Card> cards = new List<Card>();
            public int bet;
            public bool split, aces, doubled, done;       // split: one of several; aces: from two aces, so it gets no more cards
            public End end;

            public int Total => Value(cards, out _);
            public bool Soft => Value(cards, out var soft) <= 21 && soft;
            public bool Bust => Total > 21;
            public bool Natural => cards.Count == 2 && Total == 21 && !split;
        }

        public class Seat
        {
            public readonly List<Hand> hands = new List<Hand>();
            public int insurance;
            public bool In => hands.Count > 0;
        }

        public readonly Seat[] seats;
        public readonly List<Card> dealer = new List<Card>();
        public readonly Deck shoe;

        public Blackjack(int seats, Random dice)
        {
            this.seats = Enumerable.Range(0, seats).Select(_ => new Seat()).ToArray();
            shoe = new Deck(Decks, dice);
        }

        /// <summary>What these cards are worth, with as many aces for 11 as fit. soft: one of them counts 11.</summary>
        public static int Value(IEnumerable<Card> cards, out bool soft)
        {
            var sum = 0;
            var aces = false;
            foreach (var c in cards)
            {
                sum += Worth(c);
                aces |= c.rank == 14;
            }
            soft = aces && sum + 10 <= 21;
            return soft ? sum + 10 : sum;
        }

        /// <summary>One card, with the ace for 1.</summary>
        public static int Worth(Card c) => c.rank == 14 ? 1 : Math.Min(c.rank, 10);

        public bool NeedsShuffle => shoe.Left <= CutAt;

        /// <summary>The table is empty again.</summary>
        public void Clear()
        {
            foreach (var s in seats)
            {
                s.hands.Clear();
                s.insurance = 0;
            }
            dealer.Clear();
        }

        /// <summary>Only before the cards.</summary>
        public void Bet(int seat, int money)
        {
            seats[seat].hands.Clear();
            if (money > 0)
                seats[seat].hands.Add(new Hand { bet = money });
        }

        /// <summary>The first cards, one after the other. The seat is -1 for the dealer, whose second card is face down.</summary>
        public IEnumerable<(int seat, Card card)> Deal()
        {
            for (var round = 0; round < 2; round++)
            {
                for (var i = 0; i < seats.Length; i++)
                    if (seats[i].In)
                    {
                        var c = shoe.Draw();
                        seats[i].hands[0].cards.Add(c);
                        yield return (i, c);
                    }
                dealer.Add(shoe.Draw());
                yield return (-1, dealer[round]);
            }
            foreach (var s in seats)
                if (s.In && s.hands[0].Natural)
                    s.hands[0].done = true;
        }

        public bool OffersInsurance => dealer[0].rank == 14;
        public bool Peeks => Worth(dealer[0]) == 1 || Worth(dealer[0]) == 10;
        public bool DealerNatural => dealer.Count == 2 && Value(dealer, out _) == 21;

        /// <summary>The hand of this seat that is being played, or null when it's done.</summary>
        public Hand Playing(int seat) => seats[seat].hands.FirstOrDefault(h => !h.done);

        /// <param name="money">what this player still has beside their bets</param>
        public bool Can(int seat, Move move, int money)
        {
            var h = Playing(seat);
            if (h == null)
                return false;
            switch (move)
            {
                case Move.Double: return h.cards.Count == 2 && !h.aces && money >= h.bet;
                case Move.Split:
                    return h.cards.Count == 2 && !h.aces && Worth(h.cards[0]) == Worth(h.cards[1]) && seats[seat].hands.Count < MostHands && money >= h.bet;
                default: return !h.aces;
            }
        }

        /// <summary>
        /// Plays the hand whose turn it is. Double and Split put in the same bet again: take it from the player. The new cards are
        /// at the end of the hands: one for a hit or a double, one on each of the two hands after a split.
        /// </summary>
        public void Do(int seat, Move move)
        {
            var h = Playing(seat);
            switch (move)
            {
                case Move.Stand:
                    h.done = true;
                    break;
                case Move.Hit:
                    h.cards.Add(shoe.Draw());
                    break;
                case Move.Double:
                    h.bet *= 2;
                    h.doubled = h.done = true;
                    h.cards.Add(shoe.Draw());
                    break;
                case Move.Split:
                    var all = seats[seat].hands;
                    var other = new Hand { bet = h.bet, split = true, aces = h.cards[0].rank == 14 };
                    (h.split, h.aces) = (true, other.aces);
                    other.cards.Add(h.cards[1]);
                    h.cards.RemoveAt(1);
                    all.Insert(all.IndexOf(h) + 1, other);
                    h.cards.Add(shoe.Draw());
                    other.cards.Add(shoe.Draw());
                    foreach (var x in new[] { h, other })
                        x.done = x.aces || x.Total == 21;
                    break;
            }
            if (h.Total >= 21)
                h.done = true;
        }

        /// <summary>Is there still a hand the dealer has to beat? If not, no more cards are drawn.</summary>
        public bool DealerMustPlay => seats.Any(s => s.hands.Any(h => !h.Bust && !h.Natural));

        /// <summary>The dealer has no choice: another card up to 16, and none from 17 on, whether an ace counts 11 in it or not.</summary>
        public bool DealerDraws => Value(dealer, out _) < 17;

        public Card DrawForDealer()
        {
            dealer.Add(shoe.Draw());
            return dealer[dealer.Count - 1];
        }

        /// <summary>What a hand gets back, its own bet included.</summary>
        public int Settle(Hand h)
        {
            var bank = Value(dealer, out _);
            if (h.Bust)
                h.end = End.Lost;
            else if (h.Natural)
                h.end = DealerNatural ? End.Push : End.Blackjack;
            else if (DealerNatural)
                h.end = End.Lost;
            else
                h.end = bank > 21 || h.Total > bank ? End.Won : h.Total == bank ? End.Push : End.Lost;
            switch (h.end)
            {
                case End.Blackjack: return h.bet + h.bet * 3 / 2;
                case End.Won: return h.bet * 2;
                case End.Push: return h.bet;
                default: return 0;
            }
        }

        /// <summary>Insurance pays 2 to 1 if the dealer has a blackjack; what you get back, the stake included.</summary>
        public int SettleInsurance(int seat) => DealerNatural ? seats[seat].insurance * 3 : 0;

        // ================================================================= how a good player plays
        /// <summary>The textbook way to play these rules ("basic strategy"), for the computer players and as a hint.</summary>
        public Move Advice(int seat, int money)
        {
            var h = Playing(seat);
            int up = Worth(dealer[0]), total = h.Total;
            if (up == 1)
                up = 11;
            if (Can(seat, Move.Split, money) && Splits(Worth(h.cards[0]), up))
                return Move.Split;
            var doubles = Can(seat, Move.Double, money);
            if (h.Soft)
            {
                if (total >= 19)
                    return Move.Stand;
                if (total == 18)
                    return doubles && up >= 3 && up <= 6 ? Move.Double : up <= 8 ? Move.Stand : Move.Hit;
                var from = total == 17 ? 3 : total >= 15 ? 4 : 5;
                return doubles && up >= from && up <= 6 ? Move.Double : Move.Hit;
            }
            if (total >= 17)
                return Move.Stand;
            if (total >= 13)
                return up <= 6 ? Move.Stand : Move.Hit;
            if (total == 12)
                return up >= 4 && up <= 6 ? Move.Stand : Move.Hit;
            if (doubles && (total == 11 && up <= 10 || total == 10 && up <= 9 || total == 9 && up >= 3 && up <= 6))
                return Move.Double;
            return Move.Hit;
        }

        static bool Splits(int pair, int up)
        {
            switch (pair)
            {
                case 1: case 8: return true;
                case 2: case 3: case 7: return up <= 7;
                case 4: return up == 5 || up == 6;
                case 6: return up <= 6;
                case 9: return up <= 9 && up != 7;
                default: return false;
            }
        }
    }
}
