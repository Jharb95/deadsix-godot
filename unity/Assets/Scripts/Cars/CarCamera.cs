using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// What you see while you drive: the car from behind, or the road from the driver's seat (V changes it, and it's remembered).
    /// From behind it does what the camera of GTA 5 does: it looks where the car is going, not where its nose points, so in a slide you see its
    /// side, and in the air it stays level while the car turns over. The mouse or the right stick looks around, and a moment later it's
    /// behind the car again.
    /// </summary>
    public class CarCamera
    {
        const float Away = 3.7f, High = 0.42f;          // metres behind the bumper, and above the spot it looks at
        const float Round = 0.25f;                      // keeps it out of walls
        const float Tilt = -7f;                         // degrees: a bit down
        const float BackAfter = 1.3f;                   // seconds after you last looked around
        const float InOut = 0.5f;                       // seconds from your eyes to behind the car
        const float Closer = 0.15f, Narrower = 0.72f;   // from the seat: metres ahead of the driver's eyes, and share of your field of view. As in Forza Horizon
        const float InsideLooks = 115f;                 // degrees you can turn your head in the seat

        readonly Car car;
        readonly Player player;
        static bool fromSeat = PlayerPrefs.GetInt("carFromSeat", 0) == 1;
        public float Outside => outside;
        float close;                                    // 0..1: on the way from your own eyes to that
        float outside, heading, height, quiet, wide, shake;
        static readonly RaycastHit[] hits = new RaycastHit[12];

        public CarCamera(Car car, Player player)
        {
            (this.car, this.player) = (car, player);
            heading = Heading(car.transform.forward, player.move.yaw);
            height = Middle.y;
            car.Drive.Landed += Bump;
            car.Drive.Crashed += Crash;
        }

        void Bump(float hard) => shake = Mathf.Max(shake, Mathf.Clamp01(hard / 14f));
        void Crash(float hard, Vector3 at, Vector3 normal) => Bump(hard);

        Vector3 Middle => car.transform.TransformPoint(0, car.kind.size.y * 0.5f, 0);

        static float Heading(Vector3 way, float otherwise) => way.x * way.x + way.z * way.z > 0.05f ? Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg : otherwise;

        int angle;  // 0 chase, 1 far, 2 low, 3 overhead

        public void NextView()
        {
            if (fromSeat) Switch();
            angle = (angle + 1) % 4;
            player.move.pitch = angle==1 ? -10f : angle==2 ? -4f : angle==3 ? -67f : Tilt;
        }

        public void Switch()
        {
            fromSeat = !fromSeat;
            PlayerPrefs.SetInt("carFromSeat", fromSeat ? 1 : 0);
            (player.move.seatLook, player.move.pitch) = (0f, fromSeat ? -4f : Tilt);
        }

        /// <summary>You're getting out: look through your own eyes again.</summary>
        public void Inside(Player player)
        {
            car.Drive.Landed -= Bump;
            car.Drive.Crashed -= Crash;
            if (!player)
                return;
            player.move.seatSide = InsideLooks;
            player.move.seatLook = Mathf.Clamp(player.move.seatLook, -InsideLooks, InsideLooks);
        }

        public void Place(Camera cam, float dt, bool sitting)
        {
            var move = player.move;
            var chase = sitting && !fromSeat;
            if (chase && move.seatSide < 180f)
                move.pitch = Tilt;
            move.seatSide = chase ? 180f : InsideLooks;
            LookAround(dt, sitting);

            var drive = car.Drive;
            var going = drive.Velocity;
            var ahead = Heading(car.transform.forward, heading);
            if (car.transform.up.y < 0.1f || drive.AirTime > 0.1f)
                ahead = heading;                        // turning over: the camera doesn't
            if (new Vector2(going.x, going.z).magnitude > 3f && (drive.Speed > 0f || drive.AirTime > 0.1f))
                ahead = Mathf.LerpAngle(ahead, Heading(going, ahead), drive.AirTime > 0.1f ? 1f : 0.65f);
            heading = Mathf.LerpAngle(heading, ahead, Calc.Toward(drive.AirTime > 0.1f ? 2f : 5f, dt));

            // the height follows a bit later, so you see the car move on its springs
            var middle = Middle;
            height = Mathf.Lerp(height, middle.y, Calc.Toward(11f, dt));
            height = Mathf.Clamp(height, middle.y - 0.6f, middle.y + 0.6f);
            shake = Mathf.MoveTowards(shake, 0f, dt * 2.2f);
            outside = Mathf.MoveTowards(outside, chase ? 1f : 0f, dt / InOut);
            var fast = Mathf.Clamp01(going.magnitude / 45f);
            wide = Mathf.Lerp(wide, fast, Calc.Toward(3f, dt));
            var rumble = new Vector3(Mathf.PerlinNoise(Time.time * 23f, 0f) - 0.5f, Mathf.PerlinNoise(0f, Time.time * 27f) - 0.5f, 0f) * (shake * shake * 7f);
            var eye = cam.transform;
            close = Mathf.MoveTowards(close, sitting ? 1f : 0f, dt / InOut);
            var near = Mathf.SmoothStep(0f, 1f, close);
            bool redline = drive.Sim;
            if (!redline) eye.position += car.transform.rotation * new Vector3(0, 0.005f, Closer) * near;
            cam.fieldOfView *= Mathf.Lerp(1f, redline ? (63f + 3.5f*wide)/Prefs.fieldOfView : Narrower, near);
            if (outside <= 0f)
            {
                eye.localRotation *= Quaternion.Euler(rumble);
                return;
            }
            var at = new Vector3(middle.x, height + 0.45f, middle.z);
            var turn = Quaternion.Euler(-move.pitch, heading + move.seatLook, 0);
            var to = turn * Vector3.back * (car.kind.size.z / 2f + Away + wide * 0.8f) + Vector3.up * High;
            if (redline) {
                float distance = angle==1 ? 8.55f : angle==2 ? 5.8f : angle==3 ? 16f : 6.25f;
                if (angle==2) at.y-=.31f;
                to = turn * Vector3.back * (distance + wide * .23f) + Vector3.up * (angle==1 ? .42f : angle==3 ? 0 : .18f);
            }
            at += to.normalized * Free(at, to.normalized, to.magnitude);
            turn *= Quaternion.Euler(rumble);
            var k = Mathf.SmoothStep(0f, 1f, outside);
            eye.SetPositionAndRotation(Vector3.Lerp(eye.position, at, k), Quaternion.Slerp(eye.rotation, turn, k));
            float exterior = redline ? Mathf.Lerp(50f,62f,wide) * Prefs.fieldOfView / 80f : Prefs.fieldOfView * Mathf.Lerp(0.76f, 0.9f, wide);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, exterior, k);
        }

        void LookAround(float dt, bool sitting)
        {
            var move = player.move;
            var stick = Controls.LookStick;
            if (stick.magnitude > 0.12f)
            {
                move.seatLook = Mathf.DeltaAngle(0f, move.seatLook + stick.x * 170f * dt);
                move.Pitch(stick.y * 110f * dt);
            }
            quiet = stick.magnitude > 0.12f || Controls.Look.magnitude > 0.5f ? 0f : quiet + dt;
            if (!sitting || quiet < BackAfter || car.Drive.Velocity.magnitude < 3f)
                return;
            var k = Calc.Toward(3f, dt);
            move.seatLook = Mathf.LerpAngle(move.seatLook, 0f, k);
            move.pitch = Mathf.Lerp(move.pitch, fromSeat ? -4f : angle==1 ? -10f : angle==2 ? -4f : angle==3 ? -67f : Tilt, k);
        }

        /// <summary>How far it can go this way before there's something other than the car itself.</summary>
        float Free(Vector3 from, Vector3 way, float far)
        {
            for (var n = Physics.SphereCastNonAlloc(from, Round, way, hits, far, 1 << Layers.World, QueryTriggerInteraction.Ignore) - 1; n >= 0; n--)
                if (hits[n].transform != car.transform && hits[n].distance > 0f)
                    far = Mathf.Min(far, hits[n].distance);
            return far;
        }
    }
}
