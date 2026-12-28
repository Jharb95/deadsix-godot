using System;
using System.Collections.Generic;
using System.Linq;

namespace DeadSix
{
    /// <summary>
    /// The rules of no-limit Texas hold'em with chips on the table, without anything you can see (that's PokerTable):
    ///   one deck of 52, shuffled for every hand; the dealer button moves one seat to the left each time
    ///   the two players after the button put in the small and the big blind; with two players the button is the small blind
    ///   two cards each, then three on the table (flop), one (turn) and one (river), with a card burned before each of them
    ///   a raise is at least as big as the last one. Going all in for less doesn't let those who already acted raise again
    ///   whoever is all in can only win from each other player as much as they put in themselves: the rest is a side pot
    ///   at the end the one who bet last shows first. The best five of seven cards win; equal hands share, and an odd chip goes to
    ///   the first of them after the button
    /// After the Poker TDA rules. Money is whole dollars, in steps of Chip.
    /// </summary>
    public class Holdem
    {
        public const int Chip = 25;

        public class Player
        {
            public string name;
            public int stack;
            public readonly List<Card> cards = new List<Card>();
            public int bet, total;              // on this street, and in the whole hand
            public bool dealt, folded;          // dealt: plays in this hand
            public bool acted;                  // on this street
            public int saw;                     // and how high the bet was then
            public bool In => dealt && !folded;
            public bool AllIn => In && stack == 0;
        }

        /// <summary>A part of the pot, and who plays for it.</summary>
        public class Pot
        {
            public int money;
            public List<int> players = new List<int>(), winners = new List<int>();
        }

        public readonly Player[] seats;
        public readonly int small, big;
        public readonly List<Card> board = new List<Card>(), burned = new List<Card>();
        public int button = -1, smallAt, bigAt, turn = -1, toCall, lastRaise, lastBettor = -1;
        public bool over = true;
        readonly Deck deck;

        public Holdem(int seats, int small, int big, Random dice)
        {
            this.seats = new Player[seats];
            (this.small, this.big) = (small, big);
            deck = new Deck(1, dice);
        }

        public Deck Deck => deck;
        public int PotNow => seats.Where(p => p != null).Sum(p => p.total);
        public int Left => seats.Count(p => p != null && p.In);

        int Next(int from, Func<Player, bool> which)
        {
            for (var i = 1; i <= seats.Length; i++)
            {
                var at = (from + i + seats.Length) % seats.Length;
                if (seats[at] != null && which(seats[at]))
                    return at;
            }
            return -1;
        }

        // ================================================================= a hand
        public bool CanStart => seats.Count(p => p != null && p.stack > 0) >= 2;

        /// <summary>Moves the button, takes the blinds and shuffles. Then deal with Deal.</summary>
        /// <param name="stacked">for tests: these cards come first</param>
        public void Begin(string stacked = null)
        {
            foreach (var p in seats)
            {
                if (p == null)
                    continue;
                p.cards.Clear();
                p.bet = p.total = 0;
                p.dealt = p.stack > 0;
                p.folded = p.acted = false;
            }
            board.Clear();
            burned.Clear();
            over = false;
            button = Next(button, p => p.dealt);
            smallAt = Left == 2 ? button : Next(button, p => p.dealt);
            bigAt = Next(smallAt, p => p.dealt);
            Put(seats[smallAt], small);
            Put(seats[bigAt], big);
            toCall = lastRaise = big;
            lastBettor = -1;
            deck.Shuffle();
            if (stacked != null)
                deck.Stack(stacked);
            turn = -1;
        }

        static void Put(Player p, int money)
        {
            money = Math.Min(money, p.stack);
            p.stack -= money;
            p.bet += money;
            p.total += money;
        }

        /// <summary>Two rounds of one card each, starting after the button.</summary>
        public IEnumerable<(int seat, Card card)> Deal()
        {
            for (var round = 0; round < 2; round++)
            {
                var at = button;
                for (var i = 0; i < Left; i++)
                {
                    at = Next(at, p => p.dealt);
                    var c = deck.Draw();
                    seats[at].cards.Add(c);
                    yield return (at, c);
                }
            }
            turn = After(bigAt);
        }

        /// <summary>Whose turn it is after this seat, or -1 when the betting on this street is done.</summary>
        int After(int seat)
        {
            if (Left < 2)
                return -1;
            var next = Next(seat, p => p.In && p.stack > 0 && (!p.acted || p.bet < toCall));
            if (next < 0)
                return -1;
            // everybody else is all in, and there's nothing to call: betting makes no sense any more
            if (seats[next].bet >= toCall && seats.Count(p => p != null && p.In && p.stack > 0) < 2)
                return -1;
            return next;
        }

