using System;
using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// A car with a price: walk up to it, press E, and E again to pay with the money you have at home. It then stands in the garage at
    /// your hideout. CarForSale.Put(stand, CarKind.All[0]) puts one on anything, such as a stand in a showroom; it stays there after you
    /// bought it. You can have one of each kind.
    /// </summary>
    public class CarForSale : Usable
    {
        const float SureFor = 4f;                       // seconds to press E again

        public Car car;
        /// <summary>You just bought it. The garage uses this to hand you the very car you were looking at.</summary>
        public Action<CarForSale> Sold;
        float sure = -99f;

        /// <summary>Puts a car on a stand, in the middle of it and facing where it faces. It can't be entered.</summary>
        public static CarForSale Put(Transform stand, CarKind kind, Color? paint = null) => On(Car.Make(kind, Vector3.zero, 0f, stand, false, paint));

        public static CarForSale On(Car car)
        {
            var sale = car.gameObject.AddComponent<CarForSale>();
            sale.car = car;
            return sale;
        }

        Vector3 Closest
        {
            get
            {
                // anywhere around it will do: the point of the car nearest to you
                var at = transform.InverseTransformPoint(Player.Here ? Player.Here.view.transform.position : transform.position);
                var half = car.kind.size / 2f;
                return transform.TransformPoint(new Vector3(Mathf.Clamp(at.x, -half.x, half.x), car.kind.belt, Mathf.Clamp(at.z, -half.z, half.z)));
            }
        }

        protected override Vector3 Spot => Closest;
        public override bool HasDot => false;

        public override string Prompt(Player p)
        {
            var (k, me) = (car.kind, Profile.Me);
            if (me.Owns(k.id))
                return $"{k.name}: it's in your garage";
            if (me.cash < k.price)
                return $"{k.name}, {Ui.Money(k.price)}. You have {Ui.Money(me.cash)}";
            return Time.time - sure < SureFor ? $"Press E again to pay {Ui.Money(k.price)}" : $"Press E to buy the {k.name} for {Ui.Money(k.price)}";
        }

        public override void Use(Player p)
        {
            var me = Profile.Me;
            if (me.Owns(car.kind.id))
                return;
            if (me.cash >= car.kind.price && Time.time - sure >= SureFor)
            {
                sure = Time.time;
                Sfx.Play("ui_click", -8f);
                return;
            }
            sure = -99f;
            var why = me.BuyCar(car.kind.id);
            Sfx.Play(why == null ? "buy" : "deny", -5f);
            if (why == null)
                Sold?.Invoke(this);
        }
    }
}
