using System.Collections.Generic;
using UnityEngine;

namespace DeadSix
{
    /// <summary>Everything about one arm that never changes, looked up once.</summary>
    public class Arm
    {
        public static readonly string[] Bones = { "upperarm01", "upperarm02", "lowerarm01", "lowerarm02", "wrist" };

        public Place[] rests = new Place[5];                                // where each bone is when the arm isn't posed
        public Quaternion[] fingerRests = new Quaternion[Grips.Joints];     // each joint, seen from the bone it hangs on
        public float upper, fore;
        public Quaternion upperFrame, foreFrame;

        public Place[] pose = new Place[5];                                 // and where ArmIK.Solve has put them

        public float Longest => (upper + fore) * 0.985f;                    // a little short of dead straight

        /// <summary>Call after filling in the rests.</summary>
        public void Measure()
        {
            var up = rests[2].at - rests[0].at;
            var down = rests[4].at - rests[2].at;
            upper = up.magnitude;
            fore = down.magnitude;
            var hinge = Vector3.Cross(up, down);
            upperFrame = ArmIK.Frame(up, hinge);
            foreFrame = ArmIK.Frame(down, hinge);
        }
    }

    /// <summary>
    /// Bends an arm so the hand lands exactly where a gun wants it. The shoulders of your own arms are never seen, so those
    /// may move; a soldier's shoulders stay where they are.
    /// </summary>
    public static class ArmIK
    {
        // How far the hand may bend away from its forearm. A real wrist looks broken past about 40 degrees.
        const float WristMost = 38f * Mathf.Deg2Rad;

        public static Quaternion Frame(Vector3 along, Vector3 hinge)
        {
            var y = along.normalized;
            var x = (hinge - y * Vector3.Dot(hinge, y)).normalized;
            return Calc.FromAxes(x, y, Vector3.Cross(x, y));
        }

        /// <summary>
        /// Put the wrist at `wrist`. The elbow points towards `pole`. The shoulder comes along when the target is out of
        /// reach, and the elbow swings in behind the hand so the wrist never bends too sharply. Neither with `fixedShoulder`.
        /// </summary>
        public static void Solve(Arm arm, Vector3 shoulder, Place wrist, Vector3 pole, bool fixedShoulder = false)
        {
            var rests = arm.rests;
            float a = arm.upper, b = arm.fore;
            var to = wrist.at - shoulder;
            var most = arm.Longest;
            if (to.magnitude > most && !fixedShoulder)
            {
                shoulder = wrist.at - to.normalized * most;
                to = wrist.at - shoulder;
            }
            var d = Mathf.Clamp(to.magnitude, Mathf.Abs(a - b) + 0.01f, most);
            var u = to.normalized;
            var side = (pole - u * Vector3.Dot(pole, u)).normalized;
            var ca = Mathf.Clamp((a * a + d * d - b * b) / (2f * a * d), -1f, 1f);
            var elbow = shoulder + (u * ca + side * Mathf.Sqrt(1f - ca * ca)) * a;
            var end = shoulder + u * d;
            var up = elbow - shoulder;
            var fore = end - elbow;
            var handTurn = wrist.turn * Quaternion.Inverse(rests[4].turn);
            var hand = (handTurn * (rests[4].at - rests[2].at)).normalized;
            var axis = Vector3.Cross(hand, fore.normalized);
            var angle = Mathf.Atan2(axis.magnitude, Vector3.Dot(hand, fore.normalized));
            if (angle > WristMost && !fixedShoulder)
            {
                fore = Calc.About(axis.normalized, WristMost) * hand * fore.magnitude;
                elbow = end - fore;
                shoulder = elbow - up;
            }
            var hinge = Vector3.Cross(up, fore);
            var turnUp = Frame(up, hinge) * Quaternion.Inverse(arm.upperFrame);
            var turnFore = Frame(fore, hinge) * Quaternion.Inverse(arm.foreFrame);
            // the forearm twists gradually towards the hand, like a real one, instead of all at the wrist
            var twisted = Calc.Arc(hand, fore.normalized) * handTurn;
            var midUp = (rests[1].at - rests[0].at).magnitude / a;
            var midFore = (rests[3].at - rests[2].at).magnitude / b;
            arm.pose[0] = new Place(shoulder, turnUp * rests[0].turn);
            arm.pose[1] = new Place(shoulder + up * midUp, turnUp * rests[1].turn);
            arm.pose[2] = new Place(elbow, Quaternion.Slerp(turnFore, twisted, 0.2f) * rests[2].turn);
            arm.pose[3] = new Place(elbow + fore * midFore, Quaternion.Slerp(turnFore, twisted, 0.65f) * rests[3].turn);
            arm.pose[4] = new Place(end, wrist.turn);
        }
    }

