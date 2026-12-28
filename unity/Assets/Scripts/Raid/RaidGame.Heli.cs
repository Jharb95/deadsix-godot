using System.Linq;
using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// Getting out by helicopter. Walk into the green smoke and it's called: it takes 20 seconds until its rope is on the ground, and then it
    /// waits for 40. Hold on to the rope with E: your gun goes on your back and it pulls you up and flies off with you. From the
    /// moment you hold it nothing can happen to you any more. The host decides when it comes, who's on it and when it leaves; where
    /// everything is follows from that, see Helicopter. After the end of the mission The Gulag in Call of Duty: Modern Warfare 2.
    /// </summary>
    public partial class RaidGame
    {
        const float SeesHeli = 45f;                 // metres: this near, you hear what it's doing
        const float NextBot = 1.3f;                 // seconds between two bots on the rope
        const float SquadComes = 15f;               // metres: bots of your squad come along if they're this near

        Helicopter flight;                          // the one that has you on its rope
        Helicopter.Rider ride;
        float calledAt = -9f;

        /// <summary>You're on the rope.</summary>
        public bool Riding => ride != null;

        void ListenForHeli()
        {
            Net.FromHost("heli", (by, m) => HeliComes(m.Byte(), m.Float(), m.Float(), true));
            Net.FromHost("on rope", (by, m) => OnRope(m.Byte(), Find(m.Int()), m.Float(), m.Byte(), m.Float(), m.Vector()));
            Net.FromHost("off rope", (by, m) => OffRope(m.Int()));
            // what the host is asked
            Net.FromAnyone("call heli", (by, m) => CallHeli(Exit(m.Byte())));
            Net.FromAnyone("hold rope", (by, m) => { if (Find(by) is Raider f) HoldRope(Exit(m.Byte()), f); });
            Net.FromAnyone("let go", (by, m) =>
            {
                if (!Net.IsHost || !(Find(by) is Raider f))
                    return;
                f.shield = 0f;
                Tell(new Msg("off rope").Put(f.id));
            });
        }

        ExitZone Exit(int i) => i < exits.Count ? exits[i] : null;

        // ================================================================= the host
        public void CallHeli(ExitZone e)
        {
            if (Net.IsHost && running && e && !e.Called)
                Tell(new Msg("heli").Put((byte)exits.IndexOf(e)).Put(0f).Put(Helicopter.RopeDown + Helicopter.Stays));
        }

        /// <summary>Somebody takes the rope. True if they have it.</summary>
        public bool HoldRope(ExitZone e, Raider f)
        {
            if (!Net.IsHost || !e || !e.Called || !e.heli.Ready || !f.alive || !f.Here || IsOnRope(f) || Vector3.Distance(f.At, e.RopeSpot) > 5f)
                return false;
            var h = e.heli;
            if (f.bot && h.riders.Any(r => h.since - r.from < NextBot))
                return false;
            var slot = 0;
            while (h.riders.Any(r => r.slot == slot))
                slot++;
            if (Downed(f))
                Tell(new Msg("up").Put(f.id));
            f.shield = 60f;
            // it goes as soon as this one is at the top, or a bit later when others are still on their way
            var comes = Crew(f.team).Any(o => o != f && o.bot && o.alive && o.body && !IsOnRope(o) && !Downed(o) && Vector3.Distance(o.At, f.At) < SquadComes);
            var goes = h.since + h.Climb(slot) - 0.5f;
            var first = h.riders.Count == 0;
            Tell(new Msg("on rope").Put((byte)exits.IndexOf(e)).Put(f.id).Put(h.since).Put((byte)slot).Put(first ? goes : Mathf.Max(h.leaves, goes)).Put(f.At));
            if (comes && f.team != Cops)
                SquadClimbs(f.team, e);
            return true;
        }

        /// <summary>The bots of a squad that are near the rope go up one after another.</summary>
        public void SquadClimbs(int team, ExitZone e)
        {
            foreach (var f in Crew(team))
                if (f.alive && f.body is RaidBot b && Vector3.Distance(f.At, e.transform.position) < SquadComes)
                    b.climbs = e;
        }

        public static bool IsOnRope(Fighter f) => f.body && f.body.rope != null || f.you && f.you.move.hangs;

        /// <summary>Host, every frame: bots that are gone.</summary>
        void BotsFlyOff()
        {
            foreach (var e in exits)
            {
                if (!e.Called)
                    continue;
                foreach (var r in e.heli.riders.ToArray())
                    if (e.heli.since >= r.ends && Find(r.id) is Raider f && f.bot && f.alive)
                        Gone(f);
            }
        }

        // ================================================================= everybody
        void HeliComes(int i, float since, float leaves, bool news)
        {
            var e = Exit(i);
            if (!e)
                return;
            if (!e.heli)
            {
                e.heli = Helicopter.Make(e);
                RopePoint.Make(this, e);
            }
            e.heli.Call(since, leaves);
            if (!news || !Inside || Vector3.Distance(player.transform.position, e.transform.position) > SeesHeli)
                return;
            Sfx.Play("ui_click", -6f);
            hud.Big("HELICOPTER INBOUND", $"It drops a rope in the green smoke in {Mathf.RoundToInt(Helicopter.RopeDown - since)} seconds", 5f, Color.Lerp(ExitZone.green, Color.white, 0.25f));
            OwnBody.Of(player);                     // so that it's there when you take the rope
        }

        void OnRope(int i, Fighter f, float from, int slot, float leaves, Vector3 stood)
        {
            var e = Exit(i);
            if (f == null || !e || !e.heli || !f.alive)
                return;
            e.heli.leaves = leaves;
            if (f != Me)
            {
                if (f.body)
                    e.heli.Take(f.id, f.body, from, slot, f.At);
                return;
            }
            if (!Inside || Riding)
                return;
            job = null;
            CloseMenu();
            if (Car.Mine)
                return;
            Board.CloseAll();
            (flight, ride) = (e.heli, e.heli.Take(f.id, null, from, slot, player.transform.position));
            ride.tall = OwnBody.Size;
            byWhom = e.title;
            (rideFrom, ridePitch) = (player.view.transform.position, player.move.pitch);
            PlaceEyes();
            player.move.Sit(flight.eyes, 150f);
            player.move.hangs = true;
            rideLook = player.move.seatLook;
            OwnBody.Of(player).rope = ride;
            player.guns.StopReload();
            hud.Prompt("");
        }

        void OffRope(int id)
        {
            foreach (var e in exits)
                if (e.heli)
                    e.heli.LetGo(id);
            if (Me != null && id == Me.id)
                StopRiding();
        }

        // ================================================================= you
        Vector3 rideFrom;
        float rideLook, ridePitch, looked;
        bool pulled;

        /// <summary>Your eyes, seen from your soles on the rope.</summary>
        static readonly Vector3 rideEyes = new Vector3(0f, 1.60f, 0.02f);

        void PlaceEyes()
        {
            var to = ride.at + ride.turn * rideEyes;
            // the rope shakes when it takes your weight, and a little all the way up
            var since = ride.t - Helicopter.Lift;
            var jerk = since > 0f ? Mathf.Exp(-since * 3f) * Mathf.Sin(since * 17f) * 0.05f : 0f;
            var k = Calc.Smooth(0.05f, 0.6f, ride.t);
            flight.eyes.SetPositionAndRotation(Vector3.Lerp(rideFrom, to, k) + Vector3.up * jerk,
                Quaternion.Slerp(Quaternion.Euler(0, ride.yaw, 0), ride.turn, k));
        }

        void WatchExits(float dt)
        {
            if (Riding)
            {
                Ride();
                return;
            }
            var here = exits.Find(e => e.Holds(player.transform.position));
            if (!here)
                wentAway = true;
            if (!here || !wentAway || handsUp || here.Called || Time.time - calledAt < 1f)
                return;
            calledAt = Time.time;
            Net.Send(new Msg("call heli").Put((byte)exits.IndexOf(here)), Net.Host1);
        }

        void Ride()
        {
            if (player.move.seat != flight.eyes)            // the debug menu took you somewhere else
            {
                Net.Send(new Msg("let go"), Net.Host1);
                StopRiding();
                return;
            }
            var t = ride.t;
            player.guns.slung = Mathf.Clamp01(t / Helicopter.Sling);
            if (t < 0.7f)                                   // you look at your hands on the rope
            {
                var k = Calc.Smooth(0f, 0.6f, t);
                player.move.seatLook = Mathf.LerpAngle(rideLook, 0f, k);
                player.move.pitch = Mathf.Lerp(ridePitch, -5f, k);
                looked = 0f;
            }
            else
            {
                // as in The Gulag: up along the rope as it pulls, and down at the city as you fly off. The mouse still turns your head
                var top = flight.Climb(ride.slot);
                var look = 32f * Calc.Smooth(Helicopter.Lift - 0.2f, Helicopter.Lift + 0.5f, t) - 58f * Calc.Smooth(top - 0.4f, top + 1.6f, t);
                player.move.pitch = Mathf.Clamp(player.move.pitch + look - looked, -80f, 80f);
                looked = look;
            }
            if (!pulled && t > Helicopter.Lift)
            {
                pulled = true;
                player.guns.Shake(0.5f, 0.35f);
            }
            if (t < flight.RideTime(ride.slot))
                return;
            GetAway();
        }

        /// <summary>You made it. The last screen comes up while you still hang there.</summary>
        void GetAway()
        {
            Net.Send(new Msg("im out").Put(player.transform.position), Net.Host1);
            Finish(cop ? "shift" : "left");
        }

        void StopRiding()
        {
            if (!Riding)
                return;
            flight.LetGo(Me.id);
            (flight, ride, pulled) = (null, null, false);
            player.guns.slung = 0f;
            if (OwnBody.Now)
                OwnBody.Now.rope = null;
        }

        /// <summary>After everything else has moved, or the rope would shake before your eyes.</summary>
        void LateUpdate()
        {
            if (!Riding || player.move.seat != flight.eyes)
                return;
            PlaceEyes();
            player.move.Follow();
        }

        public bool CanTakeRope(ExitZone e) => Inside && !Riding && !handsUp && !Car.Mine && e.Called && e.heli.Ready;

        public void TakeRope(ExitZone e)
        {
            if (CanTakeRope(e))
                Net.Send(new Msg("hold rope").Put((byte)exits.IndexOf(e)), Net.Host1);
        }

        /// <summary>What the bar on the screen says about the helicopter near you, and how full it is. Nothing: "".</summary>
        public string HeliNews(out float part)
        {
            part = 0f;
            var e = NearestExit(player.transform.position);
            if (!e || !e.Called || Riding || Vector3.Distance(player.transform.position, e.transform.position) > SeesHeli)
                return "";
            var h = e.heli;
            if (h.since < Helicopter.RopeDown)
            {
                part = h.since / Helicopter.RopeDown;
                return $"Helicopter   {Mathf.CeilToInt(Helicopter.RopeDown - h.since)}";
            }
            var left = h.leaves - h.since;
            part = left / Helicopter.Stays;
            return left > 0f ? $"Grab the rope   {Mathf.CeilToInt(left)}" : "";
        }
    }

    /// <summary>The end of the rope: what you use to be pulled up.</summary>
    public class RopePoint : Usable
    {
        RaidGame game;
        ExitZone exit;

        public static void Make(RaidGame game, ExitZone exit)
        {
            var p = new GameObject("Rope point").AddComponent<RopePoint>();
            p.transform.SetParent(exit.transform, false);
            p.transform.position = exit.RopeSpot;
            (p.game, p.exit) = (game, exit);
        }

        // where you look at it: the rope is as long as you are tall, so any height is fine
        protected override Vector3 Spot => transform.position + Vector3.up * Mathf.Clamp((Player.Here ? Player.Here.view.transform.position.y - transform.position.y : 1.4f) - 0.1f, 0.4f, 1.8f);
        public override bool HasDot => game.CanTakeRope(exit);
        protected override bool Open(Vector3 eye) => true;
        public override string Prompt(Player p) => game.CanTakeRope(exit) ? "Press E to grab the rope" : "";
        public override void Use(Player p) => game.TakeRope(exit);
    }
}
