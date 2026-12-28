using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DeadSix
{
    /// <summary>Somebody the computer plays: sitting at a table or a bar, or standing around.</summary>
    public class Guest : Soldier
    {
        protected override bool Person => false;            // nobody has to step aside for them
        static readonly string[] looks = { "", "plo" };
        public static readonly string[] names = { "Dutch", "Rosa", "Mickey", "Lou", "Sal", "Nadia", "Cisco", "Hank", "Vera", "Otis", "June", "Rio", "Walt" };

        float reaches = -1f, glance, until;

        /// <param name="chair">what they sit on, or null</param>
        public static Guest Make(int number, Transform on, Vector3 at, float yaw, SoldierBody.Chair chair)
        {
            var g = Make<Guest>(100 + number, names[number % names.Length], looks[number % looks.Length], false, on.TransformPoint(at), on.eulerAngles.y + yaw);
            g.silent = true;
            g.chair = chair;
            return g;
        }

        /// <summary>A hand goes to the cloth, for a card or a chip.</summary>
        public void Reach() => reaches = 0f;

        protected override void Think(float dt)
        {
            if (chair == null)
                return;
            if (reaches >= 0f)
                reaches = reaches + dt / 0.9f is var r && r < 1f ? r : -1f;
            chair.reach = reaches < 0f ? 0f : Mathf.Sin(reaches * Mathf.PI);
            if ((until -= dt) < 0f)                         // looks around a bit, mostly down at the table
                (until, glance) = (UnityEngine.Random.Range(1.5f, 5f), UnityEngine.Random.value < 0.35f ? UnityEngine.Random.Range(-0.7f, 0.7f) : 0f);
            chair.look = Vector2.Lerp(chair.look, new Vector2(glance, glance == 0f ? 0.42f : 0.10f), Calc.Toward(4f, dt));
        }
    }

    /// <summary>
    /// A table in the casino where you can sit down and play. The game on it goes on whether you're there or not. Its own z axis points to the
    /// dealer, who can't be seen: cards and chips move by themselves. x and z below are on the cloth, in metres.
    /// </summary>
    public abstract class CasinoTable : Usable
    {
        /// <summary>The one you sit at.</summary>
        public static CasinoTable Mine { get; private set; }

        protected static Profile Me => Profile.Me;
        protected Player you;
        protected TableScreen screen;
        protected readonly System.Random dice = new System.Random();
        protected bool Here => Mine == this;

        protected abstract string Title { get; }
        protected abstract string Rules { get; }
        protected abstract float Cloth { get; }             // how high it is
        /// <summary>The place kept for you, on the floor.</summary>
        protected abstract Vector3 Seat { get; }
        /// <summary>Where you look from and to, while you play.</summary>
        protected abstract (Vector3 eye, Vector3 to, float fov) View { get; }
        protected abstract void Guests();
        /// <summary>One hand or spin after the other, for ever.</summary>
        protected abstract IEnumerator Round();
        /// <summary>You sat down: put your buttons on the screen.</summary>
        protected abstract void Sat();
        /// <summary>You get up, maybe in the middle of a hand. Whatever is yours and not in play comes back.</summary>
        protected abstract void Up();

        protected override Vector3 Spot => transform.TransformPoint(Seat + new Vector3(0, Cloth + 0.1f, 0.35f));
        protected override bool Open(Vector3 eye) => true;
        public override string Prompt(Player p) => Mine ? "" : $"Press E to play {Title.ToLowerInvariant()}";
        public override void Use(Player p) => HubGame.Now.Sit(this);

        /// <summary>The game starts.</summary>
        public void Begin()
        {
            Guests();
            StartCoroutine(Forever());
        }

        IEnumerator Forever()
        {
            yield return new WaitForSeconds(UnityEngine.Random.Range(0.5f, 2f));
            while (true)
                yield return Round();
        }

        protected virtual void OnDestroy()
        {
            if (Mine == this)
                Mine = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget() => Mine = null;

        public void Sit(Player p, Transform canvas)
        {
            Mine = this;
            you = p;
            fov = 0f;
            screen = new TableScreen(canvas, Title.ToUpperInvariant(), Rules, () => HubGame.Now.GetUp());
            Sfx.Play("rustle", -14f);
            Sat();
            ShowMoney();
        }

        public void GetUp()
        {
            Up();
            Mine = null;
            screen.Close();
            screen = null;
            Me.Save();
        }

        Vector3 eye, to;
        float fov;
        /// <summary>How fast your eyes go where the table wants them.</summary>
        protected const float Follows = 5f;

        /// <summary>For your eyes, after everything else has moved. They go over to wherever the table wants them.</summary>
        public void Look(Camera cam, float dt, bool mouse)
        {
            var want = View;
            if (fov == 0f)
                (eye, to, fov) = (transform.InverseTransformPoint(cam.transform.position), transform.InverseTransformPoint(cam.transform.position + cam.transform.forward), cam.fieldOfView);
            var k = Calc.Toward(Follows, dt);
            (eye, to, fov) = (Vector3.Lerp(eye, want.eye, k), Vector3.Lerp(to, want.to, k), Mathf.Lerp(fov, want.fov, k));
            var at = transform.TransformPoint(eye);
            cam.transform.SetPositionAndRotation(at, Quaternion.LookRotation(transform.TransformPoint(to) - at));
            cam.fieldOfView = fov;
            Seen(cam, mouse);
            screen.Hung();
        }

        /// <summary>Your eyes are where they are: hang words over the table, and see what the mouse points at (when it may).</summary>
        protected virtual void Seen(Camera cam, bool mouse) { }

        /// <summary>Words over a place on the table.</summary>
        protected void Hang(Camera cam, Vector3 at, string words, Color? color = null) => screen.Hang(cam, transform.TransformPoint(at), words, color);

        // ================================================================= your money
        // Profile.atTable is what's on the table and still yours to take back: bets before the cards, or your chips at poker. If the
        // game stops now, it goes back to your cash the next time. What's in play isn't in it, so closing the game doesn't save a bad hand

        /// <summary>From your cash to the table, or back when it's less than nothing.</summary>
        protected bool Move(int money)
        {
            if (money > Me.cash)
                return false;
            Me.cash -= money;
            Me.atTable += money;
            Me.Save();
            ShowMoney();
            return true;
        }

        /// <summary>What you win, or get back, from what was in play. If you're not here any more you hear about it.</summary>
        protected void Win(int money)
        {
            Me.cash += money;
            Me.Save();
            ShowMoney();
            if (!Here && money > 0)
                HubGame.Now.Tell($"Your last hand of {Title.ToLowerInvariant()} brought {Ui.Money(money)}");
        }

        protected abstract string Stake { get; }
        protected void ShowMoney() => screen?.Money(Me.cash, Stake);

        // ================================================================= cards and chips
        protected Vector3 On(float x, float z, float up = 0f) => new Vector3(x, Cloth + 0.0006f + up, z);
        protected void Sound(string name, Vector3 at, float decibels = -6f) => Sfx.PlayAt(name, transform.TransformPoint(at), decibels, UnityEngine.Random.Range(0.95f, 1.05f));
        protected void CardSound(Vector3 at) => Sound("card" + UnityEngine.Random.Range(1, 4), at);
        protected void ChipSound(Vector3 at) => Sound("chip" + UnityEngine.Random.Range(1, 4), at, -8f);

        static readonly Quaternion faceDown = Quaternion.Euler(0, 0, 180);

        protected static Quaternion Lying(float yaw, bool up) => Quaternion.Euler(0, yaw, 0) * (up ? Quaternion.identity : faceDown);

        /// <summary>A card comes out of the shoe or the dealer's hand.</summary>
        protected Glide Deal(Card card, Vector3 from, Vector3 to, float yaw, bool up, float seconds = 0.38f)
        {
            var go = new GameObject("Card", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            go.transform.localPosition = from;
            go.transform.localRotation = Lying(yaw + 40f, false);
            go.GetComponent<MeshFilter>().sharedMesh = Felt.Card(card.Index);
            go.GetComponent<MeshRenderer>().sharedMaterial = Felt.CardLook;
            var g = go.AddComponent<Glide>();
            g.Go(to, Lying(yaw, up), seconds, up ? 0.05f : 0.015f);
            CardSound(to);
            return g;
        }

        protected void TurnOver(Glide card, float yaw)
        {
            card.Go(card.transform.localPosition, Lying(yaw, true), 0.35f, 0.05f);
            Sound("card_flip", card.transform.localPosition);
        }

        /// <summary>Everything goes to the pile of used cards.</summary>
        protected void Sweep(List<Glide> cards, Vector3 to)
        {
            foreach (var c in cards)
                if (c)
                    c.Go(to, Lying(70f, false), 0.5f, 0.02f, true);
            if (cards.Count > 0)
                CardSound(to);
            cards.Clear();
        }

        /// <summary>Chips slide from one place to another and stay there, or are gone when they arrive.</summary>
        protected ChipPile Push(int money, Vector3 from, Vector3 to, bool leaves, float seconds = 0.45f)
        {
            var p = ChipPile.Make(transform, from, 0f);
            p.Set(money);
            p.Glide.Go(to, Quaternion.identity, seconds, 0f, leaves);
            ChipSound(to);
            return p;
        }

        protected static WaitForSeconds Wait(float seconds) => new WaitForSeconds(seconds);

        protected static void Clear(ChipPile pile)
        {
            if (pile)
                Destroy(pile.gameObject);
        }
    }
}
