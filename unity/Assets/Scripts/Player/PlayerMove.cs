using UnityEngine;

namespace DeadSix
{
    /// <summary>Walking, sprinting, crouching, jumping and looking around. The same speeds as the Godot version.</summary>
    public class PlayerMove
    {
        public const float WalkSpeed = 4.6f;
        const float SprintSpeed = 7f, CrouchSpeed = 2.5f, AimSpeed = 0.62f;
        const float GroundGrip = 12f, AirGrip = 2.6f;           // how quickly you reach the speed you want
        const float JumpSpeed = 4.7f, Gravity = 14f;
        const float StandHeight = 1.8f, CrouchHeight = 1.15f;
        public const float EyeStand = 1.62f;
        const float EyeSit = 1.0f, EyeCrouch = 1.02f, EyeCrawl = 0.6f;
        const float Steepest = 88f;
        const float MostStep = 0.4f;            // metres: how far your eyes may be behind

        readonly Player player;
        readonly CharacterController body;

        public Vector3 velocity;
        public float yaw, pitch;                // degrees; pitch up is positive
        public float crouch;                    // 0 standing .. 1 crouched
        bool low;                               // you want to be crouched
        public bool crawling;                   // badly hurt, on hands and knees: you can't get up by yourself
        public bool sprinting;
        public bool grounded = true;
        public float landDip;
        public float bobTime;
        public bool flying;                     // for testing: through walls
        public float airTime;
        public Transform seat;                  // you're sitting: your eyes are here, see Car
        public float seatLook;                  // how far you've turned your head there, in degrees; 0 is straight ahead
        public bool hangs;                      // that seat is a rope you're holding on to, see Helicopter
        public float seatSide;                  // and how far you can. 180: all the way around
        float seatYaw;                          // which way the seat faces, seen from above
        public float pace = 1f;                 // how fast you can go now: less with your hands full
        float stepLength;

        public float Speed => new Vector2(velocity.x, velocity.z).magnitude;

        public PlayerMove(Player player)
        {
            this.player = player;
            yaw = player.transform.eulerAngles.y;
            body = player.gameObject.AddComponent<CharacterController>();
            body.radius = 0.35f;
            body.skinWidth = 0.03f;
            body.stepOffset = 0.35f;
            body.minMoveDistance = 0f;
            SetHeight(StandHeight);
            player.head.localPosition = new Vector3(0, EyeStand, 0);
        }

        void SetHeight(float h)
        {
            body.height = h;
            body.center = new Vector3(0, h * 0.5f, 0);
        }

        public void Teleport(Vector3 at, float turn)
        {
            seat = null;
            hangs = false;
            body.enabled = false;               // or it would pull you back
            player.transform.position = at;
            body.enabled = !flying;
            yaw = turn;
            pitch = 0f;
            velocity = Vector3.zero;
        }

        public void StandUp() => low = false;

        /// <summary>From now on your eyes are where this is, and you turn along with it. Teleport ends it. side: how far you can look, in degrees.</summary>
        public void Sit(Transform at, float side)
        {
            seat = at;
            hangs = false;
            seatSide = side;
            seatLook = Mathf.DeltaAngle(SeatYaw(), yaw);
            body.enabled = false;
            low = sprinting = false;
            crouch = landDip = 0f;
            StaySeated();
        }

        /// <summary>The seat moved after you were put in it.</summary>
        public void Follow()
        {
            if (!seat)
                return;
            StaySeated();
            player.transform.rotation = Quaternion.Euler(0, yaw, 0);
            player.head.SetPositionAndRotation(seat.position, seat.rotation * Quaternion.Euler(-pitch, seatLook, 0));
        }

        void StaySeated()
        {
            yaw = SeatYaw() + seatLook;
            player.transform.position = seat.position + Vector3.down * EyeSit;
            velocity = Vector3.zero;
            grounded = true;
            airTime = 0f;
        }

