using System.Collections.Generic;
using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// Your own arms in first person. One pair of arms holds whichever gun is out: the shoulders stay with the
    /// camera, the hands stay on the gun, and the elbows bend to suit. Also moves the gun's magazine, pump and bolt,
    /// since the hands work them.
    /// </summary>
    public class ArmRig
    {
        // where the shoulders and elbows are, seen from the eyes
        static readonly Vector3 shoulderR = new Vector3(0.20f, -0.25f, 0.10f);
        // Aiming a pistol: both hands on it, pushed out in front of the face, the arms coming up from the two bottom corners
        // (Call of Duty's view down a pistol's sights was the reference).
        static readonly Vector3 shoulderAim = new Vector3(0.19f, -0.27f, 0.08f), shoulderAimL = new Vector3(-0.19f, -0.27f, 0.08f);
        static readonly Vector3 shoulderL = new Vector3(-0.10f, -0.36f, -0.06f);
        static readonly Vector3 elbowR = new Vector3(0.55f, -1.0f, 0.15f);
        static readonly Vector3 elbowAim = new Vector3(0.45f, -1.0f, 0.15f), elbowAimL = new Vector3(-0.45f, -1.0f, 0.15f);
        static readonly Vector3 elbowL = new Vector3(-0.45f, -1.0f, 0.0f);

        // where the left hand goes for a full magazine, in the gun's space: down off the screen
        static readonly Vector3 pouch = new Vector3(-0.16f, -0.50f, 0.10f);
        // and for a shell, seen from the eyes, because the gun is tipped far over for those
        static readonly Vector3 belt = new Vector3(-0.17f, -0.42f, -0.30f);
        // with a pistol the left hand hangs here, off the screen, until it's needed (seen from the eyes)
        static readonly Vector3 leftRest = new Vector3(-0.24f, -0.46f, -0.22f);

        // a bare left hand wrapped over the hand on a pistol's grip, see ArmBones.curl and close (looked at with tools/soldier/bare_hands.py other=L)
        const float BareCurlOver = 2.0f, BareCloseOver = 0.01f;
        const float BoltKick = 0.034f;          // how far the bolt jumps back when you fire

        readonly ArmBones right, left;
        readonly ReloadPose pose = new ReloadPose();

        readonly GameObject model;

        /// <param name="space">the gun layer's space, see Axes</param>
        /// <param name="look">whose sleeves and gloves, see SoldierLooks</param>
        public ArmRig(Transform space, string look)
        {
            model = Object.Instantiate(Resources.Load<GameObject>("Characters/" + SoldierLooks.Get(look).arms), space, false);
            model.name = "Arms";
            Wardrobe.DressArms(model, look);            // the sleeves of what you wear
            Layers.Set(model, Layers.Gun);
            var bones = new Dictionary<string, Transform>();
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
                bones[t.name] = t;
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                skin.updateWhenOffscreen = true;        // the bones move the arms a long way from where the mesh was made
            right = new ArmBones(space, bones, "R");
            left = new ArmBones(space, bones, "L");
            if (SoldierLooks.Get(look).bare)        // the same hands as on the body, see SoldierBody
            {
                right.curl = SoldierBody.BareCurl; right.close = SoldierBody.BareClose;
                right.trigger = 1f;
                left.curl = SoldierBody.BareCurlFront; left.close = SoldierBody.BareCloseFront;
            }
        }

        public void Remove() => Object.Destroy(model);

        /// <summary>
        /// Pose both arms for this frame. held: where the gun's own object is; at: where its model is (both seen from the eyes).
        /// reload: how far along, otherwise -1. pumping: 0..1 after a shot, 1 = done. kick: 1 right after a shot,
        /// fading to 0. empty: the gun was shot dry. swing: how much you bob as you walk. givenUp: seconds into putting your hands up
        /// (see SurrenderMoves), walking: 0..1.
        /// </summary>
        public void Pose(GunModel gun, Place held, Place at, float reload, float pumping, float kick, bool empty, LeftHand busy, Vector3 swing, float givenUp = 0f, float walking = 0f)
        {
            var id = gun.stats.id;
            right.TriggerOn(id);
            if (right.curl != 1f)
                right.curl = gun.stats.OneHanded ? Mathf.Lerp(SoldierBody.BareCurlPistol, SoldierBody.BareCurl, right.Big) : SoldierBody.BareCurl;
            // a pistol is carried in one hand; the other comes up under it as it is brought up to the eye
            var aimed = gun.stats.OneHanded ? 1f - Calc.Smooth(0f, GunModel.HipPistol.x, Mathf.Abs(held.at.x)) : 0f;
            var twoHands = gun.stats.OneHanded && Grips.Has(id, "L") ? Calc.Smooth(0.25f, 0.9f, aimed) : 0f;
            if (left.curl != 1f)            // on a pistol the other hand closes around the hand that holds it
            {
                left.curl = gun.stats.OneHanded ? BareCurlOver : SoldierBody.BareCurlFront;
                left.close = gun.stats.OneHanded ? BareCloseOver : SoldierBody.BareCloseFront;
            }
            var leftHand = !gun.stats.OneHanded ? Grips.Get(id, "L")
                : twoHands > 0f ? Grips.Blend(Resting(id, at), Grips.Get(id, "L"), twoHands) : Resting(id, at);
            var rightHand = Grips.Get(id, "R");
            if (reload >= 0f)
            {
                ReloadMoves.At(pose, id, leftHand, gun.magWay, reload, empty, gun.stats.LoadsShells ? at.Inverse() * belt : pouch);
                leftHand = pose.left;
                rightHand = pose.right;
                var pumpBack = pose.pump * ShellReload.Pump;
                gun.MoveParts(pose.mag, pose.magSeen, !empty || reload >= ReloadMoves.Drop, gun.hasPump ? pumpBack * 0.8f : pose.bolt, pumpBack, pose);
            }
            else if (gun.hasPump)               // the hand racks it
            {
                var back = Calc.Bump(pumping, 0.12f, 0.62f) * ShellReload.Pump;
                leftHand = leftHand.Moved(new Vector3(0, 0, back));
                gun.MoveParts(Vector3.zero, true, true, back * 0.8f, back, null);
            }
            else
            {
                var locked = empty ? ReloadMoves.LockedBack(id) : 0f;
                gun.MoveParts(Vector3.zero, true, !empty, locked > 0f ? locked : BoltKick * kick, 0f, null);
            }

            var shoulder = shoulderR;
            var elbow = elbowR;
            Vector3 fromL = shoulderL, toL = elbowL;
            if (gun.stats.OneHanded)
            {
                shoulder = Vector3.Lerp(shoulder, shoulderAim, aimed);
                elbow = Vector3.Lerp(elbow, elbowAim, aimed);
                fromL = Vector3.Lerp(fromL, shoulderAimL, twoHands);
                toL = Vector3.Lerp(toL, elbowAimL, twoHands);
            }
            if (busy.Wrapping)
            {
                busy.PoseWrap(left, right, shoulderL, elbowL, new Hand(at * leftHand.wrist, leftHand.fingers), new Hand(at * rightHand.wrist, rightHand.fingers), shoulder, elbow, swing);
                return;
            }
            var onRight = new Hand(at * rightHand.wrist, rightHand.fingers);
            var onLeft = busy.Hold(new Hand(at * leftHand.wrist, leftHand.fingers));
            if (givenUp > 0f)
            {
                var pistol = gun.stats.OneHanded;
                onRight = SurrenderMoves.Own(givenUp, 1, pistol, right, onRight, Time.time, walking, swing, ref shoulder, ref elbow);
                onLeft = SurrenderMoves.Own(givenUp, 0, pistol, left, onLeft, Time.time, walking, swing, ref fromL, ref toL);
            }
            right.Reach(shoulder, onRight, elbow);
            left.Reach(fromL, onLeft, toL);
        }

        /// <summary>The left hand when it isn't holding anything: loose, and off the screen. In the gun's space.</summary>
        static Hand Resting(string id, Place gun)
        {
            var mag = Grips.Get(id, "L_mag");
            return new Hand(gun.Inverse() * new Place(leftRest, mag.wrist.turn), Grips.Open(mag.fingers, 0.45f));
        }
    }
}
