using System.Linq;
using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// Getting out by helicopter. Walk into the green smoke and it's called: it takes 20 seconds until its rope is on the ground, and then it
    /// waits for 40. Hold on to the rope with E: your gun goes on your back, it pulls you up and flies off while you still hang under
    /// it, and you climb in. On the rope and in the open door you can be shot like anywhere else, and whoever dies there falls. Only when
    /// everybody sits inside and the doors have slid shut nothing can happen to you any more, and the raid is over for you. The host
    /// decides when it comes, who's on it and when it leaves; where everything is follows from that, see Helicopter. After the end of the
    /// mission The Gulag in Call of Duty: Modern Warfare 2.
    /// </summary>
    public partial class RaidGame
    {
        const float SeesHeli = 45f;                 // metres: this near, you hear what it's doing
        const float NextBot = 1.3f;                 // seconds between two bots on the rope
        const float SquadComes = 15f;               // metres: bots of your squad come along if they're this near
        const float GoesAfter = 0.6f;               // seconds after it has pulled the last one off the ground, it flies off
        const float WaitsForSquad = 4.5f;           // seconds it gives the rest of a squad to get to the rope

        Helicopter flight;                          // the one that has you on its rope
        Helicopter.Rider ride;
        float calledAt = -9f;
        bool toldTaken;                             // that others have the helicopter of the exit you stand in

        /// <summary>You're on the rope.</summary>
        public bool Riding => ride != null;

        void ListenForHeli()
        {
            Net.FromHost("heli", (by, m) => HeliComes(m.Byte(), m.Float(), m.Float(), true));
            Net.FromHost("on rope", (by, m) => OnRope(m.Byte(), Find(m.Int()), m.Float(), m.Float(), m.Byte(), m.Float(), m.Vector()));
            Net.FromHost("off rope", (by, m) => OffRope(m.Int()));
            // what the host is asked
            Net.FromAnyone("call heli", (by, m) => CallHeli(Exit(m.Byte())));
            Net.FromAnyone("hold rope", (by, m) => { if (Find(by) is Raider f) HoldRope(Exit(m.Byte()), f); });
            Net.FromAnyone("let go", (by, m) =>
            {
                if (!Net.IsHost || !(Find(by) is Raider f))
                    return;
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
            // it goes as soon as this one is off the ground, or a bit later when others of the squad are still on their way
            var comes = Crew(f.team).Any(o => o != f && o.alive && o.Here && !IsOnRope(o) && (!o.bot || !Downed(o)) && Vector3.Distance(o.At, f.At) < SquadComes);
            var lift = h.NextLift();
            var goes = Mathf.Max(lift + GoesAfter, comes ? h.since + WaitsForSquad : 0f);
            var first = h.riders.Count == 0;
            Tell(new Msg("on rope").Put((byte)exits.IndexOf(e)).Put(f.id).Put(h.since).Put(lift).Put((byte)slot).Put(first ? goes : Mathf.Max(h.leaves, goes)).Put(f.At));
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

        /// <summary>Host, every frame: bots that sit behind shut doors are gone.</summary>
        void BotsFlyOff()
        {
            foreach (var e in exits)
            {
                if (!e.Called)
                    continue;
                foreach (var r in e.heli.riders.ToArray())
                    if (e.heli.Safe(r) && Find(r.id) is Raider f && f.bot && f.alive)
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

        void OnRope(int i, Fighter f, float from, float lift, int slot, float leaves, Vector3 stood)
        {
            var e = Exit(i);
            if (f == null || !e || !e.heli || !f.alive)
                return;
            e.heli.leaves = leaves;
            if (f != Me)
            {
                if (f.body)
                    e.heli.Take(f.id, f.body, from, lift, slot, f.At);
                return;
            }
            if (!Inside || Riding)
                return;
            job = null;
            CloseMenu();
            if (Car.Mine)
                return;
            Board.CloseAll();
            (flight, ride) = (e.heli, e.heli.Take(f.id, null, from, lift, slot, player.transform.position));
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
            hud.Big("HOLD ON", "You can still be shot until you're inside and the doors are shut", 4f, Color.Lerp(ExitZone.green, Color.white, 0.25f));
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
        float rideLook, ridePitch, looked, turned;
        bool pulled;

        /// <summary>Your eyes, seen from your soles: on the rope, and on the bench.</summary>
        static readonly Vector3 rideEyes = new Vector3(0f, 1.60f, 0.02f), benchEyes = new Vector3(0f, 1.24f, 0.02f);

        void PlaceEyes()
        {
            var to = ride.at + ride.turn * Vector3.Lerp(rideEyes, benchEyes, Calc.Smooth(0f, 0.6f, ride.inside));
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
            TellTaken(here);
            if (!here || !wentAway || handsUp || here.Called || Time.time - calledAt < 1f)
                return;
            calledAt = Time.time;
            Net.Send(new Msg("call heli").Put((byte)exits.IndexOf(here)), Net.Host1);
        }

        /// <summary>
        /// Others took the helicopter here before you: until it's out of sight no other can come, so you'd stand in the smoke and nothing
        /// would happen. You're told once, each time you walk in, that the next one comes by itself.
        /// </summary>
        void TellTaken(ExitZone here)
        {
            if (!here || handsUp || !here.Called || !here.heli.Taken)
            {
                toldTaken = toldTaken && here && here.Called;        // a new one, or you went away: next time you're told again
                return;
            }
            if (toldTaken || !wentAway)
                return;
            toldTaken = true;
            hud.Big("HELICOPTER TAKEN", $"Stay in the smoke: the next one is called for you in about {Mathf.Max(1, Mathf.RoundToInt(here.heli.GoneIn))} seconds",
                5f, Color.Lerp(ExitZone.green, Color.white, 0.25f));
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
                looked = turned = 0f;
            }
            else
            {
                // as in The Gulag: up along the rope as it yanks you off the ground, then down at the streets, where the shots come from.
                // Inside you turn to the door you came in by, and watch it slide shut. The mouse still turns your head
                float lift = ride.lift - ride.from, top = flight.Top(ride) - ride.from;
                var look = 32f * Calc.Smooth(lift - 0.2f, lift + 0.5f, t) - 54f * Calc.Smooth(lift + 1.2f, lift + 3f, t) + 14f * Calc.Smooth(top, top + Helicopter.ClimbsIn, t);
                player.move.pitch = Mathf.Clamp(player.move.pitch + look - looked, -80f, 80f);
                looked = look;
                var turn = 72f * flight.DoorSide * Calc.Smooth(top + 0.3f * Helicopter.ClimbsIn, top + Helicopter.ClimbsIn, t);
                player.move.seatLook += turn - turned;
                turned = turn;
            }
            if (!pulled && flight.since > ride.lift)
            {
                pulled = true;
                player.guns.Shake(0.5f, 0.35f);
            }
            if (flight.Safe(ride) && flight.Doors >= 1f && flight.since > flight.Shut + Helicopter.Shuts + AfterDoors)
                GetAway();
        }

        const float AfterDoors = 0.6f;              // seconds you look at the shut door before the last screen

        /// <summary>You made it. The last screen comes up while you sit in it.</summary>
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