        public Player Turn => turn < 0 ? null : seats[turn];
        public int ToPay => Math.Min(toCall - Turn.bet, Turn.stack);

        /// <summary>What a call would cost this seat now, whoever's turn it is. Nothing: a check.</summary>
        public int Owes(int seat) => Math.Min(Math.Max(0, toCall - seats[seat].bet), seats[seat].stack);

        /// <summary>The smallest and the biggest bet you can raise to, all your chips on this street counted. False if you can't.</summary>
        public bool Raise(out int least, out int most)
        {
            var p = Turn;
            most = p.bet + p.stack;
            least = Math.Min(toCall + lastRaise, most);
            // somebody went all in for less than a full raise since you acted: you can only call the rest, or fold
            if (p.acted && toCall - p.saw < lastRaise)
                return false;
            // and there has to be somebody left who can call it
            return most > toCall && seats.Any(o => o != null && o != p && o.In && o.stack > 0);
        }

        public void Fold()
        {
            Turn.folded = true;
            Done();
        }

        /// <summary>Call, or check when there's nothing to pay.</summary>
        public void Call()
        {
            Put(Turn, toCall - Turn.bet);
            Done();
        }

        /// <summary>Bet or raise until you have this much on this street.</summary>
        public void RaiseTo(int money)
        {
            if (!Raise(out var least, out var most))
                throw new InvalidOperationException("no raise possible");
            money = Math.Min(Math.Max(money / Chip * Chip, least), most);
            var p = Turn;
            lastRaise = Math.Max(lastRaise, money - toCall);
            Put(p, money - p.bet);
            toCall = money;
            lastBettor = turn;
            Done();
        }

        void Done()
        {
            Turn.acted = true;
            Turn.saw = toCall;
            turn = After(turn);
        }

        /// <summary>Nobody bets any more: only cards are left, and everybody shows theirs (when somebody is all in).</summary>
        public bool RunsOut => Left > 1 && seats.Count(p => p != null && p.In && p.stack > 0) < 2;

        /// <summary>Burns a card and deals the next street. Only when turn is -1 and more than one player is left.</summary>
        public Card[] Street()
        {
            foreach (var p in seats)
                if (p != null)
                {
                    p.bet = 0;
                    p.acted = false;
                }
            (toCall, lastRaise, lastBettor) = (0, big, -1);
            burned.Add(deck.Draw());
            var news = new Card[board.Count == 0 ? 3 : 1];
            for (var i = 0; i < news.Length; i++)
                board.Add(news[i] = deck.Draw());
            turn = After(button);
            return news;
        }

        // ================================================================= the end
        /// <summary>What one player put in that nobody could call goes back. Returns the seat and how much.</summary>
        public (int seat, int money) GiveBack()
        {
            var most = seats.Where(p => p != null).Max(p => p.total);
            var top = Enumerable.Range(0, seats.Length).Where(i => seats[i] != null && seats[i].total == most).ToArray();
            if (top.Length != 1)
                return (-1, 0);
            var second = seats.Where(p => p != null && p.total < most).Select(p => p.total).DefaultIfEmpty(0).Max();
            var back = most - second;
            seats[top[0]].total -= back;
            seats[top[0]].bet = Math.Max(0, seats[top[0]].bet - back);
            seats[top[0]].stack += back;
            return (top[0], back);
        }

        /// <summary>The main pot, and then the side pots. A pot that only one player is in goes back to them that way too.</summary>
        public List<Pot> Pots()
        {
            var pots = new List<Pot>();
            var from = 0;
            foreach (var upTo in seats.Where(p => p != null && p.In).Select(p => p.total).Distinct().OrderBy(t => t))
            {
                var pot = new Pot { players = Enumerable.Range(0, seats.Length).Where(i => seats[i] != null && seats[i].In && seats[i].total >= upTo).ToList() };
                pot.money = seats.Where(p => p != null).Sum(p => Math.Max(0, Math.Min(p.total, upTo) - from));
                from = upTo;
                if (pot.money > 0)
                    pots.Add(pot);
            }
            // what somebody who folded put in on top of everybody who's left
            var over = seats.Where(p => p != null).Sum(p => Math.Max(0, p.total - from));
            if (over > 0)
                pots[pots.Count - 1].money += over;
            return pots;
        }

        /// <summary>The seats in the order they show their cards.</summary>
        public List<int> ShowOrder()
        {
            var first = lastBettor >= 0 && seats[lastBettor].In ? lastBettor : Next(button, p => p.In);
            return Enumerable.Range(0, seats.Length).Select(i => (first + i) % seats.Length).Where(i => seats[i] != null && seats[i].In).ToList();
        }

