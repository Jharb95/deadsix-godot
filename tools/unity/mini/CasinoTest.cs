// The casino's games by their rules, without a table: known hands, known payouts, and many thousands of random ones.
using System;
using System.Collections.Generic;
using System.Linq;
using DeadSix;
using UnityEngine;

static partial class Program
{
    static List<Card> Hand(string s) => s.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Card.Read).ToList();

    static void CasinoRules()
    {
        BlackjackRules();
        BlackjackOdds();
        PokerRules();
        PokerMany();
        RouletteRules();
        RouletteFair();
    }

    static void BlackjackRules()
    {
        int Value(string s, out bool soft) => Blackjack.Value(Hand(s), out soft);
        Expect(Value("Ac Kd", out var soft) == 21 && soft, "ace and king is 21");
        Expect(Value("Ac Ad 9h", out soft) == 21 && soft, "two aces and a nine: 11 + 1 + 9");
        Expect(Value("Ac Ad 9h 5c", out soft) == 16 && !soft, "and with a five both are 1");
        var g = new Blackjack(2, new System.Random(5));
        Expect(g.shoe.Count == 312, "six decks");
        var all = Enumerable.Range(0, 312).Select(_ => g.shoe.Draw().Index).GroupBy(i => i).ToArray();
        Expect(all.Length == 52 && all.All(x => x.Count() == 6), "every card six times");
        void Start(string cards, int a, int b)
        {
            g.shoe.Shuffle();
            g.shoe.Stack(cards);
            g.Clear();
            g.Bet(0, a);
            g.Bet(1, b);
            foreach (var _ in g.Deal()) { }
        }
        Start("Ac 9h Kd Kh 9d 7c", 100, 50);            // you, other, dealer, you, other, dealer
        Expect(g.seats[0].hands[0].Natural && g.seats[0].hands[0].cards[0].rank == 14 && g.dealer[0].rank == 13, "dealt in the real order");
        Expect(g.Playing(0) == null && g.Playing(1) != null, "a blackjack has nothing to do");
        Expect(g.Peeks && !g.OffersInsurance && !g.DealerNatural, "the dealer looks under the king");
        g.Do(1, Blackjack.Move.Stand);
        Expect(g.DealerMustPlay && !g.DealerDraws, "17 is enough");
        Expect(g.Settle(g.seats[0].hands[0]) == 250 && g.Settle(g.seats[1].hands[0]) == 100, "3 to 2, and 18 beats 17");
        Start("Ac 9h Ad Kh 9d Kc", 100, 50);
        Expect(g.OffersInsurance && g.DealerNatural, "the dealer has it");
        g.seats[1].insurance = 25;
        Expect(g.Settle(g.seats[0].hands[0]) == 100 && g.Settle(g.seats[1].hands[0]) == 0 && g.SettleInsurance(1) == 75, "blackjack against blackjack is a push, insurance pays 2 to 1");
        Start("8c Th 6d 8h Td Tc 8d 3c Tc 5s 9c Kd", 100, 50);
        Expect(g.Can(0, Blackjack.Move.Split, 100) && !g.Can(0, Blackjack.Move.Split, 99), "a pair can be split, if you can pay");
        g.Do(0, Blackjack.Move.Split);
        Expect(g.seats[0].hands.Count == 2 && g.seats[0].hands[0].Total == 16 && g.seats[0].hands[1].Total == 11, "8 8 and 8 3");
        g.Do(0, Blackjack.Move.Split);
        Expect(g.seats[0].hands.Count == 3 && g.seats[0].hands[0].Total == 18 && g.seats[0].hands[1].Total == 13, "split again");
        g.Do(0, Blackjack.Move.Stand);
        g.Do(0, Blackjack.Move.Hit);
        Expect(g.seats[0].hands[1].done == g.seats[0].hands[1].Total >= 21, "done at 21 or more");
        Start("Ac Th 6d Ah Td Tc Kd Qh", 100, 50);
        g.Do(0, Blackjack.Move.Split);
        Expect(g.Playing(0) == null && g.seats[0].hands.All(h => h.Total == 21 && !h.Natural), "split aces get one card, and that's no blackjack");
        while (g.DealerDraws)
            g.DrawForDealer();
        Expect(g.Settle(g.seats[0].hands[0]) is 200 or 100 or 0, "and pays 1 to 1");
        Start("5c Th 6d 6h Td Tc Kd 7c", 100, 50);
        g.Do(0, Blackjack.Move.Double);
        Expect(g.Playing(0) == null && g.seats[0].hands[0].bet == 200 && g.seats[0].hands[0].Total == 21, "double: twice the bet, one card");
        Expect(g.DrawForDealer().rank == 7 && Blackjack.Value(g.dealer, out _) == 23 && g.Settle(g.seats[0].hands[0]) == 400, "the dealer went over 21");
        g.dealer.Clear();
        g.dealer.AddRange(Hand("Ac 6d"));
        Expect(!g.DealerDraws, "the dealer stands on a soft 17");
    }

    /// <summary>With these rules a perfect player loses about 0.4% of what they bet. If something paid wrong, it would show here.</summary>
    static void BlackjackOdds()
    {
        var g = new Blackjack(1, new System.Random(11));
        long bet = 0, back = 0;
        const int hands = 1500000;
        for (var i = 0; i < hands; i++)
        {
            if (g.NeedsShuffle)
                g.shoe.Shuffle();
            g.Clear();
            g.Bet(0, 100);
            foreach (var _ in g.Deal()) { }
            if (!g.DealerNatural)
                while (g.Playing(0) != null)
                    g.Do(0, g.Advice(0, 100000));
            if (g.DealerMustPlay && !g.DealerNatural)
                while (g.DealerDraws)
                    g.DrawForDealer();
            bet += 100;
            foreach (var h in g.seats[0].hands)
                back += g.Settle(h) - h.bet;
        }
        var edge = -back / (double)bet;
        Console.WriteLine($"blackjack: the house keeps {edge:0.00%} from a perfect player");
        Expect(edge > 0.001 && edge < 0.008, "as in a real casino, about 0.4%");
    }

    static void PokerRules()
    {
        int Best(string s) => PokerHand.Best(Hand(s), new List<Card>());
        var order = new[] { "Ah Kd 9c 7s 5h 3d 2c", "2h 2d Ac Ks Qh 9d 7c", "Ah Ad Kc Qs Jh 9d 7c", "3h 3d 2c 2s Ah Kd Qc", "Ah Ad 2c 2s 3h 4d 6c", "2h 2d 2c As Kh Jd 9c", "Ah 2d 3c 4s 5h Kd Qc",
            "2d 3c 4s 5h 6d Kc Kh", "Th Jd Qc Ks Ah 2d 3c", "2h 4h 6h 8h Th As Ad", "Ah 4h 6h 8h Th As Ad", "2h 2d 2c 3s 3h Ad Kc", "3h 3d 3c 2s 2h Ad Kc", "2h 2d 2c 2s 3h 4d 5c", "Ah 2h 3h 4h 5h Kd Kc", "9s Ts Js Qs Ks Ad Ac", "Ts Js Qs Ks As Ad Ac" };
        for (var i = 1; i < order.Length; i++)
            Expect(Best(order[i]) > Best(order[i - 1]), $"{PokerHand.Name(Best(order[i]))} beats {PokerHand.Name(Best(order[i - 1]))}");
        Expect(PokerHand.Name(Best(order[^1])) == "a royal flush" && PokerHand.Name(Best(order[3])) == "two pair, threes and twos" && PokerHand.Name(Best(order[11])) == "a full house, twos full of threes"
            && PokerHand.Name(Best(order[0])) == "ace high" && PokerHand.Name(Best(order[2])) == "a pair of aces", "their names: " + string.Join(" | ", order.Select(o => PokerHand.Name(Best(o)))));
        Expect(Best("Ah Kd Qc Js 9h 2d 3c") == Best("As Kc Qd Jh 9s 2c 4d"), "only five cards count");
        Expect(Best("Ah Ad Kh Kd Qh Qd Jc") == Best("As Ac Ks Kc Qh Js 2c"), "with three pairs the third is only a queen beside them");

        Holdem Table(params int[] stacks)
        {
            var h = new Holdem(stacks.Length, 25, 50, new System.Random(3));
            for (var i = 0; i < stacks.Length; i++)
                h.seats[i] = new Holdem.Player { name = "P" + i, stack = stacks[i] };
            return h;
        }
        void Deal(Holdem h, string cards)
        {
            h.Begin(cards);
            foreach (var _ in h.Deal()) { }
        }
        // four players, button 0: 1 and 2 have the blinds, 3 starts
        var g = Table(1000, 1000, 1000, 1000);
        Deal(g, "2c 3c 4c 5c 2d 3d 4d 5d 7h Ah Kh Qh 7s Jh 8s Th");
        Expect(g.button == 0 && g.smallAt == 1 && g.bigAt == 2 && g.turn == 3, "the first to act sits after the big blind");
        Expect(g.seats[1].cards[0].ToString() == "2c" && g.seats[0].cards[1].ToString() == "5d", "the first card goes to the small blind, the last to the button");
        Expect(g.Raise(out var least, out var most) && least == 100 && most == 1000, "at least twice the big blind");
        Expect(g.Owes(0) == 50 && g.Owes(1) == 25 && g.Owes(2) == 0, "what a call costs each of them, before their turn");
        g.RaiseTo(150);
        Expect(g.Owes(0) == 150 && g.Owes(2) == 100 && g.Owes(3) == 0, "and after a raise");
        g.Fold();
        g.Fold();
        Expect(g.turn == 2 && g.ToPay == 100 && g.Raise(out least, out _) && least == 250, "a raise by 100: the next one is at least to 250");
        g.Call();
        Expect(g.turn == -1 && g.PotNow == 325, "the street is done");
        g.Street();
        Expect(string.Join(" ", g.board) == "Ah Kh Qh" && g.burned[0].ToString() == "7h" && g.turn == 2, "one card burned, three dealt, first after the button acts");
        g.Call();
        g.Call();
        g.Street();
        g.Call();
        g.Call();
        g.Street();
        Expect(string.Join(" ", g.board) == "Ah Kh Qh Jh Th", "a card burned before each");
        g.Call();
        g.Call();
        var pots = g.Pay();
        Expect(pots.Count == 1 && pots[0].winners.Count == 2, "the table is the best hand: they share");
        Expect(g.seats[2].stack == 1000 - 150 + 175 && g.seats[3].stack == 1000 - 150 + 150, $"and the odd chip goes to the first after the button: {g.seats[2].stack} {g.seats[3].stack}");

        // the big blind may still raise when everybody only called
        g = Table(1000, 1000, 1000);
        Deal(g, "2c 3c 4c 2d 3d 4d");
        g.Call();
        g.Call();
        Expect(g.turn == 2 && g.ToPay == 0 && g.Raise(out _, out _), "the big blind's option");
        g.Call();
        Expect(g.turn == -1, "or they check");

        // two players
        g = Table(1000, 1000);
        Deal(g, "2c 3c 2d 3d");
        Expect(g.smallAt == g.button && g.turn == g.button, "with two, the button has the small blind and starts");
        g.Call();
        g.Call();
        g.Street();
        Expect(g.turn != g.button, "and later the other one starts");

        // side pots: 100, 300 and 1000 all in, the shortest has the best hand and the longest the worst
        g = Table(1000, 100, 300);
        Deal(g, "Ah Kh 2c Ad Kd 3d 7h 8c 9c Jd 7s 4s 7c 5h");
        Expect(g.turn == 0, "three players: the button starts");
        g.RaiseTo(1000);
        g.Call();
        g.Call();
        Expect(g.turn == -1 && g.RunsOut, "all in");
        Expect(g.GiveBack() == (0, 700), "nobody can call the last 700");
        while (g.board.Count < 5)
            g.Street();
        Expect(g.turn == -1, "nobody has anything to say any more");
        pots = g.Pay();
        Expect(pots.Count == 2 && pots[0].money == 300 && pots[1].money == 400, "main pot 300, side pot 400");
        Expect(g.seats[1].stack == 300 && g.seats[2].stack == 400 && g.seats[0].stack == 700, "the best hand can only win what it covered");

        // an all-in for less than a raise doesn't let the first one raise again
        g = Table(1000, 1000, 1000, 250);
        g.button = 1;                                   // moves to 2: 3 and 0 have the blinds, 1 starts
        Deal(g, "2c 3c 4c 5c 2d 3d 4d 5d");
        Expect(g.turn == 1, "1 starts");
        g.RaiseTo(200);
        g.Call();
        g.RaiseTo(250);                                 // only 50 more
        g.Fold();
        Expect(g.turn == 1 && g.ToPay == 50 && !g.Raise(out _, out _), "they can call the 50, but not raise");
        g.Call();
        g.Call();
        Expect(g.turn == -1, "and that's it");
    }

    /// <summary>Computer players against each other: no chip is ever lost or made, and it always comes to an end.</summary>
    static void PokerMany()
    {
        var dice = new System.Random(77);
        var g = new Holdem(6, 25, 50, dice);
        var bots = new PokerBot[6];
        for (var i = 0; i < 6; i++)
        {
            g.seats[i] = new Holdem.Player { name = "B" + i, stack = 5000 };
            bots[i] = new PokerBot(dice);
        }
        int shown = 0, side = 0, flops = 0, hands = 0, allIn = 0;
        long pots = 0;
        for (; hands < 3000; hands++)
        {
            foreach (var p in g.seats)
                if (p.stack == 0)
                    p.stack = 5000;
            var before = g.seats.Sum(p => p.stack);
            g.Begin();
            foreach (var _ in g.Deal()) { }
            for (var turns = 0; ; turns++)
            {
                if (turns > 200)
                    throw new Exception("a hand without an end");
                if (g.turn >= 0)
                {
                    bots[g.turn].Act(g);
                    continue;
                }
                if (g.Left < 2 || g.board.Count == 5)
                    break;
                g.Street();
                flops += g.board.Count == 3 ? 1 : 0;
            }
            g.GiveBack();
            pots += g.PotNow;
            shown += g.Left > 1 ? 1 : 0;
            allIn += g.seats.Any(p => p.AllIn) ? 1 : 0;
            side += g.Pay().Count > 1 ? 1 : 0;
            if (g.seats.Sum(p => p.stack) != before || g.seats.Any(p => p.stack < 0 || p.stack % 25 != 0))
                throw new Exception($"chips went missing in hand {hands}: {before} {g.seats.Sum(p => p.stack)}");
        }
        Console.WriteLine($"poker: {hands} hands, {flops / (float)hands:0%} saw a flop, {shown / (float)hands:0%} were shown at the end, {allIn / (float)hands:0%} with somebody all in, {side} with side pots, {pots / hands} in the pot");
        Expect(flops > hands * 0.4f && shown > hands * 0.12f && shown < hands * 0.6f && side > 5 && allIn < hands * 0.2f, "it looks like poker");
        var aces = PokerBot.Chance(Hand("Ah Ad"), new List<Card>(), 1, 20000, dice);
        Expect(Mathf.Abs(aces - 0.852f) < 0.015f, $"two aces win 85% against one other hand: {aces}");
    }

    static void RouletteRules()
    {
        Expect(Roulette.wheel.OrderBy(n => n).SequenceEqual(Enumerable.Range(0, 37)), "every number once");
        for (var i = 1; i < 37; i++)
            if (i > 1)
                Expect(Roulette.Red(Roulette.wheel[i]) != Roulette.Red(Roulette.wheel[i - 1]), "red and black take turns");
        var kinds = Roulette.spots.GroupBy(s => s.numbers.Length).ToDictionary(g => g.Key, g => g.Count());
        Expect(kinds[1] == 37 && kinds[2] == 60 && kinds[3] == 14 && kinds[4] == 23 && kinds[6] == 11 && kinds[12] == 6 && kinds[18] == 6, "all bets are there: " + string.Join(" ", kinds));
        foreach (var s in Roulette.spots)
        {
            Expect(s.pays == 36 / s.numbers.Length - 1, $"{s.name} pays {s.pays} to 1");
            Expect(Enumerable.Range(0, 37).Sum(n => Roulette.Pays(s, 100, n)) == 3600, $"{s.name}: the house keeps 1 in 37");
            Expect(Roulette.Nearest(s.x, s.y) == s, $"pointing at {s.name} means {Roulette.Nearest(s.x, s.y)?.name}");
        }
        Roulette.Spot Named(string n) => Roulette.spots.First(s => s.name == n);
        Expect(Named("the column of 3").numbers.Contains(36) && Named("the column of 1").numbers.Contains(34) && !Named("red").numbers.Contains(0), "columns, and the zero is no color");
        Expect(Roulette.Nearest(5.5f * Roulette.Wide, 1.3f * Roulette.Tall).name == "17", "most of a box is its number");
    }

    static void RouletteFair()
    {
        var dice = new System.Random(2027);
        var counts = new int[37];
        const int spins = 7400;
        double time = 0, longest = 0, shortest = 99;
        var studs = 0;
        int clacks = 0, pockets = 0;
        double landing = 0, inAir = 0, quickest = 99;
        for (var i = 0; i < spins; i++)
        {
            var b = new RouletteBall { angle = (float)dice.NextDouble() * 6.28f };
            b.Launch(() => (float)dice.NextDouble());
            var t = 0f;
            var stud = false;
            var was = -1;
            float left = -1f, air = 0f;
            while (b.pocket < 0)
            {
                b.Run(1f / 60f);
                stud |= b.hit > 0f && b.hitStud;
                // from the ring of numbers inwards it's "landing": how long that takes, how often it clacks, and over how many pockets it goes
                var r = Mathf.Sqrt(b.at.x * b.at.x + b.at.z * b.at.z);
                if (left < 0f && r < RouletteBall.Turns)
                    left = t;
                if (left >= 0f)
                {
                    if (b.hit > 0.15f && !b.hitStud)
                        clacks++;
                    var over = (int)Mathf.Repeat(Mathf.Round(Mathf.Repeat(Mathf.Atan2(b.at.z, b.at.x) - b.angle, 6.2832f) / (6.2832f / 37)), 37);
                    if (over != was && r < RouletteBall.PocketOut + 0.02f)
                        pockets++;
                    was = over;
                    if (b.at.y - RouletteBall.Height(r, out _) > RouletteBall.Ball + 0.004f)
                        air += 1f / 60f;
                }
                b.hit = 0f;
                t += 1f / 60f;
                if (t > 60f || float.IsNaN(b.at.x))
                    throw new Exception($"the ball never came to rest: spin {i} at {b.at} {b.speed}");
            }
            studs += stud ? 1 : 0;
            landing += t - left;
            inAir += air;
            quickest = Math.Min(quickest, t - left);
            counts[b.pocket]++;
            time += t;
            longest = Math.Max(longest, t);
            shortest = Math.Min(shortest, t);
        }
        var each = spins / 37f;
        var chi = counts.Sum(c => (c - each) * (c - each) / each);
        Console.WriteLine($"roulette: {time / spins:0.0} s a spin ({shortest:0.0} to {longest:0.0}), {studs / (float)spins:0%} hit a stud, most {counts.Max()}, least {counts.Min()} of {each}, chi squared {chi:0.0}");
        Console.WriteLine($"roulette landing: {landing / spins:0.00} s on the wheel (least {quickest:0.00}), {inAir / spins:0.00} s of it in the air, {clacks / (float)spins:0.0} clacks, over {pockets / (float)spins:0.0} pockets");
        Expect(landing / spins > 1.3 && pockets / (float)spins > 5f && quickest > 0.5, "the ball hops over a few pockets before it lies still");
        Expect(chi < 68f, "every number is as likely as the others");       // 36 degrees of freedom: a fair wheel stays below that 999 times in 1000
        Expect(shortest > 6f && longest < 40f, "and it takes as long as a real one");
    }
}
