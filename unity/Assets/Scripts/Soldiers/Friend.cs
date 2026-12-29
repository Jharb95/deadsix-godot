using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// A friend in zombies mode online. Their own computer decides where they are, what they shoot and how much health they have;
    /// the host's zombies go for them like for anybody else, and a bite is sent to them.
    /// </summary>
    public class Friend : Teammate
    {
        protected override bool Person => true;
        public enum Is : byte { Up, Down, Out }

        Is life = Is.Out;

        /// <summary>Their map is there: we've heard where they are.</summary>
        public bool Here { get; private set; }
        public override bool Up => Here && life == Is.Up;
        public override bool Down => Here && life == Is.Down;

        public static Friend Join(ZombiesGame game, Person who)
        {
            var f = Make<Friend>(who.id, who.name, SoldierLooks.Other(who.id), false, Vector3.down * 50f, 0f);
            f.Enter(game);
            f.Model.gameObject.SetActive(false);
            return f;
        }

        // ================================================================= what they say
        public static void Tell(Msg m, SoldierState s, Is life, int points) => s.Put(m).Put((byte)life).Put(points);

        public void Hear(Msg m)
        {
            Hear(SoldierState.Read(m));
            var to = (Is)Mathf.Min(m.Byte(), (int)Is.Out);
            Points = m.Int();
            if (Here && life == Is.Up && to != Is.Up)
                game.Tell($"{title} is down");
            Here = true;
            life = to;
            down = life != Is.Up;
            Model.gameObject.SetActive(life != Is.Out);
        }

        /// <summary>They fired, the way they're looking.</summary>
        public void Shoot(string gun)
        {
            if (!Up)
                return;
            ShowShot(gun);
            var dir = Quaternion.Euler(-now.pitch, now.yaw, 0) * Vector3.forward;
            Fx.Tracer(Muzzle, Physics.Raycast(Eye, dir, out var hit, 120f, 1 << Layers.World) ? hit.point : Eye + dir * 120f);
        }

        // ================================================================= what we tell them
        protected override void Bite(float damage, Vector3 from, Zombie by) => Net.Send(new Msg("bitten").Put(damage).Put(from), id);
        protected override void Push(Vector3 by) => Net.Send(new Msg("pushed").Put(by), id);
        public override void GetUp(float health) => Net.Send(new Msg("get up").Put(health), id);
    }
}
