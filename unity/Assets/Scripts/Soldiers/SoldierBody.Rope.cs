using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// Holding on to the helicopter's rope: the gun goes over the shoulder onto the back, two bare hands close around the rope one above the
    /// other, and then they hang from it with bent arms and the rope between their legs. At the top they let go, duck in through the door
    /// and sit down on the bench, hands on their thighs.
    /// </summary>
    public partial class SoldierBody
    {
        public Helicopter.Rider rope;               // set: they're on it. The rope is in front of them, see Helicopter.GripHigh and GripAhead

        const float HandsApart = 0.13f;             // from the middle of the grip to each hand
        // the gun on the back: where its grip is on the soldier standing straight, and which way the barrel points
        static readonly Vector3 onBack = new Vector3(0.02f, 1.20f, -0.215f), overShoulder = new Vector3(-0.27f, 1.56f, 0.02f), onHip = new Vector3(-0.19f, 0.98f, -0.03f);

        void PoseOnRope()
        {
            var t = rope.t;
            var hangs = Calc.Smooth(Helicopter.Lift - 0.12f, Helicopter.Lift + 0.35f, t);
            var grip = Calc.Smooth(0.30f, 0.62f, t);                // the right hand, on top; the left one is a bit later
            var jerk = Mathf.Exp(-Mathf.Max(0f, t - Helicopter.Lift) * 2.2f) * hangs;
            var sway = Mathf.Sin(t * 2.1f) * hangs;
            var breath = Mathf.Sin(time * 1.6f);
            var sits = Calc.Smooth(0f, 0.55f, rope.inside);         // 0..1: from hanging to sitting on the bench
            var ducks = Mathf.Sin(rope.inside * Mathf.PI);          // under the top of the door

            // hips: standing in front of the rope, then hanging, a little behind it
            var pelvis = X(-0.16f * hangs + 0.03f * sway) * Z(0.03f * sway);
            var hip = Vector3.Lerp(new Vector3(0, leg * 0.985f + AnkleHeight, 0.01f), new Vector3(0.012f * sway, leg * 0.985f + AnkleHeight - 0.045f - 0.03f * jerk, 0.045f), hangs);
            chest = X(Mathf.Lerp(0.04f, -0.02f, hangs) + 0.008f * breath) * Y(-0.10f * grip);
            if (sits > 0f)
            {
                pelvis = Quaternion.Slerp(pelvis, X(-0.12f), sits);
                hip = Vector3.Lerp(hip, new Vector3(0, Helicopter.SeatHigh + HipOver, -0.02f), sits);
                chest = Quaternion.Slerp(chest, X(0.06f + 0.5f * ducks + 0.008f * breath), sits);
            }
            var at = hip - pelvis * (HipMiddle - Rest("root"));
            Put("root", pelvis, at);
            for (var s = 0; s < 2; s++)
                Put(pelvisSide[s], pelvis, at + pelvis * From("root", pelvisSide[s]));
            var before = "root";
            var turned = pelvis;
            for (var i = 0; i < spine.Length; i++)
            {
                at += turned * From(before, spine[i]);
                before = spine[i];
                turned = Quaternion.Slerp(pelvis, chest, 0.2f * (i + 1));
                Put(before, turned, at);
            }
            chestAt = at;

            // up to the helicopter
            var head = X(-0.30f * Calc.Smooth(0.5f, 1.2f, t) + 0.03f * breath) * Y(0.12f * Mathf.Sin(t * 0.9f) * hangs);
            if (sits > 0f)
                head = Quaternion.Slerp(head, Y(0.05f * Mathf.Sin(time * 0.47f)) * X(0.04f + 0.25f * ducks), sits);
            var neck = OnChest(Rest("neck01"));
            var bend = Quaternion.Slerp(chest, head, 0.5f);
            for (var i = 0; i < 3; i++)
            {
                Put(neckBones[i], bend, neck);
                neck += bend * From(neckBones[i], neckBones[i + 1]);
            }
            Put("head", head, neck);

            // hands
            for (var s = 0; s < 2; s++)
            {
                var o = Out(s);
                var on = new Vector3(0, Helicopter.GripHigh - o * HandsApart, Helicopter.GripAhead);
                var k = s == 1 ? grip : Calc.Smooth(0.42f, 0.78f, t);
                var hand = Around(s, on, Vector3.up);
                if (k < 1f)
                {
                    var from = Swing(s, new Vector3(1, 0, 0), 0f);
                    if (s == 1)                         // it was holding the gun over the shoulder
                        from = Place.Between(new Place(OnChest(new Vector3(-0.30f, 1.50f, 0.10f)), from.turn), from, Calc.Smooth(0.25f, 0.6f, t));
                    // on the way there it's open, and comes from below and outside
                    var way = Place.Between(from, hand.wrist, k);
                    way.at += new Vector3(o * 0.07f, 0, 0) * Mathf.Sin(k * Mathf.PI);
                    hand = new Hand(way, Grips.Open(hand.fingers, 1f - Calc.Smooth(0.75f, 1f, k)));
                }
                if (sits > 0f)                          // they let go, and the hand comes to lie on the thigh
                    hand = new Hand(Place.Between(hand.wrist, Flat(s, new Vector3(0.15f * o, Helicopter.SeatHigh + 0.20f, 0.26f)), sits), sits < 1f ? Grips.Open(hand.fingers, sits) : straight);
                Reach(s, hand, new Vector3(0.75f * o, -1f, Mathf.Lerp(-0.15f, -0.35f, sits)));
            }

            // legs: the rope runs between them, and the boots close on it
            for (var s = 0; s < 2; s++)
            {
                var o = Out(s);
                var stands = new Vector3(o * 0.13f, AnkleHeight, 0.02f + 0.07f * o);
                var kick = 0.06f * jerk * Mathf.Sin(t * 9f + s * 2f);
                var hung = new Vector3(o * 0.062f + 0.02f * sway, 0.24f + 0.02f * o + kick, Helicopter.GripAhead - 0.075f + 0.055f * o);
                var bench = new Vector3(0.13f * o, AnkleHeight, s == 0 ? 0.38f : 0.30f);
                Leg(s, pelvis, hip, new FootPose { at = Vector3.Lerp(Vector3.Lerp(stands, hung, hangs), bench, sits), heel = Mathf.Lerp(0f, 30f, hangs) * (1f - sits), yaw = o * Mathf.Lerp(Mathf.Lerp(0.15f, 0.05f, hangs), 0.2f, sits) });
            }
            foreach (var x in things)
                x.Value.gameObject.SetActive(false);
            stim?.Show(-1f, Place.Zero);
            strip?.Hide();
            if (gun != null)
                gun.Hold(GunOnBack(Mathf.Clamp01(t / Helicopter.Sling)) * new Place(-gun.offset, Quaternion.identity));
        }

        /// <summary>From in front of the chest, over the right shoulder, onto the back. Pistols go to the hip.</summary>
        Place GunOnBack(float k)
        {
            var hold = gun.palm;
            var held = new Place(OnChest(new Vector3(-0.14f, 1.22f, 0.30f)), chest * Pointing(new Vector2(30f, -20f), 0f));
            if (stock == null)
            {
                var hip = new Place(OnChest(onHip), chest * Pointing(new Vector2(0f, -86f), 0f));
                var there = Place.Between(held, hip, Calc.Ease(k));
                return new Place(there.at - there.turn * hold, there.turn);
            }
            // flat against the back, the barrel up over the right shoulder
            var z = -new Vector3(-0.42f, 0.91f, 0f).normalized;
            var x = new Vector3(0, 0, -1f);
            var back = new Place(OnChest(onBack), chest * Calc.FromAxes(x, Vector3.Cross(z, x), z));
            var over = new Place(OnChest(overShoulder), chest * Pointing(new Vector2(-10f, 80f), 0f));
            var a = Place.Between(held, over, Calc.Ease(Mathf.Min(k * 2f, 1f)));
            var p = Place.Between(a, back, Calc.Ease(Mathf.Max(k * 2f - 1f, 0f)));
            return new Place(p.at - p.turn * hold, p.turn);
        }
    }
}
