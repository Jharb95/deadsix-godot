using System;

namespace DeadSix
{
    // Everything in the Rules folder is plain arithmetic that doesn't need Unity, so tools/unity/rules can check it on its own.

    /// <summary>How many zombies come, how strong they are and when the next round starts. The same numbers as the Godot version.</summary>
    public class Rounds
    {
        public const int MostAtOnce = 24;
        public const float Break = 9f;                  // seconds between two rounds
        public const int BossEvery = 5;                 // rounds
        const float BossWait = 5f;                      // seconds into a boss round before he comes
        const float BossCrowd = 0.5f;                   // share of the normal zombies that come along with him
        static readonly int[] first = { 6, 8, 13, 18, 24 };
        const int MorePerRound = 6;                     // after that list
        const float MorePerFriend = 0.5f;               // share of those zombies that come on top for every friend

        readonly Random dice;

        public int Now { get; private set; }            // the round being played, 0 before the first one
        public bool Fighting { get; private set; }
        public int ToCome { get; private set; }         // zombies of this round that aren't here yet
        public float untilNext = 3f;                    // seconds to the next round, during a break
        public int people = 1;                          // who are playing
        public bool hold;                               // for testing: nothing new comes
        float nextZombie, bossDue;

        public event Action<int> Started, Finished;
        public event Action<string> Send;               // a zombie of this kind has to come up now

        public Rounds(Random dice) => this.dice = dice;

        public static int Zombies(int round) =>
            round <= first.Length ? first[round - 1] : first[first.Length - 1] + (round - first.Length) * MorePerRound;

        public static int Zombies(int round, int people) => (int)(Zombies(round) * (1f + MorePerFriend * (people - 1)));

        public static bool IsBossRound(int round) => round > 0 && round % BossEvery == 0;

        /// <summary>
        /// A walker's health: 150, and 100 more each round up to round 5. It stays there while you save up for gun upgrades,
        /// climbs slowly from round 11 and stops at 2200.
        /// </summary>
        public static float Health(int round)
        {
            var early = Math.Min(150f + 100f * (round - 1), 550f);
            return Math.Min(early + 50f * Math.Max(round - 10, 0), 2200f);
        }

        public static float BossHealth(int round)
        {
            var again = Math.Max(round / BossEvery, 1) - 1;
            return Health(round) * Math.Min(10f + 3f * again, 25f);
        }

        /// <summary>How likely a zombie is to run instead of walk.</summary>
        public static float RunChance(int round) => Math.Min(Math.Max((round - 2) * 0.16f, 0f), 0.85f);

        /// <summary>Call every frame with how many zombies are alive.</summary>
        public void Tick(float dt, int alive)
        {
            if (!Fighting)
            {
                untilNext -= dt;
                if (untilNext <= 0f)
                    Begin(Now + 1);
                return;
            }
            if (hold)
                return;
            nextZombie -= dt;
            if (ToCome > 0 && alive < MostAtOnce && nextZombie <= 0f)
            {
                nextZombie = Math.Max(0.35f, 2f - Now * 0.12f);
                ToCome--;
                Send?.Invoke(Pick());
                return;                                 // it counts as alive from the next frame on
            }
            if (bossDue > 0f)
            {
                bossDue -= dt;
                if (bossDue > 0f)
                    return;
                Send?.Invoke("boss");
                return;
            }
            if (ToCome > 0 || alive > 0)
                return;
            Fighting = false;
            untilNext = Break;
            Finished?.Invoke(Now);
        }

        public void Begin(int round)
        {
            Now = round;
            Fighting = true;
            ToCome = Zombies(round, people);
            nextZombie = 1f;
            bossDue = 0f;
            if (IsBossRound(round))
            {
                ToCome = (int)(ToCome * BossCrowd);
                bossDue = BossWait;
            }
            Started?.Invoke(round);
        }

        /// <summary>For a friend's computer, where the host sends the zombies: this is the round, and is it still going?</summary>
        public void Hear(int round, bool fighting)
        {
            var (was, fought) = (Now, Fighting);
            Now = round;
            Fighting = fighting;
            if (fighting && (round != was || !fought))
                Started?.Invoke(round);
            else if (!fighting && fought)
                Finished?.Invoke(round);
        }

        /// <summary>Nothing new comes up for this long (a Nuke gives you a breather).</summary>
        public void Pause(float seconds) => nextZombie = Math.Max(nextZombie, seconds);

        /// <summary>For testing: the next round to start is this one, in a moment.</summary>
        public void JumpTo(int round)
        {
            NoMore();
            Fighting = false;
            Now = round - 1;
            untilNext = 0.5f;
        }

        /// <summary>For testing: nobody else comes this round.</summary>
        public void NoMore()
        {
            ToCome = 0;
            bossDue = 0f;
        }

        string Pick()
        {
            var r = dice.NextDouble();
            if (Now >= 4 && r < 0.15)
                return "brute";
            return Now >= 3 && r < 0.35 ? "runner" : "walker";
        }
    }

    /// <summary>What you earn.</summary>
    public static class Pay
    {
        public const int AtStart = 500, Hit = 10, Kill = 60, Headshot = 100, Knife = 130, Nuke = 1000, Boss = 1000, AllPerks = 2500;
        public const int Ammo = 500;                    // what a refill costs when you already have the gun

        public static int ForKill(bool head, bool knife) => knife ? Knife : head ? Headshot : Kill;
    }
}