        /// <summary>Stays what it was while the seat points straight up or down, as in a car that flips over.</summary>
        float SeatYaw()
        {
            var ahead = seat.forward;
            if (seat.up.y > 0.1f && ahead.x * ahead.x + ahead.z * ahead.z > 0.06f)
                seatYaw = Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg;
            return seatYaw;
        }

        /// <summary>Knocks you off your feet for a moment.</summary>
        public void Push(Vector3 by)
        {
            velocity += by;
            grounded = false;
        }

        public void Look(float slowdown)
        {
            var by = Controls.Look * (Prefs.mouseSpeed * slowdown);
            if (seat)
            {
                seatLook = seatSide < 180f ? Mathf.Clamp(seatLook + by.x, -seatSide, seatSide) : Mathf.DeltaAngle(0f, seatLook + by.x);
                yaw = SeatYaw() + seatLook;
            }
            else
                yaw += by.x;
            Pitch(by.y);
            player.transform.rotation = Quaternion.Euler(0, yaw, 0);
        }

        public void Fly(bool on)
        {
            flying = on;
            body.enabled = !on;
            velocity = Vector3.zero;
            // turning it off inside a wall or under the map puts you back on the ground nearby
            if (!on && UnityEngine.AI.NavMesh.SamplePosition(player.transform.position, out var ground, 60f, UnityEngine.AI.NavMesh.AllAreas) &&
                (Physics.CheckCapsule(player.transform.position + Vector3.up * 0.5f, player.transform.position + Vector3.up * 1.4f, 0.3f, 1 << Layers.World) ||
                    !Physics.Raycast(player.transform.position + Vector3.up * 0.5f, Vector3.down, 200f, 1 << Layers.World)))
                Teleport(ground.position + Vector3.up * 0.1f, yaw);
        }

        void FlyAlong(Vector2 want, float dt)
        {
            var up = (Controls.JumpHeld ? 1f : 0f) - (Controls.Crouch ? 1f : 0f);
            var way = Quaternion.Euler(-pitch, yaw, 0) * new Vector3(want.x, 0, want.y) + Vector3.up * up;
            velocity = Vector3.ClampMagnitude(way, 1f) * ((Controls.Sprint ? 22f : 9f) * Tuning.Of("player_speed"));
            player.transform.position += velocity * dt;
            crouch = Mathf.MoveTowards(crouch, 0f, dt * 7f);
            sprinting = grounded = false;
            airTime = 0f;
        }

        public void Pitch(float up) => pitch = Mathf.Clamp(pitch + up, -Steepest, Steepest);

