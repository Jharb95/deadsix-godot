using UnityEngine;

namespace DeadSix
{
    /// <summary>Somebody who fights zombies with you: the computer (Mate) or a friend online (Friend).</summary>
    public abstract class Teammate : Bot, IPrey
    {
        protected ZombiesGame game;

        public int Points { get; protected set; }
        public abstract bool Up { get; }
        /// <summary>On the ground, and you can still help them. Not up and not down: out until the next round.</summary>
        public abstract bool Down { get; }

        Vector3 IPrey.Going => Velocity;
        bool IPrey.InAir => (now.doing & Doing.InAir) != 0;
        void IPrey.Bite(float damage, Vector3 from, Zombie by) => Bite(damage, from, by);
        void IPrey.Push(Vector3 by) => Push(by);

        protected abstract void Bite(float damage, Vector3 from, Zombie by);
        protected virtual void Push(Vector3 by) { }

        /// <summary>Somebody helped them up.</summary>
        public abstract void GetUp(float health);

        /// <summary>A new round: whoever was out comes back.</summary>
        public virtual void NewRound() { }

        public void Earn(int points) => Points += points;

        protected void Enter(ZombiesGame game)
        {
            this.game = game;
            gameObject.AddComponent<HelpUp>().who = this;
        }

        /// <summary>Hold E next to them.</summary>
        class HelpUp : Usable
        {
            public Teammate who;
            protected override Vector3 Spot => who.Feet + Vector3.up * 0.8f;
            public override bool HasDot => false;
            public override string Prompt(Player p) => who && who.Down && p.alive ? $"Hold E to help {who.title} up" : "";
            public override void Use(Player p) => who.game.StartHelping(who);
        }
    }
}
