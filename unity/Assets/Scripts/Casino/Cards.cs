using System;
using System.Collections.Generic;

namespace DeadSix
{
    /// <summary>One playing card. rank: 2 to 14, 11 is the jack and 14 the ace. suit: clubs, diamonds, hearts, spades.</summary>
    public readonly struct Card
    {
        public readonly int rank, suit;

        public Card(int rank, int suit) => (this.rank, this.suit) = (rank, suit);

        /// <summary>0 to 51: its place in the picture of all cards, and in a new deck.</summary>
        public int Index => suit * 13 + rank - 2;
        public static Card At(int index) => new Card(index % 13 + 2, index / 13);

        static readonly string[] one = { "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "jack", "queen", "king", "ace" };
        public static string Name(int rank) => one[rank - 2];
        public static string Many(int rank) => rank == 6 ? "sixes" : one[rank - 2] + "s";

        /// <summary>Short, such as "Kh" for the king of hearts.</summary>
        public override string ToString() => "23456789TJQKA"[rank - 2] + "cdhs"[suit].ToString();
        public static Card Read(string s) => new Card("23456789TJQKA".IndexOf(s[0]) + 2, "cdhs".IndexOf(s[1]));
    }

    /// <summary>One or more decks of 52 cards, shuffled together. Cards that were dealt only come back when it's shuffled again.</summary>
    public class Deck
    {
        readonly Card[] cards;
        readonly Random dice;
        int next;

        public Deck(int packs, Random dice)
        {
            this.dice = dice;
            cards = new Card[packs * 52];
            for (var i = 0; i < cards.Length; i++)
                cards[i] = Card.At(i % 52);
            Shuffle();
        }

        public int Count => cards.Length;
        public int Left => cards.Length - next;

        /// <summary>Every order is equally likely (Fisher and Yates).</summary>
        public void Shuffle()
        {
            next = 0;
            for (var i = cards.Length - 1; i > 0; i--)
            {
                var j = dice.Next(i + 1);
                (cards[i], cards[j]) = (cards[j], cards[i]);
            }
        }

        public Card Draw() => cards[next++];

        /// <summary>For tests: these come next.</summary>
        public void Stack(string coming)
        {
            var at = next;
            foreach (var s in coming.Split(' '))
            {
                var want = Card.Read(s);
                var from = Array.FindIndex(cards, at, c => c.Index == want.Index);
                (cards[at], cards[from]) = (cards[from], cards[at]);
                at++;
            }
        }
    }
}
