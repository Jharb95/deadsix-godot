using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// Behind the wheel of a car: leaning back in the seat, feet at the pedals, hands on the wheel. The hands hold on to the rim and go
    /// round with it, whatever turns it. When a hand gets too far around, it lets go and takes hold again on the other side, one hand at a time,
    /// as drivers do. References: the driver in GTA 5 and Forza Horizon 5.
    /// </summary>
    public partial class SoldierBody
    {
        /// <summary>The car around them, in the axes of the model files, see Axes. Car.Seat fills it in.</summary>
        public class Seat
        {
            public Vector3 hip;                     // the middle of the cushion
            public Place wheel;                     // the middle of the steering wheel; z is the way the column goes
            public float turned, rim;               // radians, to the left; the radius
            public bool own;                        // you look out of their eyes
            public Vector3 pedals;                  // on the floor in front of the seat, below the edge of the dashboard
        }

        public Seat seat;                           // set: they sit in it

        class Grip
        {
            public float at;                        // where on the rim, in radians to the left of the top
            public float from, step = 1f;           // on its way to another place, 0..1
        }

        readonly Grip[] grips = { new Grip(), new Grip() };
        const float Holds = 68f * Mathf.Deg2Rad;            // the hands belong here, left and right of the top
        const float MostAround = 78f * Mathf.Deg2Rad;       // this far from there it lets go
        const float TakesAt = 42f * Mathf.Deg2Rad;          // and takes hold again this far on the other side
        const float Slides = 100f * Mathf.Deg2Rad;          // the other hand is still busy: the rim slides through this one
        const float RegripTime = 0.22f, Lets = 0.045f;      // seconds, and how far the hand comes off the rim
        const float BackAfter = 0.35f;                      // the wheel is straight this long: the hands go back to where they belong
        const float Low = 0.015f, Ahead = 0.075f;           // of the hips, from the middle of the cushion
        const float Back = -0.17f, BackOwn = -0.36f;        // radians the chest leans; and when you look out of their eyes, so your vest doesn't hide the wheel
        const float GiveOwn = 0.17f;                        // then nobody sees the shoulders, and they come forward this much
        float wheelWas, straightFor;
        bool seated;

        void Steer(float dt)
        {
            if (!seated)
            {
                wheelWas = seat.turned;
                for (var s = 0; s < 2; s++)
                    (grips[s].at, grips[s].step) = (0f, 1f);
                seated = true;
            }
            // only how far it turned since the last frame: it goes around more than once
            var by = Calc.Wrap(seat.turned - wheelWas);
            wheelWas = seat.turned;
            straightFor = Mathf.Abs(by) < 0.004f && Mathf.Abs(Calc.Wrap(seat.turned)) < 0.12f ? straightFor + dt : 0f;
            for (var s = 0; s < 2; s++)
            {
                var g = grips[s];
                var other = grips[1 - s];
                if (g.step < 1f)
                {
                    g.step = Mathf.Min(1f, g.step + dt / RegripTime);
                    if (g.step < 1f)
                        continue;
                }
                else
                    g.at += by;
                var far = Mathf.Abs(g.at);
                if (other.step >= 1f && far > MostAround && far >= Mathf.Abs(other.at) - 0.01f)
                    (g.from, g.at, g.step) = (g.at, -Mathf.Sign(g.at) * TakesAt, 0f);
                else if (other.step >= 1f && straightFor > BackAfter && far > 0.2f)
                    (g.from, g.at, g.step) = (g.at, 0f, 0f);
                g.at = Mathf.Clamp(g.at, -Slides, Slides);
            }
        }

        /// <summary>How far each hand is from where it belongs on the rim, and whether it has hold of it. For the test.</summary>
        public (float at, bool holds) OnWheel(int s) => (grips[s].at, grips[s].step >= 1f);

        void PoseSeated()
        {
            var breath = Mathf.Sin(time * 1.6f);
            var hip = seat.hip + new Vector3(0, Low, Ahead);
            var pelvis = X(-0.42f);
            chest = X((seat.own ? BackOwn : Back) + 0.008f * breath);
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

            // eyes on the road
            var head = Y(0.05f * Mathf.Sin(time * 0.47f)) * X(0.02f * Mathf.Sin(time * 0.9f));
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
                var hand = OnRim(s);
                Reach(s, hand, new Vector3(0.55f * Out(s), -1f, -0.1f));
                // the right foot on the gas, the left one on its rest beside the pedals
                var foot = seat.pedals + new Vector3(s == 0 ? 0.17f : -0.115f, 0.105f, s == 0 ? 0.04f : 0.05f);
                Leg(s, pelvis, hip, new FootPose { at = foot, heel = -34f, yaw = Out(s) * 0.12f });
            }
            foreach (var t in things)
                t.Value.gameObject.SetActive(false);
            stim?.Show(-1f, Place.Zero);
        }

        /// <summary>A hand closed around the rim, with the thumb towards the top. It carries on the way the forearm comes from, as far as holding on allows.</summary>
        Hand OnRim(int s)
        {
            var g = grips[s];
            var k = Calc.Ease(g.step);
            var a = Out(s) * Holds + Mathf.Lerp(g.from, g.at, k);
            if (g.step >= 1f)
                a = Out(s) * Holds + g.at;
            var off = Mathf.Sin(Mathf.Clamp01(g.step) * Mathf.PI);
            var plane = seat.wheel.turn;
            var rim = seat.wheel.at + plane * new Vector3(Mathf.Sin(a) * seat.rim, Mathf.Cos(a) * seat.rim, -Lets * off);
            var up = plane * new Vector3(-Mathf.Cos(a), Mathf.Sin(a), 0) * Out(s);         // along the rim, to the top
            // the fist that holds the knife: the right thumb is at its -z end, the left one at +z
            var fist = Grips.Get("knife", s == 0 ? "L" : "R");
            var along = s == 0 ? ahead : -ahead;
            var turn = Calc.Arc(along, up);
            var rests = arms[s].arm.rests;
            var hand = turn * fist.wrist.turn * Quaternion.Inverse(rests[4].turn) * (rests[4].at - rests[2].at);
            var fore = rim - OnChest(Rest(upperArm[s])) + new Vector3(-0.10f * Out(s), 0.10f, 0);          // the elbow is lower and further out than the shoulder
            hand -= up * Vector3.Dot(hand, up);
            fore -= up * Vector3.Dot(fore, up);
            var roll = Mathf.Atan2(Vector3.Dot(Vector3.Cross(hand, fore), up), Vector3.Dot(hand, fore));
            turn = Calc.About(up, roll) * turn;
            var handle = new Place(rim - turn * (ahead * KnifeMoves.Handle), turn);
            return new Hand(handle * fist.wrist, off > 0f ? Grips.Open(fist.fingers, 0.6f * off) : fist.fingers);
        }
    }
}
