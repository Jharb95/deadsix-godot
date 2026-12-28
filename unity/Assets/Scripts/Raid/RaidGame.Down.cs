using System;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DeadSix
{
    /// <summary>
    /// Robbers don't die right away, like in ROB RUN: at no health they go down on hands and knees. Then they can only crawl.
    ///   a cop       can walk up to them and arrest them, if they're wanted, for the same pay as somebody with their hands up
    ///   a squadmate can help them up again
    ///   otherwise   they bleed out after a minute, or somebody finishes them
    /// Cops still die: they come back by themselves. Your own computer keeps your health and your clock, the host those of the bots.
    /// </summary>
    public partial class RaidGame
    {
        public const float BleedOut = 60f, HelpTime = 7f;       // seconds
        public const float DownFor = 1.4f;                      // seconds until you can move, and nothing hurts you that long
        const float Tough = 1.5f;                               // on the ground it takes this many times as much to kill you
        const float UpAgain = 50f;                              // health
        const float Crawling = 0.36f;                           // of how fast you go crouched
        const float HoldToGiveUp = 1.5f;                        // seconds
        const float HelpsFrom = 40f;                            // metres: bots go this far to help a squadmate

        public bool downed;                                     // you
        public float bleeds, givingIn;                          // seconds you have left, and how long you've been holding the key to give up
        float downSince;

        void ListenForDown()
        {
            Net.FromHost("downed", (by, m) => WentDown(Find(m.Int()), Find(m.Int()), m.Bool()));
            Net.FromHost("up", (by, m) => GotUp(Find(m.Int())));
            // what the host is asked
            Net.FromAnyone("im down", (by, m) =>
            {
                if (Net.IsHost && Find(by) is Raider f && f.alive)
                    PutDown(Find(m.Int()), f, "", m.Bool());
            });
            Net.FromAnyone("help", (by, m) =>
            {
                if (Net.IsHost && Find(by) is Raider f)
                    HelpUp(f, Find(m.Int()));
            });
        }

        public static bool Downed(Fighter f) => f.alive && R(f).Is(Raider.Downed);
        static bool CanGoDown(Raider f) => f.team != Cops && !f.Is(Raider.Downed);

        // ================================================================= you
        /// <summary>Your health is gone. True: you're down, not dead.</summary>
        bool FallDown()
        {
            if (!Inside || cop || downed || Riding)     // on the helicopter's rope there's no going down: you fall
                return false;
            downed = true;
            bleeds = BleedOut;
            downSince = Time.time;
            givingIn = 0f;
            (job, handsUp) = (null, false);
            player.vitals.health = Vitals.Full;
            player.vitals.safe = DownFor;
            player.move.crawling = true;
            player.guns.StopReload();
            player.guns.left.Stop();
            if (menu && !paused)
                CloseMenu();
            Net.Send(new Msg("im down").Put(lastHitBy != null ? lastHitBy.id : 0).Put(lastHead), Net.Host1);
            return true;
        }

        void StopCrawling()
        {
            downed = false;
            player.move.crawling = false;
        }

        void Bleed(float dt)
        {
            if (!downed)
                return;
            bleeds -= dt;
            givingIn = !paused && Controls.enabled && Keyboard.current[Key.X].isPressed && Time.time - downSince > DownFor ? givingIn + dt : 0f;
            player.hurt = Mathf.Max(player.hurt, 0.4f + 0.2f * Mathf.Sin(Time.time * 4f));
            if (bleeds <= 0f || givingIn >= HoldToGiveUp)
                player.SetHealth(0f, 0f);
        }

        /// <summary>How much of it is left, 0..1.</summary>
        public float GivingIn => givingIn / HoldToGiveUp;

        /// <summary>Somebody of your squad who could still help you.</summary>
        public bool HelpAround => Crew(Me.team).Any(f => f != Me && f.alive && f.Here && !Downed(f));

        // ================================================================= everybody
        void WentDown(Fighter f, Fighter by, bool head)
        {
            if (f == null || !f.alive)
                return;
            f.flags |= Raider.Downed;
            if (f != Me && (Matters(f) || by != null && Matters(by)))
                board.Line($"{f.name} is down");
            if (by != null && by == Me && f != Me)
                hud.ShowHit(head, true);
        }

        void GotUp(Fighter f)
        {
            if (f == null)
                return;
            f.flags &= ~Raider.Downed;
            if (f != Me || !downed || !Inside)
                return;
            StopCrawling();
            player.StandUp(UpAgain);
            player.vitals.safe = DownFor;
            hud.Big("BACK ON YOUR FEET", "", 2.5f, new Color(0.45f, 0.95f, 0.55f));
        }

        // ================================================================= the host
        /// <summary>by: can be null.</summary>
        void PutDown(Fighter by, Raider f, string gun, bool head)
        {
            (f.downedBy, f.downedWith) = (by != null ? by.id : 0, gun);
            f.shield = DownFor;
            f.bleeds = BleedOut;
            f.armor = f.bot ? 0f : f.armor;
            f.health = Vitals.Full;
            if (f.body is RaidBot b)
                b.GoDown();
            Tell(new Msg("downed").Put(f.id).Put(f.downedBy).Put(head));
        }

        void HelpUp(Raider by, Fighter who)
        {
            if (!running || !(who is Raider f) || !Downed(f) || !by.alive || Downed(by) || by.team != f.team || !by.Here || !f.Here || Vector3.Distance(by.At, f.At) > 4f)
                return;
            f.health = UpAgain;
            f.sinceHurt = 0f;
            f.shield = DownFor;
            Tell(new Msg("up").Put(f.id));
        }

        /// <summary>Host, every frame, for a bot on the ground.</summary>
        void BleedBot(Raider f, float dt)
        {
            f.bleeds -= dt;
            if (f.bleeds <= 0f)
                Kill(Find(f.downedBy) as Raider, f, f.downedWith, false, Vector3.down, Limb.None, LootOf(f));
        }

        System.Collections.Generic.List<Stack> LootOf(Raider f) => Loot.OfBot(f.gun, f.armor, f.body is RaidBot b ? b.searched : 0);

        /// <summary>For bots: the nearest of their squad who's on the ground, or who isn't.</summary>
        public Raider Mate(Fighter of, bool down)
        {
            Fighter best = null;
            var near = HelpsFrom;
            foreach (var f in fighters)
            {
                if (f == of || f.team != of.team || !f.alive || !f.Here || Downed(f) != down)
                    continue;
                var far = Vector3.Distance(f.At, of.At);
                if (far < near)
                    (near, best) = (far, f);
            }
            return (Raider)best;
        }

        public void BotHelps(Raider by, Raider f) => HelpUp(by, f);

        public bool CopNear(Vector3 at, float within) => fighters.Exists(f => f.team == Cops && f.alive && f.Here && Vector3.Distance(f.At, at) < within);

        // ================================================================= what you can do for them
        public bool CanHelp(Raider who) => !cop && !downed && who.team == Me.team && Downed(who);

        public void StartHelping(Raider who)
        {
            if (!Free || !CanHelp(who))
                return;
            Sfx.Play("rustle", -6f);
            StartJob("Helping " + who.name + " up", HelpTime, () => Net.Send(new Msg("help").Put(who.id), Net.Host1));
        }

        /// <summary>Whether a cop can put cuffs on them: hands up, or badly hurt and wanted.</summary>
        public bool CanBeTaken(Fighter f) => f.alive && f.team != Cops && (GaveUp(f) || Downed(f) && R(f).Is(Raider.Wanted));
    }
}
