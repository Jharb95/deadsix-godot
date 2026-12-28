using System;
using System.Collections.Generic;
using System.Linq;

namespace DeadSix
{
    /// <summary>
    /// The rules of roulette with one zero, without anything you can see (that's RouletteTable): the order of the numbers on the
    /// wheel, every place on the cloth where you can put a chip, and what it pays. When the zero comes, everything on red, black,
    /// odd, even, low, high, a dozen or a column loses.
    /// </summary>
    public static class Roulette
    {
        /// <summary>Clockwise around the wheel, seen from above.</summary>
        public static readonly int[] wheel = { 0, 32, 15, 19, 4, 21, 2, 25, 17, 34, 6, 27, 13, 36, 11, 30, 8, 23, 10, 5, 24, 16, 33, 1, 20, 14, 31, 9, 22, 18, 29, 7, 28, 12, 35, 3, 26 };
        static readonly int[] reds = { 1, 3, 5, 7, 9, 12, 14, 16, 18, 19, 21, 23, 25, 27, 30, 32, 34, 36 };

        public static bool Red(int n) => Array.IndexOf(reds, n) >= 0;
        public static string Color(int n) => n == 0 ? "green" : Red(n) ? "red" : "black";

        // the cloth in metres, as printed on felt_roulette.jpg (tools/casino/prints.js): x along the numbers from the line between
        // the zero and the first of them, y from the edge at the dealer's side down to the players
        public const float Wide = 0.082f, Tall = 0.098f, Dozens = 0.085f, Evens = 0.085f, Zero = 0.085f;

        public class Spot
        {
            public string name;
            public int[] numbers;
            public int pays;                    // to 1
            public float x, y;                  // where the chip goes
            public float wide, tall;            // the box around it, for the big ones
            public bool Inside => pays >= 5;
        }

        public static readonly Spot[] spots = All().ToArray();

        static float X(float column) => (column + 0.5f) * Wide;
        static float Y(float row) => (row + 0.5f) * Tall;
        /// <summary>column 0 to 11, row 0 (3, 6, 9...) to 2 (1, 4, 7...).</summary>
        static int Number(int column, int row) => column * 3 + 3 - row;

        static IEnumerable<Spot> All()
        {
            Spot On(string name, int pays, float x, float y, params int[] numbers) => new Spot { name = name, pays = pays, x = x, y = y, numbers = numbers };
            const float bottom = 3 * Tall;
            yield return On("0", 35, -Zero / 2f, Y(1), 0);
            for (var row = 0; row < 3; row++)
                yield return On($"0 and {3 - row}", 17, 0, Y(row), 0, 3 - row);
            yield return On("0, 2 and 3", 11, 0, Tall, 0, 2, 3);
            yield return On("0, 1 and 2", 11, 0, 2 * Tall, 0, 1, 2);
            yield return On("the first four", 8, 0, bottom, 0, 1, 2, 3);
            for (var c = 0; c < 12; c++)
            {
                int low = c * 3 + 1;
                yield return On($"{low} to {low + 2}", 11, X(c), bottom, low, low + 1, low + 2);
                if (c < 11)
                    yield return On($"{low} to {low + 5}", 5, (c + 1) * Wide, bottom, Enumerable.Range(low, 6).ToArray());
                for (var row = 0; row < 3; row++)
                {
                    var n = Number(c, row);
                    yield return On(n.ToString(), 35, X(c), Y(row), n);
                    if (row < 2)
                        yield return On($"{n - 1} and {n}", 17, X(c), (row + 1) * Tall, n - 1, n);
                    if (c < 11)
                        yield return On($"{n} and {n + 3}", 17, (c + 1) * Wide, Y(row), n, n + 3);
                    if (c < 11 && row < 2)
                        yield return On($"{n - 1}, {n}, {n + 2} and {n + 3}", 8, (c + 1) * Wide, (row + 1) * Tall, n - 1, n, n + 2, n + 3);
                }
            }
            Spot Box(string name, int pays, float x, float y, float wide, float tall, Func<int, bool> which) =>
                new Spot { name = name, pays = pays, x = x, y = y, wide = wide, tall = tall, numbers = Enumerable.Range(1, 36).Where(which).ToArray() };
            for (var row = 0; row < 3; row++)
            {
                var r = row;
                yield return Box($"the column of {3 - row}", 2, 12.5f * Wide, Y(row), Wide, Tall, n => (3 - n % 3) % 3 == r);
            }
            for (var d = 0; d < 3; d++)
            {
                var low = d * 12;
                yield return Box($"{low + 1} to {low + 12}", 2, (d * 4 + 2) * Wide, bottom + Dozens / 2f, 4 * Wide, Dozens, n => n > low && n <= low + 12);
            }
            var evens = new (string, Func<int, bool>)[] { ("1 to 18", n => n <= 18), ("even", n => n % 2 == 0), ("black", n => !Red(n)), ("red", Red), ("odd", n => n % 2 == 1), ("19 to 36", n => n > 18) };
            for (var i = 0; i < 6; i++)
                yield return Box(evens[i].Item1, 1, (i * 2 + 1) * Wide, bottom + Dozens + Evens / 2f, 2 * Wide, Evens, evens[i].Item2);
        }

        /// <summary>The spot you mean when you point here, or null off the cloth.</summary>
        public static Spot Nearest(float x, float y)
        {
            foreach (var s in spots)
                if (s.wide > 0f && Math.Abs(x - s.x) < s.wide / 2f && Math.Abs(y - s.y) < s.tall / 2f && (s.pays != 2 || y > 3 * Tall + 0.014f || x > 12 * Wide))
                    return s;
            // the numbers, their lines and corners. Everything in the zero's box that isn't on its line is the zero
            if (x < -Zero || x > 12 * Wide || y < 0f || y > 3 * Tall + 0.014f)
                return null;
            if (x < -0.016f)
                return spots[0];
            Spot best = null;
            var near = float.MaxValue;
            foreach (var s in spots)
            {
                if (s.wide > 0f || s.numbers.Length == 1 && s.numbers[0] == 0)
                    continue;
                // a number is most of its box: only close to a line do you mean the line
                float dx = Math.Abs(x - s.x), dy = Math.Abs(y - s.y);
                var d = dx * dx + dy * dy - (s.numbers.Length == 1 ? 0.0006f : 0f);
                if (d < near)
                    (near, best) = (d, s);
            }
            return best;
        }

        /// <summary>What comes back for this much on a spot, the stake included.</summary>
        public static int Pays(Spot spot, int money, int number) => Array.IndexOf(spot.numbers, number) >= 0 ? money * (spot.pays + 1) : 0;
    }
}
