using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// At ease, with nobody to shoot at: a long gun is held in both hands, slanted across the chest, stock at the right shoulder and barrel down to the
    /// left. A pistol is tucked into the waistband on the right hip, grip to the back, and both hands are free. Reference: how soldiers carry a rifle on
    /// patrol, and strong-side hip carry.
    /// </summary>
    public partial class SoldierBody
    {
        // on the soldier standing straight
        static readonly Vector3 easeAt = new Vector3(-0.150f, 1.385f, 0.225f);      // the end of the stock
        const float FromBody = 0.30f;               // the barrel end is further from the body, clear of the pouches: metres for each metre
        const float Steep = 46f, Lowest = 0.42f;    // degrees down; and how high above the ground a long barrel ends
        const float EaseRoll = -12f;
        static readonly Vector3 lifted = new Vector3(0.02f, 0.085f, 0.20f);
        const float LiftedSteep = 24f;
        static readonly Vector3 beltAt = new Vector3(-0.168f, 1.068f, -0.035f);     // the right palm would be here
        const float Cant = 12f;                     // degrees: the grip leans forward, the barrel goes down and back

        /// <summary>A long gun is held at ease.</summary>
        public bool atEase;
        /// <summary>0..1: held up into view. Only for yourself, or you'd have to look straight down to see your gun.</summary>
        public float lift;
        /// <summary>Your eyes, in the model's own space: a gun in view keeps its place under them, whatever the body does below.</summary>
        public Vector3 eyes;
        static readonly Vector3 eyesAt = new Vector3(0, 1.695f, 0.105f);      // where they are standing still; ahead of the neck

        GunModel tucked;
        Place hips;                     // how the pelvis is turned, and where it is

        /// <summary>It has a stock, so it takes both hands.</summary>
        public static bool LongGun(string id) => stocks.ContainsKey(id);

        /// <summary>The pistol in their waistband, or null.</summary>
        public void Tuck(GunModel g) => tucked = g;

        /// <summary>It moves with the hips, never with the chest or the view.</summary>
        void PoseTucked()
        {
            if (tucked == null)
                return;
            var a = Cant * Mathf.Deg2Rad;
            var z = new Vector3(0, Mathf.Cos(a), Mathf.Sin(a));               // guns point along -z
            var top = new Vector3(0, -Mathf.Sin(a), Mathf.Cos(a));
            var turn = hips.turn * Calc.FromAxes(Vector3.Cross(top, z), top, z);
            var palm = hips.at + hips.turn * (beltAt - Rest("root"));
            tucked.Hold(new Place(palm - turn * tucked.palm, turn) * new Place(-tucked.offset, Quaternion.identity));
        }

        /// <summary>Where the end of the stock is, and how the gun is turned.</summary>
        void HoldAtEase(out Vector3 where, out Quaternion turned)
        {
            var move = Calc.Ease(move01);
            // it swings a little behind every step
            var sway = Mathf.Sin(phase * Calc.Tau) * move * Mathf.Lerp(0.02f, 0.045f, vel.magnitude / 6f) + 0.006f * Mathf.Sin(time * 1.7f);
            var bounce = Mathf.Abs(Mathf.Cos(phase * Calc.Tau)) * move * 0.010f;
            var end = Axes.Flip(gun.root.transform.InverseTransformPoint(gun.muzzle.position)) - gun.offset;
            var length = stock.butt.z - end.z;
            var down = Mathf.Min(Steep * Mathf.Deg2Rad, Mathf.Asin(Mathf.Min((easeAt.y - Lowest) / length, 1f)));
            down = Mathf.Lerp(down, LiftedSteep * Mathf.Deg2Rad, lift);
            var way = new Vector3(Mathf.Cos(down), -Mathf.Sin(down), FromBody * (1f - lift)).normalized;
            var z = -way;
            var top = Vector3.ProjectOnPlane(Vector3.up, z).normalized;
            var turns = Quaternion.Slerp(chest, Quaternion.identity, lift);
            turned = turns * X(sway) * Z(sway * 0.8f) * Calc.FromAxes(Vector3.Cross(top, z), top, z) * Z(EaseRoll * (1f - lift) * Mathf.Deg2Rad);
            // guns with a long reach sit further back, past the shoulder, so the left hand gets there
            var reach = stock.butt.z - Grips.Get(gunId, "L").wrist.at.z;
            var p = easeAt + lifted * lift + Vector3.down * bounce;
            var under = eyes - eyesAt - new Vector3(0, 0, Rest("neck01").z);
            where = Vector3.Lerp(OnChest(p), p + under, lift) - turns * way * Mathf.Clamp(reach - 0.52f, 0f, 0.14f);
            // and the grip never gets out of the right hand's reach
            var hand = where + turned * (Grips.Get(gunId, "R").wrist.at - stock.butt) - OnChest(Rest(upperArm[1]));
            where -= hand.normalized * Mathf.Max(0f, hand.magnitude - arms[1].arm.Longest * 0.98f - ShoulderGive);
        }
    }
}
