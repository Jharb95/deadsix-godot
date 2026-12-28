using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// At a table or a bar: sitting up on a chair or a stool, feet on the floor or on the ring of the stool, hands lying on the edge in front of
    /// them. Now and then a hand reaches out, for a card or a chip.
    /// </summary>
    public partial class SoldierBody
    {
        /// <summary>What they sit on and at. In metres, from the middle of the seat, which is where the soldier stands.</summary>
        public class Chair
        {
            public float seat;                      // how high the seat is
            public float edge, away;                // the edge their hands lie on: how high, and how far in front of them
            public float feet;                      // what their feet stand on: 0 is the floor
            public float reach;                     // 0..1: the right hand goes out to the middle of the table
            public Vector2 look;                    // radians: to the left, and down
        }

        public Chair chair;                         // set: they sit on it

        const float HipOver = 0.095f, HandOver = 0.045f;    // the hips above the seat, a wrist above what the hand lies on

        void PoseAtTable()
        {
            var breath = Mathf.Sin(time * 1.5f);
            var hip = new Vector3(0, chair.seat + HipOver, -0.02f);
            var pelvis = X(-0.10f);
            var out_ = Calc.Ease(chair.reach);
            chest = Y(0.10f * out_ + 0.03f * Mathf.Sin(time * 0.31f)) * X(0.13f + 0.16f * out_ + 0.010f * breath);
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

            var head = Y(chair.look.x + 0.04f * Mathf.Sin(time * 0.47f)) * X(chair.look.y + 0.02f * Mathf.Sin(time * 0.9f));
            var neck = OnChest(Rest("neck01"));
            var bend = Quaternion.Slerp(chest, head, 0.5f);
            for (var i = 0; i < 3; i++)
            {
                Put(neckBones[i], bend, neck);
                neck += bend * From(neckBones[i], neckBones[i + 1]);
            }
            Put("head", head, neck);

            for (var s = 0; s < 2; s++)
            {
                var o = Out(s);
                var goes = s == 1 ? out_ : 0f;
                var hand = Flat(s, new Vector3(Mathf.Lerp(0.17f, 0.08f, goes) * o, chair.edge + HandOver + 0.05f * Mathf.Sin(goes * Mathf.PI), chair.away + 0.02f + 0.20f * goes));
                Reach(s, new Hand(hand, straight), new Vector3(0.75f * o, -1f, -0.35f));
                Leg(s, pelvis, hip, new FootPose { at = new Vector3(0.13f * o, AnkleHeight + chair.feet, chair.feet > 0f ? 0.27f : s == 0 ? 0.36f : 0.27f), heel = chair.feet > 0f ? 8f : 0f, yaw = o * 0.2f });
            }
            foreach (var t in things)
                t.Value.gameObject.SetActive(false);
            stim?.Show(-1f, Place.Zero);
        }

        /// <summary>A hand lying flat, its fingers ahead and a bit to the middle.</summary>
        Place Flat(int s, Vector3 at)
        {
            var o = Out(s);
            var side = s == 0 ? ".L" : ".R";
            var wrist = arms[s].arm.rests[4];
            var was = ArmIK.Frame((Rest("finger3-1" + side) - wrist.at).normalized, Rest("finger2-1" + side) - Rest("finger5-1" + side));
            var now = ArmIK.Frame(Y(-0.35f * o) * new Vector3(0, -0.12f, 1f), new Vector3(-o, 0, 0));
            return new Place(at, now * Quaternion.Inverse(was) * wrist.turn);
        }
    }
}
