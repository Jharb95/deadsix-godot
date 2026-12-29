using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DeadSix
{
    /// <summary>
    /// Your own body: the soldier others see, but yours. In a car you see it at the wheel, from behind and from the seat; at home also when you walk around
    /// and look down, with your gun held across your chest, or your pistol beside your thigh. When you look out of its eyes the head isn't drawn (tools/gore cuts the model in pieces anyway), but
    /// the shadow still has one.
    /// </summary>
    public class OwnBody : MonoBehaviour
    {
        const float Tall = 0.95f;                   // your eyes are at 1.62 m, a soldier's at 1.71
        const float NeckBehind = 0.10f;             // metres from your eyes back to the neck, so you never look into it
        const float FurtherBehind = 0.13f;          // and this much more when you look straight down
        const float SeesGunFrom = -48f;             // degrees: looking down this far, the gun is where it really does

        public static OwnBody Now { get; private set; }

        /// <summary>You also see it when you're not in a car.</summary>
        public bool onFoot;

        /// <summary>You hang on it, see Helicopter.</summary>
        public Helicopter.Rider rope;
        public const float Size = Tall;

        Player player;
        Self me;
        Transform neck;
        Vector3 shift;
        bool walking;
        readonly List<Renderer> whole = new List<Renderer>(), headless = new List<Renderer>();

        class Self : Soldier
        {
            protected override bool Person => false;            // others don't make room for it: they already do for you
        }

        public Soldier Me => me;

        public static OwnBody Of(Player player)
        {
            if (Now && Now.player == player)
                return Now;
            if (Now)
                Destroy(Now.gameObject);
            Now = new GameObject("Own body").AddComponent<OwnBody>();
            Now.player = player;
            Now.Build();
            return Now;
        }

        void Build()
        {
            var look = player.guns.Wears;
            me = Soldier.Make<Self>(0, "You", look, false, player.transform.position, player.move.yaw);
            me.silent = me.atEase = true;
            me.Scale = Tall;
            foreach (var r in me.Model.GetComponentsInChildren<Renderer>(true))
                whole.Add(r);
            var bones = SoldierLooks.Bones(me.Model);
            neck = bones["neck01"];
            foreach (var file in SoldierLooks.Get(look).Files)
                if (Limbs.Pieces(file))
                    foreach (var skin in SoldierLooks.Wear(me.Model.gameObject, Limbs.Pieces(file)))
                    {
                        if (!skin.name.StartsWith("part") || skin.name.StartsWith("part" + (int)Limb.Head))
                        {
                            Destroy(skin.gameObject);
                            continue;
                        }
                        ((SkinnedMeshRenderer)skin).updateWhenOffscreen = true;
                        skin.shadowCastingMode = ShadowCastingMode.Off;
                        headless.Add(skin);
                    }
            me.DrawOn(Layers.People);
            Eyes(false);
            LateUpdate();
        }

        void OnDestroy()
        {
            if (me)
                Destroy(me.gameObject);
            if (Now == this)
                Now = null;
        }

        /// <summary>Do you look out of its eyes?</summary>
        void Eyes(bool own)
        {
            own &= headless.Count > 0;
            foreach (var r in headless)
                r.enabled = own;
            foreach (var r in whole)
                r.shadowCastingMode = own ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
        }

        void LateUpdate()
        {
            if (!player || !me)
            {
                Destroy(gameObject);
                return;
            }
            var car = Car.Mine;
            var sits = car && car.Seated;
            var walks = onFoot && !car && !player.move.flying && !ThirdPerson.Showing;        // from behind you already see a whole soldier
            me.ride = sits ? car : null;
            me.passenger = sits && car.Passenger;
            var hangs = rope != null && player.move.hangs;
            me.rope = hangs ? rope : null;
            var s = SoldierState.Of(player);
            s.doing = sits ? Doing.Sit : s.doing & ~(Doing.Sit | Doing.Bandage);      // you already see your hands wrap the bandage
            if (player.guns.Current.loan)
                s.gun = "";
            if (walks)
            {
                s.pitch = 0f;           // you look down with your neck, not by bending your back over the gun
                s.doing &= ~Doing.Aim;
            }
            me.now = s;
            me.Hide(!player.alive || !sits && !walks && !hangs);
            Eyes(!sits || !car.SeenFromBehind);
            if (!walks || hangs)
            {
                walking = false;
                return;
            }
            // your eyes stay where they are, and the body goes under them: it leans and sways, and you'd look into the neck
            var turn = Quaternion.Euler(0, s.yaw, 0);
            var eye = player.view.transform.position;
            var from = me.transform.InverseTransformPoint(neck.position);
            var behind = NeckBehind + FurtherBehind * Calc.Smooth(35f, 80f, -player.move.pitch);
            var want = turn * (new Vector3(0, 0, -behind) - new Vector3(from.x, 0, from.z));
            shift = walking ? Vector3.Lerp(shift, want, Calc.Toward(12f, Time.deltaTime)) : want;
            walking = true;
            me.now.at = new Vector3(eye.x, player.transform.position.y, eye.z) + shift;
            me.transform.SetPositionAndRotation(me.now.at, turn);
            me.Lift(1f - Calc.Smooth(0f, -SeesGunFrom, -player.move.pitch), eye, player.move.pitch);
        }
    }
}
