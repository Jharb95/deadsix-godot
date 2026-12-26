using System;
using System.Collections.Generic;
using System.Linq;
using Random = UnityEngine.Random;

namespace DeadSix
{
    /// <summary>
    /// What's under the silver of a lottery ticket. Works like the tickets in IdleOn: the numbers add up to your score, a multiplier
    /// multiplies the whole score, and the highest prize your score reaches is yours. The prize is drawn first, and then numbers
    /// that come out there, so the odds are exactly these.
    /// </summary>
    public class Tickets
    {
        public const string Winner = "ticket_won";
        public const int Across = 4, Down = 3, Squares = Across * Down;

        /// <summary>from: the score you need. The odds are a share of all tickets; the rest wins nothing.</summary>
        public static readonly (int from, int prize, float odds)[] Prizes =
        {
            (250, 100, 0.10f), (400, 250, 0.07f), (600, 500, 0.05f), (1000, 1000, 0.025f), (1500, 2500, 0.008f), (2500, 10000, 0.0015f), (4000, 25000, 0.0004f),
        };
        const int Least = 120, Best = 5200;                 // the lowest and highest score there is

        // the multipliers a ticket can have, by prize; the first is for one that wins nothing
        static readonly int[][][] times =
        {
            new[] { new int[0], new int[0], new[] { 2 } }, new[] { new int[0], new[] { 2 }, new[] { 2 } }, new[] { new[] { 2 }, new[] { 3 }, new int[0] }, new[] { new[] { 2 }, new[] { 3 } },
            new[] { new[] { 3 }, new[] { 5 }, new[] { 2, 2 } }, new[] { new[] { 5 }, new[] { 2, 3 } }, new[] { new[] { 5, 2 }, new[] { 3, 3 } }, new[] { new[] { 5, 2 }, new[] { 5, 3 } },
        };

        /// <summary>Points, or below zero: times that much.</summary>
        public readonly int[] under = new int[Squares];

        public int Prize => PrizeFor(Score(_ => true));

        /// <summary>A new ticket. which: -1 for one that wins nothing, otherwise the place in Prizes; left out: by the odds.</summary>
        public Tickets(int? which = null)
        {
            var place = which ?? Draw();
            var all = times[place + 1];
            var by = all[Random.Range(0, all.Length)];
            var product = by.Aggregate(1, (a, b) => a * b);
            int low = place < 0 ? Least : Prizes[place].from, high = place + 1 < Prizes.Length ? Prizes[place + 1].from - 1 : Best;
            var steps = Random.Range((low + 5 * product - 1) / (5 * product), high / (5 * product) + 1);         // every number is a multiple of 5
            var points = new int[Squares - by.Length];
            for (var i = 0; i < points.Length; i++)
                points[i] = 1;
            for (var left = steps - points.Length; left > 0; left--)
                points[Some(points.Length)]++;
            var mixed = points.Select(p => p * 5).Concat(by.Select(b => -b)).OrderBy(_ => Random.value).ToArray();
            Array.Copy(mixed, under, Squares);
        }

        /// <summary>One of the first n, the first ones more often, so the numbers aren't all alike.</summary>
        static int Some(int n) => Math.Min((int)(Random.value * Random.value * n), n - 1);

        static int Draw()
        {
            var pick = Random.value;
            for (var i = 0; i < Prizes.Length; i++)
                if ((pick -= Prizes[i].odds) < 0f)
                    return i;
            return -1;
        }

        /// <summary>With only these squares open.</summary>
        public int Score(Func<int, bool> open)
        {
            int sum = 0, product = 1;
            for (var i = 0; i < Squares; i++)
                if (open(i))
                {
                    sum += Math.Max(under[i], 0);
                    product *= Math.Max(-under[i], 1);
                }
            return sum * product;
        }

        public static int PrizeFor(int score) => Prizes.LastOrDefault(p => score >= p.from).prize;

        /// <summary>A prize read from a file or sent by another computer: the nearest one below it that exists.</summary>
        public static int Real(int prize) => Math.Max(Prizes.LastOrDefault(p => prize >= p.prize).prize, Prizes[0].prize);
    }
}