        /// <summary>Pays everybody. Returns the pots with who won them. With one player left nobody has to show anything.</summary>
        public List<Pot> Pay()
        {
            var pots = Pots();
            foreach (var pot in pots)
            {
                var best = pot.players.Count == 1 ? 0 : pot.players.Max(i => Strength(i));
                pot.winners = pot.players.Count == 1 ? pot.players.ToList() : pot.players.Where(i => Strength(i) == best).ToList();
                var share = pot.money / pot.winners.Count / Chip * Chip;
                var odd = pot.money - share * pot.winners.Count;
                // in order from the seat after the button: the first of them get the odd chips
                foreach (var i in pot.winners.OrderBy(i => (i - button - 1 + seats.Length) % seats.Length))
                {
                    var extra = Math.Min(odd, Chip);
                    odd -= extra;
                    seats[i].stack += share + extra;
                }
                seats[pot.winners[0]].stack += odd;
            }
            over = true;
            turn = -1;
            return pots;
        }

        public int Strength(int seat) => PokerHand.Best(seats[seat].cards, board);
    }

    /// <summary>What a poker hand is worth.</summary>
    public static class PokerHand
    {
        public static readonly string[] kinds = { "high card", "a pair", "two pair", "three of a kind", "a straight", "a flush", "a full house", "four of a kind", "a straight flush" };

        [ThreadStatic] static int[] counts, suits;

        public static int Best(List<Card> mine, List<Card> board)
        {
            Span<int> all = stackalloc int[mine.Count + board.Count];
            var n = 0;
            foreach (var c in mine)
                all[n++] = c.Index;
            foreach (var c in board)
                all[n++] = c.Index;
            return Best(all);
        }

        /// <summary>The best five of up to seven cards as one number: higher wins, equal shares. The kind is in the highest digits.</summary>
        public static int Best(Span<int> cards)
        {
            counts ??= new int[15];
            suits ??= new int[4];
            Array.Clear(counts, 0, 15);
            Array.Clear(suits, 0, 4);
            var ranks = 0;
            foreach (var c in cards)
            {
                var r = c % 13 + 2;
                counts[r]++;
                suits[c / 13] |= 1 << r;
                ranks |= 1 << r;
            }
            var flush = 0;
            foreach (var s in suits)
                if (Bits(s) >= 5)
                    flush = s;
            if (flush != 0 && Straight(flush) is var top && top > 0)
                return 8 << 20 | top;
            int four = 0, three = 0, three2 = 0, pair = 0, pair2 = 0;
            for (var r = 14; r >= 2; r--)
                switch (counts[r])
                {
                    case 4: four = r; break;
                    case 3: if (three == 0) three = r; else if (three2 == 0) three2 = r; break;
                    case 2: if (pair == 0) pair = r; else if (pair2 == 0) pair2 = r; break;
                }
            if (four > 0)
                return 7 << 20 | four << 4 | Highest(ranks & ~(1 << four), 1);
            if (three > 0 && Math.Max(three2, pair) is var with && with > 0)
                return 6 << 20 | three << 4 | with;
            if (flush != 0)
                return 5 << 20 | Highest(flush, 5);
            if (Straight(ranks) is var high && high > 0)
                return 4 << 20 | high;
            if (three > 0)
                return 3 << 20 | three << 8 | Highest(ranks & ~(1 << three), 2);
            if (pair2 > 0)
                return 2 << 20 | pair << 8 | pair2 << 4 | Highest(ranks & ~(1 << pair) & ~(1 << pair2), 1);
            if (pair > 0)
                return 1 << 20 | pair << 12 | Highest(ranks & ~(1 << pair), 3);
            return Highest(ranks, 5);
        }

        static int Bits(int v)
        {
            var n = 0;
            for (; v != 0; v &= v - 1)
                n++;
            return n;
        }

        /// <summary>The highest card of five in a row, or 0. The ace also counts as one, below the two.</summary>
        static int Straight(int ranks)
        {
            if ((ranks & 1 << 14) != 0)
                ranks |= 1 << 1;
            for (var high = 14; high >= 5; high--)
                if ((ranks >> high - 4 & 31) == 31)
                    return high;
            return 0;
        }

        static int Highest(int ranks, int n)
        {
            var v = 0;
            for (var r = 14; r >= 2 && n > 0; r--)
                if ((ranks & 1 << r) != 0)
                {
                    v = v << 4 | r;
                    n--;
                }
            return v;
        }