    /// <summary>An arm of a real model: reads its bones once, and puts them where ArmIK says.</summary>
    public class ArmBones
    {
        public readonly Arm arm = new Arm();
        readonly Transform space;                       // everything is worked out in this space, see Axes
        readonly Transform[] bones = new Transform[5];
        readonly Transform[] fingers = new Transform[Grips.Joints];
        /// <summary>As the hand was made: from the wrist to the middle finger's knuckle, and from the little finger's knuckle to the first finger's.</summary>
        public readonly Vector3 fingersTo, knuckles;
        /// <summary>Bare fingers are thinner than gloved ones: all but the thumb and the trigger finger close this much further around what they hold. 1: as the grips were made.</summary>
        public float curl = 1f;
        /// <summary>And their palm is this much closer to it, in metres: there's no glove in between.</summary>
        public float close;
        readonly Vector3[] bendAbout = new Vector3[Grips.Joints];      // the line across the knuckles, as each finger joint sees it
        const float SmallHand = 0.091f;                 // metres, as MadeFor
        const float SmallThumbDown = 0.32f;
        /// <summary>0 for the smallest hand there is, 1 for one as big as the grips were made for.</summary>
        public float Big => Mathf.InverseLerp(SmallHand, MadeFor, fingersTo.magnitude);
        const float MostBent = 105f;                    // degrees: no joint is curled further than this
        /// <summary>
        /// 1: the first finger is on the trigger, inside the guard, and the thumb is wrapped around the grip below it. The grips
        /// themselves keep that finger straight along the frame and the thumb up beside it.
        /// </summary>
        public float trigger;
        // degrees for each joint: about the line across the knuckles, about the line out of the palm, about the line along the hand
        static readonly Vector3[] IndexIn = { new Vector3(16, 0, 0), new Vector3(0, 0, 0), new Vector3(0, 0, 0) };
        // and then each joint of that finger about the line up the knuckles, towards the palm: it starts out along the frame, hooks
        // in front of the trigger and comes back towards the wrist, instead of pointing out of the other side of the guard
        static readonly float[] IndexHook = { -15f, 60f, 40f };
        static readonly Vector3[] ThumbDown = { new Vector3(-15, 38, 0), new Vector3(0, 0, 0), new Vector3(0, 0, 0) };
        readonly Vector3[] outOfPalm = new Vector3[Grips.Joints], alongHand = new Vector3[Grips.Joints];
        readonly Vector3 palmWay;                       // out of the palm, as the hand was made
        const float MadeFor = 0.1154f;                  // the grips were fitted to a hand this long, from the wrist to the middle knuckle