        public void Walk(float dt)
        {
            var guns = player.guns;
            var want = Controls.Walk;
            if (seat)
            {
                StaySeated();
                return;
            }
            if (flying)
            {
                FlyAlong(want, dt);
                return;
            }
            sprinting = Controls.Sprint && want.y > 0.3f && crouch < 0.5f && guns.aim < 0.3f && pace >= 1f && !guns.triggerDown && !guns.left.Busy && grounded;

            // crouch: shrink the body, but only stand back up if there's room
            if (crawling)
                low = true;
            else if (Prefs.holdCrouch)
                low = Controls.Crouch;
            else if (Controls.CrouchPressed)
                low = !low;
            else if (Controls.SprintPressed || Controls.Jump)
                low = false;
            var down = low ? 1f : 0f;
            if (down < crouch && Physics.SphereCast(player.transform.position + Vector3.up * 0.5f, 0.3f, Vector3.up, out _, StandHeight - 0.75f, 1 << Layers.World))
                down = crouch;
            crouch = Mathf.MoveTowards(crouch, down, dt * 7f);
            SetHeight(Mathf.Lerp(StandHeight, CrouchHeight, crouch));

            var speed = Mathf.Lerp(sprinting ? SprintSpeed : WalkSpeed, CrouchSpeed, crouch);
            speed *= Mathf.Lerp(1f, AimSpeed, guns.aim) * guns.Current.stats.speed * (player.vitals.Has("legs") ? Perks.Speed : 1f) * pace * Tuning.Of("player_speed");
            var goal = player.transform.rotation * new Vector3(want.x, 0, want.y) * speed;
            var k = Calc.Toward(grounded ? GroundGrip : AirGrip, dt);
            velocity.x = Mathf.Lerp(velocity.x, goal.x, k);
            velocity.z = Mathf.Lerp(velocity.z, goal.z, k);

            if (grounded)
            {
                if (airTime > 0.35f)
                {
                    landDip = Mathf.Clamp(airTime * 0.12f, 0.03f, 0.12f);
                    Sfx.Play("land", -6f);
                }
                airTime = 0f;
                velocity.y = Controls.Jump && crouch < 0.5f && !crawling ? JumpSpeed * Mathf.Sqrt(Tuning.Of("jump")) : -2f;      // a little down, so you stay on slopes and steps
            }
            else
            {
                airTime += dt;
                velocity.y -= Gravity * dt;
            }
            velocity = Bot.Blocks(player.transform.position, velocity, dt);
            var before = player.transform.position;
            var height = before.y;
            var touched = body.Move(velocity * dt);
            var moved = player.transform.position - before;
            if (Bot.Into(before, player.transform.position))
                body.Move(new Vector3(-moved.x, 0, -moved.z));
            var was = grounded;
            grounded = body.isGrounded;
            // the body is up a curb or a stair in one frame; the eyes stay where they were and follow smoothly, see PlaceHead
            var step = player.transform.position.y - height;
            if (was && grounded && velocity.y <= 0f && Mathf.Abs(step) > 0.03f)
                player.head.localPosition -= Vector3.up * Mathf.Clamp(step, -MostStep, MostStep);
            if (was && !grounded && velocity.y < 0f)
                velocity.y = 0f;                // walked off an edge: start falling from rest
            if ((touched & CollisionFlags.Above) != 0 && velocity.y > 0f)
                velocity.y = 0f;

            if (grounded && Speed > 1f)
            {
                stepLength += Speed * dt;
                if (stepLength > (sprinting ? 2.6f : 2.1f))
                {
                    stepLength = 0f;
                    Sfx.Play("step" + Random.Range(1, 5), -14f + (sprinting ? 4f : 0f) - crouch * 6f, Random.Range(0.9f, 1.1f));
                }
            }
        }

        /// <summary>Your eyes: height, the bob of walking, and the push of a shot.</summary>
        public void PlaceHead(float dt, PlayerGuns guns)
        {
            landDip = Mathf.MoveTowards(landDip, 0f, dt * 0.4f);
            if (grounded && Speed > 0.5f)
                bobTime += dt * Speed * (sprinting ? 1.45f : 1.75f);
            var bob = 0.018f * Mathf.Clamp(Speed / WalkSpeed, 0f, 1.4f) * (1f - guns.aim * 0.85f);
            if (crawling)
                bob *= 3f;
            var eye = (crawling ? EyeCrawl : Mathf.Lerp(EyeStand, EyeCrouch, crouch)) - landDip + Mathf.Sin(bobTime * 2f) * bob;
            if (!player.alive)
                eye = 0.35f;
            var head = player.head;
            var y = seat ? EyeSit : Mathf.Lerp(head.localPosition.y, eye, Calc.Toward(14f, dt));
            var roll = Mathf.LerpAngle(head.localEulerAngles.z, player.alive ? 0f : 28f, Calc.Toward(3f, dt));
            head.localPosition = new Vector3(0, y, 0);
            if (seat)
                head.SetPositionAndRotation(seat.position, seat.rotation * Quaternion.Euler(-pitch, seatLook, 0));       // you lean along with the car
            else
                head.localRotation = Quaternion.Euler(-(pitch + guns.ViewUp), guns.ViewSide, roll);
            var cam = player.view;
            cam.transform.localPosition = new Vector3(0, 0, -guns.HeadBack);
            cam.transform.localRotation = Quaternion.Euler(0, 0, guns.HeadRoll);
            cam.fieldOfView = Mathf.Lerp(Prefs.fieldOfView, guns.AimFov, guns.aim);
            if (Car.Mine)
                Car.Mine.PlaceCamera(cam, dt);
        }
    }
}