        /// <summary>In words, such as "two pair, kings and fours".</summary>
        public static string Name(int best)
        {
            int kind = best >> 20, a = best & 15, b = best >> 4 & 15, c = best >> 8 & 15, d = best >> 12 & 15, e = best >> 16 & 15;
            switch (kind)
            {
                case 8: return a == 14 ? "a royal flush" : $"a straight flush, {Card.Name(a)} high";
                case 7: return $"four {Card.Many(b)}";
                case 6: return $"a full house, {Card.Many(b)} full of {Card.Many(a)}";
                case 5: return $"a flush, {Card.Name(e)} high";
                case 4: return $"a straight, {Card.Name(a)} high";
                case 3: return $"three {Card.Many(c)}";
                case 2: return $"two pair, {Card.Many(c)} and {Card.Many(b)}";
                case 1: return $"a pair of {Card.Many(d)}";
                default: return $"{Card.Name(Math.Max(Math.Max(Math.Max(a, b), Math.Max(c, d)), e))} high";
            }
        }
    }

    /// <summary>
    /// How the computer players play: they guess how often their hand would win from here (by playing the rest of the hand a few
    /// hundred times with random cards), compare that with what it costs, and sometimes bluff. They only know their own cards.
    /// </summary>
    public class PokerBot
    {
        const int Tries = 220;

        readonly Random dice;
        readonly float loose, bold, bluffs;         // plays many hands, likes to raise, tells stories

        public PokerBot(Random dice)
        {
            this.dice = dice;
            loose = (float)dice.NextDouble();
            bold = (float)dice.NextDouble();
            bluffs = 0.03f + 0.12f * (float)dice.NextDouble();
        }

        /// <summary>How often these cards win against this many others, from 0 to 1. A shared pot counts for a share.</summary>
        public static float Chance(List<Card> mine, List<Card> board, int others, int tries, Random dice)
        {
            Span<int> rest = stackalloc int[52];
            var n = 0;
            for (var i = 0; i < 52; i++)
                if (!mine.Any(c => c.Index == i) && !board.Any(c => c.Index == i))
                    rest[n++] = i;
            Span<int> hand = stackalloc int[7];
            Span<int> table = stackalloc int[5];
            for (var i = 0; i < board.Count; i++)
                table[i] = board[i].Index;
            var won = 0f;
            for (var t = 0; t < tries; t++)
            {
                var need = 5 - board.Count + 2 * others;
                for (var i = 0; i < need; i++)
                {
                    var j = i + dice.Next(n - i);
                    (rest[i], rest[j]) = (rest[j], rest[i]);
                }
                var at = 0;
                for (var i = board.Count; i < 5; i++)
                    table[i] = rest[at++];
                table.CopyTo(hand);
                (hand[5], hand[6]) = (mine[0].Index, mine[1].Index);
                var best = PokerHand.Best(hand);
                var same = 1;
                for (var o = 0; o < others && same > 0; o++)
                {
                    (hand[5], hand[6]) = (rest[at++], rest[at++]);
                    var theirs = PokerHand.Best(hand);
                    if (theirs > best)
                        same = 0;
                    else if (theirs == best)
                        same++;
                }
                if (same > 0)
                    won += 1f / same;
            }
            return won / tries;
        }

        /// <summary>Plays this player's turn.</summary>
        public void Act(Holdem game)
        {
            var p = game.Turn;
            var others = Math.Max(1, game.Left - 1);
            var chance = Chance(p.cards, game.board, others, Tries, dice);
            var fair = 1f / (others + 1);               // what an average hand has
            // somebody who bets has more than random cards: the more it costs, the less they believe their own
            var pay = game.ToPay;
            var pot = game.PotNow;
            var price = pay / (float)(pot + pay);
            chance -= Math.Min(0.16f, price * 0.35f) * (1.1f - loose * 0.5f);
            var roll = (float)dice.NextDouble();
            var canRaise = game.Raise(out var least, out var most);
            var strong = chance > fair + (0.24f - 0.08f * bold) * (1f - fair);
            var bluff = roll < bluffs && pay <= game.big * 2;
            if (canRaise && (strong && roll > 0.25f - 0.2f * bold || bluff))
            {
                var size = (0.45f + 0.5f * (float)dice.NextDouble()) * (pot + pay);
                var to = (int)(game.toCall + size) / Holdem.Chip * Holdem.Chip;
                // everything goes in only with a hand that's worth it
                if (to > p.bet + p.stack * 0.6f)
                    to = chance > 0.72f ? most : Math.Min(Math.Max(least, 0), most);
                if (to < p.bet + p.stack * 0.6f || chance > 0.62f)
                {
                    game.RaiseTo(Math.Max(to, least));
                    return;
                }
            }
            if (pay == 0)
                game.Call();
            else if (chance > price * (1.05f - 0.25f * loose) + (game.board.Count == 0 ? 0.02f : 0f) && (chance > fair * (1.0f - 0.35f * loose) || price < 0.12f))
                game.Call();
            else
                game.Fold();
        }
    }
}