        public ArmBones(Transform space, Dictionary<string, Transform> all, string side)
        {
            this.space = space;
            for (var i = 0; i < 5; i++)
            {
                bones[i] = all[Arm.Bones[i] + "." + side];
                arm.rests[i] = Axes.Read(bones[i], space);
            }
            for (var i = 0; i < Grips.Joints; i++)
            {
                fingers[i] = all[$"finger{i / 3 + 1}-{i % 3 + 1}.{side}"];
                arm.fingerRests[i] = Axes.Flip(fingers[i].localRotation);
            }
            arm.Measure();
            fingersTo = Axes.Read(fingers[6], space).at - arm.rests[4].at;
            knuckles = Axes.Read(fingers[3], space).at - Axes.Read(fingers[12], space).at;
            palmWay = Vector3.Cross(fingersTo, knuckles).normalized * (side == "L" ? 1f : -1f);
            for (var i = 0; i < Grips.Joints; i++)
            {
                var seen = Quaternion.Inverse(Axes.Read(fingers[i], space).turn);
                bendAbout[i] = seen * knuckles.normalized;
                outOfPalm[i] = seen * palmWay;
                alongHand[i] = seen * fingersTo.normalized;
            }
        }

        public void Reach(Vector3 shoulder, Hand hand, Vector3 elbow, bool fixedShoulder = false)
        {
            // a smaller hand holds the same thing: its knuckles go where the bigger hand's would be, so the wrist comes closer
            var turned = hand.wrist.turn * Quaternion.Inverse(arm.rests[4].turn);
            hand.wrist = hand.wrist.Moved(turned * (fingersTo * (MadeFor / fingersTo.magnitude - 1f) + palmWay * close));
            ArmIK.Solve(arm, shoulder, hand.wrist, elbow, fixedShoulder);
            for (var i = 0; i < 5; i++)
                bones[i].SetPositionAndRotation(space.TransformPoint(Axes.Flip(arm.pose[i].at)), space.rotation * Axes.Flip(arm.pose[i].turn));
            for (var i = 0; i < Grips.Joints; i++)
            {
                var joint = curl == 1f || i < 6 ? hand.fingers[i] : Curled(hand.fingers[i], bendAbout[i]);
                if (trigger > 0f && i < 6)
                {
                    var by = (i < 3 ? ThumbDown[i] : IndexIn[i - 3]) * trigger;
                    if (i == 0)         // a small hand's thumb is already against the grip: brought in as far as a big one's, it's inside it
                    {
                        by.x *= Big;
                        by.y *= Mathf.Lerp(SmallThumbDown, 1f, Big);     // and brought down as far, it lies across the next finger
                    }
                    joint = joint * Quaternion.AngleAxis(by.x, bendAbout[i]) * Quaternion.AngleAxis(by.y, outOfPalm[i]) * Quaternion.AngleAxis(by.z, alongHand[i]);
                }
                fingers[i].localRotation = Axes.Flip(arm.fingerRests[i] * joint);
            }
            if (trigger > 0f)
            {
                var up = (fingers[3].position - fingers[12].position).normalized;
                // which way round is towards the palm: the way the next finger is curled
                var palm = Vector3.Dot(Vector3.Cross(up, fingers[4].position - fingers[3].position), fingers[8].position - fingers[6].position) > 0f ? 1f : -1f;
                for (var i = 0; i < 3; i++)
                    fingers[3 + i].rotation = Quaternion.AngleAxis(palm * IndexHook[i] * trigger, up) * fingers[3 + i].rotation;
            }
        }

        /// <summary>
        /// A finger joint bent further: only about the line across the knuckles. Turned further as a whole it would also
        /// spread further sideways, and the fingers end up crossing each other.
        /// </summary>
        Quaternion Curled(Quaternion joint, Vector3 about)
        {
            var bent = 2f * Mathf.Atan2(Vector3.Dot(new Vector3(joint.x, joint.y, joint.z), about), joint.w) * Mathf.Rad2Deg;
            bent = Mathf.DeltaAngle(0f, bent);
            var more = Mathf.Clamp(bent * curl, -MostBent, MostBent) - bent;
            return Mathf.Abs(bent) > MostBent ? joint : joint * Quaternion.AngleAxis(more, about);
        }
    }
}
