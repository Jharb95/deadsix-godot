using System.Collections.Generic;
using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// Poses a soldier that you can see: other players and bots.
    ///
    /// Nothing here is a finished animation that gets played back. Every frame the whole pose is worked out from what they're
    /// doing (how fast and in which direction they move, crouching, aiming, looking up or down, reloading):
    ///   legs   follow recordings of a real person walking, jogging and sprinting (see Moves). The steps are stretched to
    ///          fit the speed, so feet don't slide. Running forward without aiming, the whole body follows a run animated
    ///          for games instead: it leans in, the knees drive up and both feet leave the ground.
    ///   weight the body leans into speeding up, stopping and changing direction, banks into a turn, and the knees give
    ///          when it lands from a jump.
    ///   gun    is carried across the chest, comes up to the shoulder to aim and shoot, and is held close for a sprint. The
    ///          stock always sits against the front of the shoulder, never inside it.
    ///   arms   bend to wherever the gun ends up, with the hands exactly as you see them in first person.
    ///
    /// The same numbers as the Godot version, in the axes of the model files (see Axes): the soldier faces +z, up is +y and
    /// its left hand is on +x. Guns point along their own -z.
    /// </summary>
    public partial class SoldierBody
    {
        /// <summary>How a gun with a stock is stood behind.</summary>
        class Stock
        {
            public float yaw;               // how far the body turns side-on while aiming, in degrees
            public Vector3 butt;            // middle of the end of the stock, in the gun's space
            public Vector3 fit;             // nudges the gun while aiming so the stock touches shoulder, vest and cheek without going in

            public Stock(float yaw, float buttY, float buttZ, float x, float y, float z)
            {
                this.yaw = yaw;
                butt = new Vector3(0, buttY, buttZ);
                fit = new Vector3(x, y, z);
            }
        }

        static readonly Dictionary<string, Stock> stocks = new Dictionary<string, Stock>
        {
            ["mp5"] = new Stock(24, -0.035f, 0.360f, 0.022f, 0, 0.02f),
            ["uzi"] = new Stock(20, -0.046f, 0.406f, 0.012f, 0, 0.02f),
            ["m4"] = new Stock(28, -0.059f, 0.290f, 0.03f, 0, 0.02f),
            ["ak47"] = new Stock(28, -0.051f, 0.334f, 0.02f, 0, 0.02f),
            ["scar"] = new Stock(30, -0.052f, 0.352f, 0.02f, 0, 0.02f),
            ["rpk"] = new Stock(30, -0.056f, 0.334f, 0.02f, 0, 0.02f),
            ["m870"] = new Stock(34, -0.056f, 0.366f, 0.03f, -0.01f, 0.02f),
            ["saiga"] = new Stock(30, -0.049f, 0.340f, 0.02f, 0, 0.02f),
            ["aa12"] = new Stock(30, -0.011f, 0.374f, 0.03f, 0, 0.02f),
            ["svd"] = new Stock(36, -0.066f, 0.363f, 0.036f, 0, 0),
            ["barrett"] = new Stock(38, -0.023f, 0.372f, 0.03f, 0, 0.02f),
        };

        // where the stock goes on the body while aiming, measured on the soldier standing straight
        static readonly Vector3 pocket = new Vector3(-0.150f, 1.462f, 0.108f);
        // each way to hold it: where the stock is, and where the barrel points (degrees to the left, degrees up)
        static readonly Vector3 carryAt = new Vector3(-0.17f, 1.375f, 0.215f), sprintAt = new Vector3(-0.245f, 1.17f, 0.215f), reloadAt = new Vector3(-0.150f, 1.345f, 0.205f);
        static readonly Vector2 carryTo = new Vector2(48f, -36f), sprintTo = new Vector2(66f, 20f), reloadTo = new Vector2(22f, 14f);
        // shells go in from underneath: the gun comes further across, so the left hand gets under it
        static readonly Vector3 shellsAt = new Vector3(-0.120f, 1.300f, 0.250f);
        static readonly Vector2 shellsTo = new Vector2(65f, 12f);
        const float ShellsRoll = 30f, ShellsTurn = -0.35f;          // and how far the chest turns with it (other guns: -0.12)
        // pistols have no stock, so these are where the right palm goes
        static readonly Vector3 pistolCarry = new Vector3(-0.205f, 1.08f, 0.27f), pistolReload = new Vector3(-0.07f, 1.36f, 0.37f);
        static readonly Vector2 pistolCarryTo = new Vector2(10f, -52f);
        const float PistolReach = 0.95f;                            // aiming: how straight the arm is, 1 = locked
        // aiming a pistol in one hand: the gun side leads, and the free hand is a fist against the chest, clear of the barrel
        const float PistolYaw = 38f;
        static readonly Vector3 fistAt = new Vector3(0.075f, 1.335f, 0.275f), fistForearm = new Vector3(-0.72f, 0.42f, 0.42f);      // forearm: elbow to hand
        Vector3 eye = new Vector3(-0.032f, 1.695f, 0.145f);         // the right eye: the soldier's, unless the body has eyes of its own to measure
        static readonly Vector3 pouch = new Vector3(0.13f, 1.10f, 0.235f);          // full magazines are on the front of the vest
        static readonly Vector3 shellBelt = new Vector3(0.12f, 1.02f, 0.22f);

        // bones that are there twice: left, right
        static string[] Two(string name) => new[] { name + ".L", name + ".R" };
        static readonly string[] pelvisSide = Two("pelvis");
        static readonly string[] upperArm = Two("upperarm01");
        static readonly string[] collar = Two("clavicle");
        static readonly string[] shoulderBone = Two("shoulder01");
        static readonly string[] thigh = Two("upperleg01");
        static readonly string[] thighLow = Two("upperleg02");
        static readonly string[] shin = Two("lowerleg01");
        static readonly string[] shinLow = Two("lowerleg02");
        static readonly string[] footBone = Two("foot");
        static readonly string[] ballBone = Two("toe2-1");
        static readonly string[][] toes = { Two("toe1-1"), Two("toe2-1"), Two("toe3-1"), Two("toe4-1"), Two("toe5-1") };

        const float ShoulderGive = 0.055f;          // how far a shoulder can come forward to reach, in metres
        const float HandSlide = 0.13f;              // how far the left hand may slide back on a long gun
        const float StepTime = 0.26f;               // one small step while turning or stopping
        const float StepAt = 0.09f;                 // a foot this far from where it should be takes a step
        const float StepTurn = 38f * Mathf.Deg2Rad;
        const float BoltKick = 0.034f;

        static readonly string[] spine = { "spine05", "spine04", "spine03", "spine02", "spine01" };
        static readonly string[] neckBones = { "neck01", "neck02", "neck03", "head" };

        // ---- what the soldier is doing. Set these, then call Update and Pose once a frame
        public Vector2 velocity;                    // x to its left, y forward, metres a second
        public float crouch;
        public bool aiming;                         // sights up, or just shot
        public bool sprinting, airborne, empty;     // empty: the gun was shot dry
        public bool handsUp;                        // giving up: gun gone, both hands in the air
        public bool crawling;                       // badly hurt: on hands and knees, without a gun
        public float pitch;                         // looking up (+) or down (-), radians
        public float reload = -1f, inject = -1f, plate = -1f, bandage = -1f;       // 0..1 while doing it, otherwise -1
        public float knife = -1f;                   // seconds into the attack, otherwise -1
        public bool stabbing;

        class Bone
        {
            public Transform t;
            public Place rest;
        }

        /// <summary>One foot: where it's planted in the world, and the step it's taking.</summary>
        class Foot
        {
            public bool placed;
            public Vector3 pos, from, jump, last;   // jump: left over when the legs change direction, fades out
            public float yaw, fromYaw, step = 1f;
            public bool walked;
        }

        struct FootPose
        {
            public Vector3 at;                      // the ankle
            public float heel, yaw;                 // how far the heel is lifted (degrees), and which way the toes point (radians)
            public Vector3 knee;                    // running: the way the thigh points. Zero: wherever the hips and toes face
        }

        readonly Transform space;                   // the model: everything is worked out in this space, see Axes
        readonly Dictionary<string, Bone> bones = new Dictionary<string, Bone>();
        readonly ArmBones[] arms = new ArmBones[2]; // 0 is left, 1 is right, for the feet too
        readonly Foot[] feet = { new Foot(), new Foot() };
        readonly ReloadPose reloadPose = new ReloadPose();
        readonly Quaternion[] straight = new Quaternion[Grips.Joints];
        readonly float leg;                         // how long a leg is
        readonly Dictionary<string, Transform> things = new Dictionary<string, Transform>();        // the knife and so on, once they've been used
        StimMoves.Model stim;                       // the same for an injector
        BandageMoves.Strip strip;                   // and a bandage
        readonly string look;

        GunModel gun;
        string gunId = "";
        Stock stock;
        float phase, line, shownPitch, kick, pump = 1f, time;
        bool back;                                  // legs run in reverse
        Vector2 vel;
        float aim01, sprint01, busy01, air01, move01, raise01 = 1f, crawl01;
        float runs01;                               // how much of it is the run made for games, see Moves. Sideways and backwards it's that same run, turned
        float back01;                               // 1 while the legs run in reverse
        Vector2 slow;                               // the speed a moment ago: the body leans into the difference
        float facing, bank, inAir, landed = 9f, fell;       // which way it faced last, how fast it turns, and seconds in the air and since landing
        bool faced;
        float givenUp;                              // seconds into putting their hands up, see SurrenderMoves

        /// <param name="look">what they wear, see SoldierLooks</param>
        public SoldierBody(Transform model, string look)
        {
            this.look = look;
            space = model;
            var all = SoldierLooks.Bones(model);
            foreach (var b in all)
                bones[b.Key] = new Bone { t = b.Value, rest = Axes.Read(b.Value, space) };
            arms[0] = new ArmBones(space, all, "L");
            arms[1] = new ArmBones(space, all, "R");
            if (SoldierLooks.Get(look).bare)
            {
                arms[1].curl = BareCurl;
                arms[1].close = BareClose;
                arms[1].trigger = 1f;
                arms[0].curl = BareCurlFront;       // a handguard is thicker than a grip: closed as far, the fingertips would be inside it
                arms[0].close = BareCloseFront;
            }
            for (var i = 0; i < straight.Length; i++)
                straight[i] = Quaternion.identity;
            leg = Span("upperleg01.L", "lowerleg01.L") + Span("lowerleg01.L", "foot.L");
            time = Random.value * 10f;              // so a group doesn't breathe in step
            FindEye(model);
        }

        /// <summary>Bodies with eyes as a part of their own ("Eyes") aren't the soldier's size: where their right eye is, is measured.</summary>
        void FindEye(Transform model)
        {
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = skin.sharedMesh;
                if (!mesh || !skin.name.Contains("Eyes") || skin.bones.Length == 0)
                    continue;
                var weights = mesh.boneWeights;
                var bone = weights.Length > 0 ? weights[0].boneIndex0 : 0;
                var toSpace = space.worldToLocalMatrix * skin.bones[bone].localToWorldMatrix * mesh.bindposes[bone];
                var box = mesh.bounds;
                var middle = Axes.Flip(toSpace.MultiplyPoint3x4(box.center));
                var size = toSpace.MultiplyVector(box.size);
                eye = new Vector3(middle.x - Mathf.Abs(size.x) * 0.25f, middle.y, middle.z + Mathf.Abs(size.z) * 0.5f);
                return;
            }
        }

        static float Out(int s) => s == 0 ? 1f : -1f;
        static readonly Vector3 ahead = new Vector3(0, 0, 1);
        static Quaternion Y(float a) => Calc.About(Vector3.up, a);
        static Quaternion X(float a) => Calc.About(Vector3.right, a);
        static Quaternion Z(float a) => Calc.About(ahead, a);
        static float Quick(float perSecond, float dt) => Calc.Toward(perSecond, dt);

        Vector3 Rest(string bone) => bones[bone].rest.at;
        float Span(string a, string b) => Vector3.Distance(Rest(a), Rest(b));

        /// <summary>The gun they hold, or null.</summary>
        public void Hold(GunModel g)
        {
            var id = g?.stats.id ?? "";
            if (id != gunId)
            {
                raise01 = 0f;
                pump = 1f;
            }
            gun = g;
            gunId = id;
            stocks.TryGetValue(id, out stock);
        }

        public void Shot()
        {
            if (gun == null)
                return;
            kick = Mathf.Min(kick + 0.35f + gun.stats.recoil * 14f, 1.3f);
            if (gun.hasPump)
                pump = 0f;
        }

        /// <summary>True while the barrel is up and pointing where the soldier looks.</summary>
        public bool ReadyToShoot => aim01 > 0.8f;

        // ================================================================= moving on in time
        public void Update(float dt)
        {
            time += dt;
            if (seat != null || chair != null || rope != null)
                return;
            vel = Vector2.Lerp(vel, velocity, Quick(11f, dt));
            shownPitch = Mathf.Lerp(shownPitch, pitch, Quick(16f, dt));
            kick = Mathf.Lerp(kick, 0f, Quick(13f * PlayerGuns.KickSpeed, dt));
            pump = Mathf.Min(1f, pump + dt * PlayerGuns.PumpSpeed);
            var busy = reload >= 0f || plate >= 0f || inject >= 0f || knife >= 0f;
            Go(ref aim01, aiming && !busy, dt * 6.5f);
            Go(ref sprint01, sprinting && !aiming && !busy, dt * 4.5f);
            Go(ref busy01, busy, dt * 5.5f);
            Go(ref air01, airborne, dt * 6f);
            Go(ref move01, velocity.magnitude > 0.5f, dt * 6f);
            Go(ref raise01, true, dt * 3.2f);
            givenUp = SurrenderMoves.Next(givenUp, handsUp, dt);
            Go(ref crawl01, crawling, dt * 1.8f);
            // speeding up, slowing down and changing direction: the body leans into it for a moment
            slow = Vector2.Lerp(slow, velocity, Quick(PushFades, dt));
            // turning while moving: it banks into the bend
            var faces = Calc.Yaw(World.turn);
            var turns = faced && dt > 0f ? Mathf.Clamp(Calc.Wrap(faces - facing) / dt, -TurnMost, TurnMost) : 0f;
            (facing, faced) = (faces, true);
            bank = Mathf.Lerp(bank, turns * Mathf.Clamp01(velocity.magnitude / 7f), Quick(7f, dt));
            // coming down from a jump: the knees take it
            if (airborne)
                inAir += dt;
            else
            {
                if (inAir > 0.12f)
                    (landed, fell) = (0f, Mathf.Clamp01(inAir / 0.6f));
                inAir = 0f;
                landed += dt;
            }
            var speed = vel.magnitude;
            var angle = Mathf.Atan2(vel.x, vel.y);
            var reverse = Mathf.Abs(angle) > (back ? 80f : 112f) * Mathf.Deg2Rad;
            if (reverse != back && speed > 0.3f)
            {
                back = reverse;
                for (var s = 0; s < 2; s++)
                    if (feet[s].walked)
                        feet[s].jump += feet[s].last - FootNow(s).at;
            }
            foreach (var f in feet)
                f.jump *= Mathf.Exp(-dt * 9f);
            if (speed > 0.3f)
            {
                var to = back ? Calc.Wrap(angle + Mathf.PI) : angle;
                line = move01 > 0.2f ? Mathf.Lerp(line, to, Quick(10f, dt)) : to;
            }
            // sideways and on a diagonal it's the same run: the hips and legs turn the way they go, the chest and the gun keep
            // facing ahead. Backwards the legs do it in reverse, upright and with short low steps
            Go(ref back01, back, dt * 6f);
            var ahead = speed < 0.3f ? 0f : Mathf.Lerp(1f, RunBack, back01);
            ahead *= Calc.Smooth(2f, 3.6f, speed) * (1f - aim01);           // a walk, and moving with the sights up, stay plain steps
            runs01 = Mathf.Lerp(runs01, ahead * (1f - crouch) * (1f - crawl01), Quick(8f, dt));
            phase = Mathf.Repeat(phase + (back ? -1f : 1f) * speed * dt / Stride(speed), 1f);
            StepFeet(dt);
        }

        static void Go(ref float what, bool on, float by) => what = Mathf.MoveTowards(what, on ? 1f : 0f, by);

        // ================================================================= legs
        const float PushFades = 4.5f;               // how quickly the lean into a change of speed goes again
        const float PushLean = 0.030f, PushMost = 0.15f;            // radians of lean for every m/s of change, and the most
        const float TurnMost = 5f, BankLean = 0.035f, BankMost = 0.13f;     // radians a second that count, radians of bank for each at a sprint, and the most
        const float LandTime = 0.34f, LandDip = 0.13f;              // seconds the knees give after a jump, and how far the hips come down (metres)
        const float RunLean = 0.8f;                 // how much of the run's own lean is used: all of it hides the gun under the chest
        const float RunBounce = 0.75f;              // and of how far its hips go up and down
        const float RunHips = 0.65f;                // running sideways, the hips turn this much of the way there; the legs do the rest
        const float RunSideShorter = 0.15f, RunBackShorter = 0.62f;         // strides sideways are this much shorter, backwards this long
        const float RunBackLean = -0.25f, RunBackLift = 0.55f;      // backwards: leaning back a little, and the feet stay low
        const float RunBack = 0.45f;                // backwards it's this much of the run and the rest plain steps: all of it drives the knees up in front, which nobody does going backwards
        const float RunFree = 0.16f;                // a foot this far off the ground (in leg lengths) swings as the animation does

        /// <summary>Leaning into a change of speed: x to its left, y forward, in radians.</summary>
        Vector2 Push() => Vector2.ClampMagnitude((velocity - slow) * PushLean, PushMost) * (1f - crouch * 0.5f);

        float Bank() => Mathf.Clamp(bank * BankLean, -BankMost, BankMost);

        /// <summary>0..1: how far the knees have given after landing. Up quickly, back slowly.</summary>
        float Landing()
        {
            var k = landed / LandTime;
            return k >= 1f ? 0f : fell * Mathf.Sin(Mathf.Pow(k, 0.6f) * Mathf.PI);
        }

        /// <summary>Metres covered by one left and one right step at this speed.</summary>
        float Stride(float speed)
        {
            var d = Mathf.Lerp(0.75f, 1.5f, (speed - 0.5f) / 0.9f);
            var run = d;
            d = Mathf.Lerp(d, 2.15f, (speed - 1.4f) / 1.4f);
            d = Mathf.Lerp(d, 2.95f, (speed - 2.8f) / 1.8f);
            d = Mathf.Lerp(d, 3.9f, (speed - 4.6f) / 2.4f);
            // running forward: longer strides with both feet off the ground in between, about as often as a real runner's feet land
            run = Mathf.Lerp(run, 2.4f, (speed - 1.4f) / 1.4f);
            run = Mathf.Lerp(run, 3.3f, (speed - 2.8f) / 1.8f);
            run = Mathf.Lerp(run, 4.6f, (speed - 4.6f) / 2.4f);
            d = Mathf.Lerp(d, run, runs01);
            d *= 1f - Mathf.Lerp(0.28f, RunSideShorter, runs01) * Mathf.Abs(Mathf.Sin(line));           // sideways steps are shorter
            return Mathf.Lerp(d * (back ? Mathf.Lerp(0.8f, RunBackShorter, runs01) : 1f) * Mathf.Lerp(1f, 0.72f, crouch), CrawlStride, crawl01);
        }

        /// <summary>How much of the walk, the jog and the sprint.</summary>
        Vector3 Mix()
        {
            var v = vel.magnitude;
            var jog = Calc.Smooth(2f, 3.6f, v) * (1f - crouch);
            var run = Calc.Smooth(5.2f, 6.8f, v) * (1f - crouch);
            return new Vector3(1f - jog, jog * (1f - run), jog * run);
        }

        float StanceYaw()
        {
            var side = stock?.yaw ?? 0f;
            var aim = Calc.Ease(aim01);
            var standing = -Mathf.Deg2Rad * Mathf.Lerp(Mathf.Max(side * 0.45f, 8f), side * 0.75f, aim);
            if (stock == null && gunId != "")
                standing = Mathf.Deg2Rad * Mathf.Lerp(-6f, PistolYaw * 0.8f, aim);
            return standing * Mathf.Lerp(1f, 0.35f, Calc.Ease(move01)) * (1f - Calc.Ease(sprint01)) * (1f - crouch * 0.4f);
        }

        float PelvisYaw() => StanceYaw() + line * Mathf.Lerp(0.5f, RunHips, runs01) * Calc.Ease(move01);

        float AnkleHeight => Rest("foot.L").y;

        /// <summary>A foot in the middle of a stride.</summary>
        FootPose FootNow(int s)
        {
            var mix = Mix();
            var at = phase + (s == 0 ? 0f : 0.5f);
            var stride = Stride(vel.magnitude);
            // each set's steps are stretched to the stride, so the foot on the ground goes back as fast as the soldier goes forward
            var a = Moves.Get(g => g.ankle, at, mix);
            a.z *= stride / Moves.Loop(Moves.Gaits, mix, leg) * Mathf.Lerp(1f, 1.1f, mix.x);            // the walk's feet land a touch short
            var heel = Moves.Get(g => g.heel, at, mix).x;
            var knee = Vector3.zero;
            if (runs01 > 0.001f)
            {
                var r = Moves.Get(Moves.Runs, g => g.ankle, at, mix);
                // the game's runs are slower than the animation's, so a foot on the ground goes less far back. Only there: off
                // the ground the leg reaches and kicks back as far as it was drawn, or both knees would stay bent all the way round
                var fit = stride / Moves.Loop(Moves.Runs, mix, leg);
                r.z *= fit < 1f ? Mathf.Lerp(fit, 1f, Calc.Smooth(0.02f, RunFree, r.y) * (1f - back01)) : fit;
                r.y *= Mathf.Lerp(1f, RunBackLift / 0.7f, back01);
                a = Vector3.Lerp(a, r, runs01);
                heel = Mathf.Lerp(heel, Moves.Get(Moves.Runs, g => g.heel, at, mix).x, runs01);
                knee = Y(line) * Vector3.Scale(Moves.Get(Moves.Runs, g => g.knee, at, mix), new Vector3(Out(s), 1, 1)) * runs01;
            }
            var yaw = PelvisYaw();
            var sideways = Mathf.Abs(Mathf.Sin(line));
            var side = Y(yaw) * new Vector3(Out(s) * Mathf.Clamp(a.x * leg, 0.035f, 0.11f) + Out(s) * 0.03f * crouch, 0, 0);
            var forward = Y(line) * new Vector3(0, 0, a.z * leg);
            var lift = a.y * leg * Mathf.Lerp(1f, Mathf.Lerp(0.75f, 1f, runs01), sideways) * Mathf.Lerp(1f, 0.8f, crouch) * (back ? 0.7f : 1f);
            return new FootPose
            {
                at = new Vector3(0, AnkleHeight + Mathf.Max(lift, 0f), 0) + side + forward,
                heel = heel * Mathf.Lerp(1f, Mathf.Lerp(0.45f, 1f, runs01), sideways) * (back ? 0.6f : 1f),
                yaw = Mathf.Lerp(yaw, line, 0.35f),
                knee = knee,
            };
        }

        /// <summary>Where a foot belongs while standing still.</summary>
        FootPose FootStance(int s)
        {
            var yaw = StanceYaw();
            // feet a little wider than the hips, one ahead of the other. Aiming, that becomes a proper step:
            // the left foot leads with a long gun, the right one with a pistol
            var aim = Calc.Ease(aim01);
            var leads = gunId != "" && stock == null ? Mathf.Lerp(1f, -1f, aim) : 1f;
            var stand = new Vector3(Out(s) * Mathf.Lerp(0.175f, 0.205f, aim), 0, Mathf.Lerp(0.055f, 0.18f, aim) * Out(s) * leads);
            // Muzz: "this looks completely off the way shes standing hold her gun". The step was the soldier's: on a body with
            // narrower shoulders and shorter legs it was a straddle. Feet go as wide as the shoulders, and a step is as long as the legs allow.
            var narrow = Mathf.Clamp(Mathf.Abs(Rest("upperarm01.L").x - Rest("upperarm01.R").x) * 0.5f / ShoulderOut, 0.75f, 1f);
            stand = new Vector3(stand.x * narrow, 0, stand.z * Mathf.Min(leg / SoldierLeg, 1f) * Mathf.Lerp(1f, narrow, 0.5f));
            var kneel = s == 0 ? new Vector3(0.13f, 0, 0.27f) : new Vector3(-0.13f, 0, -0.36f);
            return new FootPose
            {
                at = Y(yaw) * Vector3.Lerp(stand, kneel, crouch),
                heel = (s == 0 ? 0f : 62f) * crouch,
                yaw = yaw + Out(s) * Mathf.Deg2Rad * ((s == 1) == (leads > 0f) ? 17f : 10f),
            };
        }

        Place World => new Place(Axes.Flip(space.position), Axes.Flip(space.rotation));

        /// <summary>Feet stay planted while standing. When you turn or stop, they catch up one small step at a time.</summary>
        void StepFeet(float dt)
        {
            var world = World;
            var facing = Calc.Yaw(world.turn);
            for (var s = 0; s < 2; s++)
            {
                var f = feet[s];
                var want = FootStance(s);
                var pos = world * want.at;
                var yaw = facing + want.yaw;
                if (!f.placed || Vector3.Distance(f.pos, world.at) > 1.5f)
                {
                    f.placed = true;
                    f.pos = f.from = pos;
                    f.yaw = f.fromYaw = yaw;
                    f.step = 1f;
                }
                if (move01 >= 1f)               // walking: remember where the foot is, for when they stop
                {
                    var now = FootNow(s);
                    f.pos = world * new Vector3(now.at.x, 0, now.at.z);
                    f.yaw = facing + now.yaw;
                    f.step = 1f;
                    continue;
                }
                if (f.step < 1f)
                {
                    f.step = Mathf.Min(1f, f.step + dt / StepTime);
                    var k = Calc.Ease(f.step);
                    f.pos = Vector3.Lerp(f.from, pos, k);
                    f.yaw = Calc.Swing(f.fromYaw, yaw, k);
                    continue;
                }
                var off = f.pos - pos;
                off.y = 0f;
                var limit = move01 > 0f || crouch > 0.05f && crouch < 0.95f ? 0.05f : StepAt;
                if ((off.magnitude > limit || Mathf.Abs(Calc.Wrap(yaw - f.yaw)) > StepTurn) && feet[1 - s].step >= 0.6f)
                {
                    f.step = 0f;
                    f.from = f.pos;
                    f.fromYaw = f.yaw;
                }
            }
        }

        FootPose FootFor(int s, Place world, float move, float air)
        {
            var f = feet[s];
            var facing = Calc.Yaw(world.turn);
            var stand = FootStance(s);
            var lifted = Mathf.Sin(Mathf.Clamp01(f.step) * Mathf.PI);
            var p = f.placed ? world.Inverse() * f.pos : stand.at;
            p.y = AnkleHeight + 0.07f * lifted;
            var heel = stand.heel + 14f * lifted;
            var yaw = f.placed ? Calc.Wrap(f.yaw - facing) : stand.yaw;
            var knee = Vector3.zero;
            if (move > 0f)
            {
                var now = FootNow(s);
                f.last = now.at;
                f.walked = true;
                p = Vector3.Lerp(p, now.at + f.jump, move);
                heel = Mathf.Lerp(heel, now.heel, move);
                yaw = Calc.Swing(yaw, now.yaw, move);
                knee = now.knee * (move * (1f - air));
            }
            if (air > 0f)
            {
                var tuck = s == 0 ? new Vector3(0.10f, 0.34f, 0.16f) : new Vector3(-0.10f, 0.22f, -0.16f);
                p = Vector3.Lerp(p, tuck + new Vector3(0, AnkleHeight - 0.08f, 0), air);
                heel = Mathf.Lerp(heel, s == 0 ? 24f : 44f, air);
            }
            return new FootPose { at = p, heel = heel, yaw = yaw, knee = knee };
        }

        // ================================================================= the whole pose
        Quaternion chest;               // how the chest is turned, and where the top of the back is
        Vector3 chestAt;

        public void Pose()
        {
            if (seat != null)
            {
                PoseSeated();
                return;
            }
            if (rope != null)
            {
                PoseOnRope();
                return;
            }
            if (chair != null)
            {
                PoseAtTable();
                return;
            }
            var pistol = stock == null;
            var aim = Calc.Ease(aim01);
            var sprint = Calc.Ease(sprint01);
            var loading = Calc.Ease(busy01);
            var move = Calc.Ease(move01);
            var air = Calc.Ease(air01);
            var mix = Mix();
            var breath = Mathf.Sin(time * 1.7f);
            var steady = Mathf.Lerp(1f, 0.35f, Mathf.Max(aim, loading));            // the upper body absorbs the steps while aiming

            // hips
            var world = World;
            var left = FootFor(0, world, move, air);
            var right = FootFor(1, world, move, air);
            var pyaw = PelvisYaw();
            // running forward takes over from the plain steps: it brings its own lean, so the game's is left out by as much
            var runs = runs01 * move;
            var plain = 1f - runs01;
            var push = Push() * (1f - air);
            var banks = Bank() * move;
            var lands = Landing();
            var turn = Moves.Get(g => g.pelvis, phase, mix) * (move * Mathf.Deg2Rad);
            turn = Vector3.Scale(turn, new Vector3(0.6f, 0.8f, 0.8f)) * plain;
            var h = Moves.Get(g => g.hips, phase, mix);
            var run = Vector3.zero;
            if (runs > 0f)
            {
                var r = Moves.Get(Moves.Runs, g => g.pelvis, phase, mix) * (runs * Mathf.Deg2Rad);
                turn += new Vector3(r.x * RunLean * Mathf.Lerp(1f, 0.5f, aim) * Mathf.Lerp(1f, RunBackLean, back01), r.y, r.z);
                var rh = Moves.Get(Moves.Runs, g => g.hips, phase, mix);
                rh.y = 1f - (1f - rh.y) * RunBounce;
                h = Vector3.Lerp(h, rh, runs01);
                run = Moves.Get(Moves.Runs, g => g.chest, phase, mix) * (runs * Mathf.Deg2Rad);
            }
            var pelvis = Y(pyaw + turn.y) * X(turn.x + crouch * 0.12f + sprint * 0.08f * plain + push.y * 0.35f + 0.10f * lands) * Z(turn.z - (push.x * 0.4f + banks * 0.5f));
            var standAt = Vector3.Lerp(new Vector3(0, leg * Mathf.Lerp(1f, 0.965f, aim) + 0.003f * breath, 0), new Vector3(0, 0.40f, -0.05f), crouch);
            var moveAt = Vector3.Lerp(new Vector3(h.x, h.y, 0) * leg - new Vector3(0, 0.02f, 0), new Vector3(h.x * 0.7f, 0.62f + (h.y - 0.96f) * 0.5f, 0) * leg, crouch);
            var hip = Vector3.Lerp(standAt, Y(pyaw) * moveAt, move) + new Vector3(0, AnkleHeight - LandDip * lands * (1f - crouch), -0.012f * kick);
            // standing: the weight rests on one leg and slowly shifts. Aiming: it goes onto the front foot
            var still = (1f - move) * (1f - crouch) * (1f - air);
            var restOn = -0.030f + 0.012f * Mathf.Sin(time * 0.37f) + 0.006f * Mathf.Sin(time * 0.83f);
            hip += new Vector3(restOn * (1f - aim), 0, 0.045f * aim) * still;
            pelvis *= Z(restOn * 1.5f * (1f - aim) * still);
            // keep the weight over the feet while they are still catching up
            var middle = (left.at + right.at) * 0.5f;
            hip += new Vector3(Mathf.Clamp(middle.x, -0.1f, 0.1f), 0, Mathf.Clamp(middle.z, -0.1f, 0.1f)) * ((1f - move) * (1f - crouch) * 0.6f);
            var crawl = Calc.Ease(crawl01);
            if (crawl > 0f)
            {
                hip = Vector3.Lerp(hip, CrawlHip(move, breath), crawl);
                pelvis = Quaternion.Slerp(pelvis, CrawlBack(move, 1f), crawl);
                left = Blend(left, CrawlFoot(0, move), crawl);
                right = Blend(right, CrawlFoot(1, move), crawl);
            }
            var length = Mathf.Lerp(0.988f, 0.997f, still * (1f - aim));
            var drop = Mathf.Max(TooFar(0, hip, pelvis, left, length), TooFar(1, hip, pelvis, right, length));
            hip.y -= Mathf.Min(drop, 0.3f) * (1f - air) * (1f - crawl);
            var at = hip - pelvis * (HipMiddle - Rest("root"));
            Put("root", pelvis, at);
            for (var s = 0; s < 2; s++)
                Put(pelvisSide[s], pelvis, at + pelvis * From("root", pelvisSide[s]));

            // back: the chest turns towards the aim, leans into the speed, and tips with the view
            var side = stock?.yaw ?? -PistolYaw * Mathf.Lerp(1f, 0.7f, move);
            var sway = Moves.Get(g => g.chest, phase, mix) * (move * steady * Mathf.Deg2Rad * plain);
            // a long gun is held across the chest: it can't swing from side to side as far as empty arms do
            var twist = steady * (gun == null ? 1f : pistol ? 0.7f : 0.4f);
            var cyaw = Mathf.Lerp(Mathf.Lerp(-0.16f, -0.10f, move), -Mathf.Deg2Rad * side, aim);
            cyaw = Mathf.Lerp(cyaw, 0f, sprint);
            var gives = SurrenderMoves.Stands(givenUp);         // square to the cop, and the back straight
            cyaw = Mathf.Lerp(cyaw, 0f, gives);
            cyaw = Mathf.Lerp(cyaw, gun != null && gun.stats.LoadsShells ? ShellsTurn : -0.12f, loading) + line * 0.12f * move * (1f - aim);
            var lean = 0.05f + 0.10f * aim + (0.16f * vel.y / 7f * move + 0.10f * sprint) * plain + crouch * Mathf.Lerp(0.20f, 0.36f, move) + 0.05f * loading;
            lean -= shownPitch * Mathf.Lerp(0.25f, 0.42f, aim) - 0.05f * air + 0.05f * kick;
            lean -= 0.05f * gives * (1f - crouch);
            var tilt = (pistol ? 0f : -0.10f * aim) - line * 0.05f * move * (1f - aim);
            if (pistol)
                tilt -= lean * Mathf.Sin(cyaw) * aim;               // turned side-on, it still leans towards the target
            tilt += restOn * 0.8f * (1f - aim) * still;
            // the run leans the way it goes: ahead, to the side, or a little back
            var leans = run.x * RunLean * Mathf.Lerp(1f, 0.45f, Mathf.Max(aim, loading)) * Mathf.Lerp(1f, RunBackLean, back01);
            lean += leans * Mathf.Cos(line) + push.y + 0.16f * lands;
            tilt += leans * Mathf.Sin(line) * 0.6f + push.x + banks;
            chest = Y(cyaw + sway.y + run.y * twist) * X(lean + (sway.x - 0.12f * move * plain) * 0.4f + 0.010f * breath) * Z(-tilt + sway.z * 0.5f + run.z * twist);
            chest = Quaternion.Slerp(chest, CrawlBack(move, -1f), crawl);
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

            // where the gun goes, then the head to its sights, then the arms to the gun
            var up = givenUp > 0f;
            var armed = gun != null && !up && crawl <= 0f;
            var wraps = !armed && bandage >= 0f && !up && crawl <= 0f;
            var g1 = armed || up && gun != null ? PlaceGun(pistol, aim, sprint, loading) : Place.Zero;
            g1 = PoseHead(g1, aim, loading, armed && !pistol);
            if (armed)
                PoseArms(g1, pistol, sprint, loading, mix);
            else if (up && gun != null)
                PoseGivingUp(g1, pistol, mix, move);
            else if (wraps)
                PoseBandage(mix, move);
            else
                for (var s = 0; s < 2; s++)
                    FreeArm(s, mix, move);
            foreach (var t in things)
                t.Value.gameObject.SetActive(armed && Shown(t.Key));
            if (!armed || inject < 0f)
                stim?.Show(-1f, Place.Zero);
            if (!wraps)
                strip?.Hide();

            Leg(0, pelvis, hip, left);
            Leg(1, pelvis, hip, right);
        }

        Vector3 From(string a, string b) => Rest(b) - Rest(a);

        /// <param name="turn">how far the bone is turned from how it was made</param>
        void Put(string bone, Quaternion turn, Vector3 at)
        {
            var b = bones[bone];
            b.t.SetPositionAndRotation(space.TransformPoint(Axes.Flip(at)), space.rotation * Axes.Flip(turn * b.rest.turn));
        }

        /// <summary>A point on the upper body, given where it is on the soldier standing straight.</summary>
        Vector3 OnChest(Vector3 p) => chestAt + chest * (p - Rest("spine01"));

        // the soldier's shoulders: halfway between them, and how far out each is
        static readonly Vector3 shoulders = new Vector3(0f, 1.4417f, 0.0207f);
        const float ShoulderOut = 0.1931f;
        const float SoldierLeg = 0.8917f;           // hip to knee to ankle

        /// <summary>
        /// A point measured on the soldier, on this body: as far from the shoulders, and narrower or wider as they are.
        /// On the soldier it's the same point.
        /// </summary>
        Vector3 Mine(Vector3 p)
        {
            var mine = (Rest("upperarm01.L") + Rest("upperarm01.R")) * 0.5f;
            var wide = Mathf.Abs(Rest("upperarm01.L").x - Rest("upperarm01.R").x) * 0.5f / ShoulderOut;
            var off = p - shoulders;
            return mine + new Vector3(off.x * wide, off.y, off.z);
        }

        static Vector3 Way(Vector2 to)
        {
            var yaw = to.x * Mathf.Deg2Rad;
            var up = to.y * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(yaw) * Mathf.Cos(up), Mathf.Sin(up), Mathf.Cos(yaw) * Mathf.Cos(up));
        }

        // ================================================================= the gun
        /// <summary>Barrel to: degrees left, degrees up. roll: the top of the gun tips to the soldier's right.</summary>
        static Quaternion Pointing(Vector2 to, float roll)
        {
            var z = -Way(to);
            var x = Vector3.Cross(Vector3.up, z).normalized;
            return Calc.FromAxes(x, Vector3.Cross(z, x), z) * Z(roll * Mathf.Deg2Rad);
        }

        Place PlaceGun(bool pistol, float aim, float sprint, float loading)
        {
            var hold = pistol ? gun.palm : stock.butt;
            var look = X(-shownPitch);
            // each pose: where the hold point is, and how the gun is turned
            var where = OnChest(Mine(pistol ? pistolCarry : carryAt));
            var turned = chest * Pointing(pistol ? pistolCarryTo : carryTo, pistol ? 0f : -12f);
            var aimed = look * Pointing(Vector2.zero, 0f);
            Vector3 aimAt;
            if (pistol)
            {
                // the sights are straight in front of the eye, as far away as the arm goes
                aimAt = EyeNow() + look * new Vector3(0, hold.y - gun.eye.y, 0);
                var forward = look * ahead;
                var wrist = aimAt + aimed * (Grips.Get(gunId, "R").wrist.at - hold);
                var from = wrist - OnChest(Rest("upperarm01.R"));
                var b = Vector3.Dot(from, forward);
                var most = arms[1].arm.Longest * PistolReach;
                aimAt += forward * (Mathf.Sqrt(Mathf.Max(b * b - from.sqrMagnitude + most * most, 0f)) - b);
            }
            else
            {
                // guns with a long reach sit further back, past the shoulder, so the left hand gets there
                var reach = hold.z - Grips.Get(gunId, "L").wrist.at.z;
                where -= chest * Way(carryTo) * Mathf.Clamp(reach - 0.52f, 0f, 0.14f);
                where = Vector3.Lerp(where, OnChest(Mine(sprintAt)), sprint);
                turned = Quaternion.Slerp(turned, chest * Pointing(sprintTo, -8f), sprint);
                // looking up, the chest leans back into the stock, so it moves out a little
                aimAt = OnChest(Mine(pocket)) + aimed * (stock.fit + new Vector3(0, 0, -0.06f * Mathf.Max(shownPitch, 0f)));
            }
            var shells = gun.stats.LoadsShells;
            var loadAt = OnChest(Mine(shells ? shellsAt : pistol ? pistolReload : reloadAt));
            var loads = chest * (shells ? Pointing(shellsTo, ShellsRoll) : Pointing(reloadTo, 14f));
            where = Vector3.Lerp(Vector3.Lerp(where, aimAt, aim), loadAt, loading);
            turned = Quaternion.Slerp(Quaternion.Slerp(turned, aimed, aim), loads, loading);
            if (atEase && !pistol)
                HoldAtEase(out where, out turned);
            // a new gun comes up from the hip
            var down = 1f - Calc.Ease(raise01);
            where += new Vector3(0, -0.16f, -0.02f) * down;
            turned *= X(-0.7f * down);
            // recoil
            turned *= X(0.05f * kick * (pistol ? 2.2f : 1f));
            where += turned * new Vector3(0, 0, pistol ? 0.03f : 0.014f) * kick;
            return new Place(where - turned * hold, turned);
        }

        static readonly Vector3 AimElbow = new Vector3(-1f, -0.6f, -0.2f);
        const float AimWrist = 0.5f;               // radians: aiming, the gun hand turns about its knuckles this far, so the wrist bends less
        static readonly Vector3 CarryElbow = new Vector3(-0.30f, -1f, -0.75f);
        const float CarryWrist = 0.6f;             // radians
        internal const float BareCurlFront = 1.2f, BareCloseFront = 0.010f;
        internal const float BareCurlPistol = 1.6f;         // on a pistol, for the smallest hand: as tight as any, now that its fingers are their real length
        internal const float BareCurl = 1.6f, BareClose = 0.02f;            // hands without gloves close further and sit closer, see ArmBones
        const float NeckMost = 0.14f;               // how far the neck bends to the sights, in radians: more than this and a bare neck looks stretched
        const float GunToEye = 0.22f;               // the gun comes the rest of the way, at most this far

        Vector3 EyeNow() => OnChest(Rest("neck01")) + X(-shownPitch * 0.6f) * (eye - Rest("neck01"));

        /// <summary>
        /// Bends the neck until the right eye is behind the sights. If the neck can't get all the way, the gun is brought up
        /// the last bit. Returns the gun, moved.
        /// </summary>
        Place PoseHead(Place g, float aim, float loading, bool longGun)
        {
            var toHead = From("neck01", "head");
            var toEye = eye - Rest("head");
            var neck = OnChest(Rest("neck01"));
            var weld = longGun ? aim * (1f - loading) : 0f;
            var down = Mathf.Lerp(0f, 0.22f, loading) + 0.05f * Calc.Ease(sprint01);
            // with nothing to do, the soldier keeps glancing around a little
            var glance = (0.10f * Mathf.Sin(time * 0.53f) + 0.06f * Mathf.Sin(time * 1.27f)) * (1f - aim) * (1f - loading) * (1f - Calc.Ease(move01));
            var head = Y(0.10f * loading + glance) * X(-shownPitch * 0.95f + down + 0.12f * weld) * Z(0.13f * weld);
            if (bandage >= 0f)                      // eyes on the arm
                head *= X(0.45f * BandageMoves.InHands(bandage));
            // too weak to hold it up, but they look where they're going
            head *= X((0.62f + 0.04f * Mathf.Sin(time * 2.6f)) * Calc.Ease(crawl01));
            var half = Quaternion.Slerp(chest, head, 0.5f);
            var bend = half;
            if (weld > 0f)
            {
                // the cheek rests beside the stock, so the eye ends up a touch left of the sights
                var sight = g * (gun.eye - new Vector3(stock.fit.x, 0, 0));
                var forward = g.turn * -ahead;
                Vector3 Miss()
                {
                    var miss = sight - (neck + bend * toHead + head * toEye);
                    return miss - forward * Vector3.Dot(miss, forward);
                }
                for (var again = 0; again < 3; again++)
                {
                    var lever = bend * toHead;
                    var by = Vector3.Cross(lever, Miss()) / lever.sqrMagnitude;
                    if (by.magnitude >= 0.0001f)
                        bend = Calc.About(by.normalized, Mathf.Min(by.magnitude, 0.3f)) * bend;
                    var fromChest = Quaternion.Inverse(chest) * bend;
                    var angle = Quaternion.Angle(Quaternion.identity, fromChest) * Mathf.Deg2Rad;
                    if (angle > NeckMost)
                        bend = chest * Quaternion.Slerp(Quaternion.identity, fromChest, NeckMost / angle);
                }
                bend = Quaternion.Slerp(half, bend, weld);
                g = g.Moved(-Vector3.ClampMagnitude(Miss(), GunToEye) * weld);
            }
            for (var i = 0; i < 3; i++)
            {
                Put(neckBones[i], bend, neck);
                neck += bend * From(neckBones[i], neckBones[i + 1]);
            }
            Put("head", head, neck);
            return g;
        }

        // ================================================================= arms
        void PoseArms(Place g, bool pistol, float sprint, float loading, Vector3 mix)
        {
            arms[1].TriggerOn(gunId);
            if (arms[1].curl != 1f)
                arms[1].curl = pistol ? Mathf.Lerp(BareCurlPistol, BareCurl, arms[1].Big) : BareCurl;
            var left = Grips.Get(gunId, "L");
            var right = Grips.Get(gunId, "R");
            var aim = Calc.Ease(aim01);
            var move = Calc.Ease(move01);
            if (pistol)                     // the left arm just hangs, or swings as you walk
            {
                var hangs = new Hand(Swing(0, mix, move), Grips.Open(left.fingers, 0.45f));
                var up = aim * (1f - sprint);
                if (up > 0f)
                    hangs = Grips.Blend(hangs, Fist(), up);
                left = new Hand(g.Inverse() * hangs.wrist, hangs.fingers);
            }
            if (reload >= 0f)
            {
                var from = g.Inverse() * OnChest(Mine(gun.hasPump ? shellBelt : pouch));
                ReloadMoves.At(reloadPose, gunId, left, gun.magWay, reload, empty, from);
                var pumpBack = reloadPose.pump * ShellReload.Pump;
                left = reloadPose.left;
                right = reloadPose.right;
                gun.MoveParts(reloadPose.mag, reloadPose.magSeen, !empty || reload >= ReloadMoves.Drop, gun.hasPump ? pumpBack * 0.8f : reloadPose.bolt, pumpBack, reloadPose);
            }
            else if (gun.hasPump)
            {
                var pumpBack = Calc.Bump(pump, 0.12f, 0.62f) * ShellReload.Pump;
                left = left.Moved(new Vector3(0, 0, pumpBack));
                gun.MoveParts(Vector3.zero, true, true, pumpBack * 0.8f, pumpBack, null);
            }
            else
            {
                var locked = empty ? ReloadMoves.LockedBack(gunId) : 0f;
                gun.MoveParts(Vector3.zero, true, !empty, locked > 0f ? locked : BoltKick * Mathf.Clamp01(kick), 0f, null);
            }

            var wl = new Hand(g * left.wrist, left.fingers);
            var wr = new Hand(g * right.wrist, right.fingers);
            if (!pistol && reload < 0f)
            {
                // carried low, the gun hand relaxes: it turns about its knuckles until the wrist is lower, in line with the forearm
                var ease = (1f - sprint) * (1f - loading) * Mathf.Lerp(CarryWrist, AimWrist, aim);
                if (ease > 0f)
                {
                    var knuckle = wr.wrist.at + wr.wrist.turn * Quaternion.Inverse(arms[1].arm.rests[4].turn) * arms[1].fingersTo;
                    var about = Vector3.Cross(wr.wrist.at - knuckle, Vector3.up);
                    if (about.sqrMagnitude > 1e-8f)
                    {
                        var turn = Calc.About(about.normalized, -ease);
                        wr.wrist = new Place(knuckle + turn * (wr.wrist.at - knuckle), turn * wr.wrist.turn);
                    }
                }
            }
            var oneHand = !pistol ? 0f : atEase ? 1f : sprint;      // pistols: run with the gun arm swinging too
            if (oneHand > 0f)
            {
                // the gun hand points the barrel ahead and down
                var swings = Swing(1, mix, move);
                var held = (atEase ? PistolAtEase(swings, mix) : chest * Pointing(new Vector2(8f, -42f), 0f)) * right.wrist.turn;
                wr.wrist = Place.Between(wr.wrist, new Place(swings.at, held), oneHand);
                if (atEase && sprint > 0f)
                    wr.wrist = Place.Between(wr.wrist, PistolRuns(right.wrist), sprint);
                g = wr.wrist * right.wrist.Inverse();
            }

            // something in the left hand: the same moves as in first person, from the eyes
            var eyes = new Place(EyeNow(), X(-shownPitch) * Y(Mathf.PI));
            var handBusy = reload >= 0f ? Mathf.Sin(Mathf.Clamp01(reload) * Mathf.PI) : 0f;
            if (knife >= 0f)
            {
                // your own arms can stretch where nobody sees it, a soldier's can't: bring the knife within reach
                var fist = Grips.Get("knife", "L");
                var at = eyes * KnifeMoves.At(knife, stabbing);
                var hand = at * fist.wrist.at;
                var from = Shoulder(0, hand);
                at = at.Moved(-(hand - from).normalized * Mathf.Max(0f, Vector3.Distance(hand, from) - arms[0].arm.Longest * 0.97f));
                var k = KnifeMoves.InHand(knife, stabbing);
                Axes.Put(Thing("knife"), at);
                wl = Grips.Blend(wl, new Hand(at * fist.wrist, fist.fingers), k);
                handBusy = Mathf.Max(handBusy, k);
            }
            if (plate >= 0f)
            {
                var with = LeftHand.Plate(plate, out var at, out var k, out _);
                Hold("plate", eyes * at, with, k, ref wl);
                handBusy = Mathf.Max(handBusy, Mathf.Sin(Mathf.Clamp01(plate) * Mathf.PI));
            }
            if (inject >= 0f)
            {
                stim ??= new StimMoves.Model(space, Layers.World);
                var with = StimMoves.Hold(inject);
                var from = eyes.Moved(StimMoves.ToThigh(inject));
                var hand = from * with.wrist.at;
                var joint = Shoulder(0, hand);
                // it never leaves the hand, however short the arm is
                from = from.Moved(-(hand - joint).normalized * Mathf.Max(0f, Vector3.Distance(hand, joint) - arms[0].arm.Longest * 0.97f));
                stim.Show(inject, from);
                wl = Grips.Blend(wl, new Hand(from * with.wrist, with.fingers), StimMoves.InHand(inject));
                handBusy = Mathf.Max(handBusy, Mathf.Sin(Mathf.Clamp01(inject) * Mathf.PI));
            }

            var elbowR = Vector3.Lerp(new Vector3(-0.62f, -1f, -0.15f), new Vector3(-0.75f, -0.75f, -0.55f), pistol ? 0f : sprint);
            if (!pistol)                    // carried low, the elbow hangs back beside the ribs: out to the side it cocks the wrist up
            {
                elbowR = Vector3.Lerp(elbowR, CarryElbow, (1f - aim) * (1f - sprint) * (1f - loading));
                // aiming, it's back and out: straight below the hand, the forearm meets the hand at a right angle
                elbowR = Vector3.Lerp(elbowR, AimElbow, aim * (1f - sprint) * (1f - loading));
            }
            var elbowL = Vector3.Lerp(new Vector3(0.45f, -1f, -0.05f), new Vector3(0.7f, -0.9f, -0.15f), Mathf.Max(sprint, loading));
            if (pistol)                     // held low, the elbow stays back beside the ribs
            {
                elbowR = Vector3.Lerp(elbowR, new Vector3(-0.30f, -0.5f, -1f), (1f - aim) * (1f - loading));
                elbowR = Vector3.Lerp(elbowR, new Vector3(-0.35f, -0.4f, -1f), oneHand);
                var loose = Vector3.Lerp(new Vector3(0.35f, -0.4f, -1f), new Vector3(0.8f, -0.9f, -0.3f), aim * (1f - sprint));
                elbowL = Vector3.Lerp(elbowL, loose, 1f - handBusy);
            }
            Reach(1, wr, chest * elbowR);
            if (!pistol && reload < 0f && plate < 0f && inject < 0f && knife < 0f)
            {
                // too far away on a long gun? the hand slides back along the handguard
                var from = Shoulder(0, wl.wrist.at);
                var slid = 0f;
                for (var again = 0; again < 4; again++)
                {
                    var by = Mathf.Clamp((Vector3.Distance(from, wl.wrist.at) - arms[0].arm.Longest * 0.97f) * 1.25f, 0f, HandSlide - slid);
                    wl = wl.Moved(g.turn * ahead * by);
                    slid += by;
                }
            }
            Reach(0, wl, chest * elbowL);
            gun.Hold(g * new Place(-gun.offset, Quaternion.identity));
        }

        /// <summary>Wrapping a bandage: what you see yourself do, a bit lower, in front of the chest.</summary>
        void PoseBandage(Vector3 mix, float move)
        {
            strip ??= new BandageMoves.Strip(space, Layers.World, look);
            var eyes = new Place(OnChest(eye + new Vector3(0, -0.20f, -0.09f)), chest * Y(Mathf.PI));
            var k = BandageMoves.InHands(bandage);
            var loose = Grips.Open(Grips.Get("knife", "L").fingers, 0.45f);
            Reach(0, Grips.Blend(new Hand(Swing(0, mix, move), loose), BandageMoves.Left(bandage, arms[0].arm, eyes), k), chest * new Vector3(0.6f, -1f, -0.1f));
            loose = Grips.Open(Grips.Get("knife", "R").fingers, 0.45f);
            Reach(1, Grips.Blend(new Hand(Swing(1, mix, move), loose), BandageMoves.Right(bandage, arms[0].arm, arms[1].arm, eyes, look), k), chest * new Vector3(-1f, -0.45f, 0.1f));
            if (k > 0.5f)
                strip.Show(bandage, arms[0].arm, eyes);
            else
                strip.Hide();
        }

        /// <summary>The left hand while a pistol is aimed: a fist resting on the vest.</summary>
        Hand Fist()
        {
            var rests = arms[0].arm.rests;
            var turn = Calc.Arc((rests[4].at - rests[2].at).normalized, (chest * fistForearm).normalized);
            return new Hand(new Place(OnChest(Mine(fistAt)), turn * rests[4].turn), Grips.Get("knife", "L").fingers);
        }

        Transform Thing(string what)
        {
            if (!things.TryGetValue(what, out var t))
                things[what] = t = LeftHand.Thing(what, space, Layers.World);
            return t;
        }

        void Hold(string what, Place at, Hand with, float k, ref Hand hand)
        {
            Axes.Put(Thing(what), at);
            hand = Grips.Blend(hand, new Hand(at * with.wrist, with.fingers), k);
        }

        bool Shown(string what)
        {
            var seen = false;
            if (what == "knife")
                return knife >= 0f && KnifeMoves.Seen(knife, stabbing);
            if (what == "plate")
                LeftHand.Plate(plate, out _, out _, out seen);
            return seen;
        }

        /// <summary>Where a shoulder joint is. It comes forward a little when the hand is far away.</summary>
        Vector3 Shoulder(int s, Vector3 hand)
        {
            var at = OnChest(Rest(upperArm[s]));
            var over = Vector3.Distance(at, hand) - arms[s].arm.Longest * 0.90f;
            return at + (hand - at).normalized * Mathf.Clamp(over, 0f, seat != null && seat.own ? GiveOwn : rope != null ? 0.09f : ShoulderGive);
        }

        void Reach(int s, Hand hand, Vector3 pole)
        {
            var joint = Shoulder(s, hand.wrist.at);
            // the collar bone follows the joint
            var collarAt = OnChest(Rest(collar[s]));
            var was = chest * From(collar[s], upperArm[s]);
            var turn = Calc.Arc(was.normalized, (joint - collarAt).normalized) * chest;
            Put(collar[s], turn, collarAt);
            Put(shoulderBone[s], turn, collarAt + turn * From(collar[s], shoulderBone[s]));
            arms[s].Reach(joint, hand, pole, true);
        }

        /// <summary>Where the wrist is on an arm that just swings, like the person in the recording.</summary>
        Place Swing(int s, Vector3 mix, float move)
        {
            var o = Out(s);
            var mirror = new Vector3(o, 1, 1);
            var at = phase + (s == 0 ? 0f : 0.5f);
            var arm = arms[s].arm;
            Vector3 Swings(System.Func<MovesFile.Gait, float[]> what) => Vector3.Scale(Vector3.Lerp(Moves.Get(what, at, mix), runs01 > 0.001f ? Moves.Get(Moves.Runs, what, at, mix) : Vector3.zero, runs01), mirror);
            var up = Vector3.Lerp(Swings(g => g.upper), new Vector3(0.22f * o, -1f, 0.05f), 1f - move).normalized;
            var fore = Vector3.Lerp(Swings(g => g.fore), new Vector3(0.10f * o, -1f, 0.35f), 1f - move).normalized;
            up.x = o * Mathf.Max(up.x * o, 0.24f);              // clear of the vest
            fore.x = o * Mathf.Max(fore.x * o, -0.10f);
            var half = Quaternion.Slerp(chest, Quaternion.identity, 0.5f);
            var hand = OnChest(Rest(upperArm[s])) + half * (up.normalized * arm.upper + fore.normalized * arm.fore);
            // the hand carries on in line with the forearm, thumb up
            var turn = Calc.Arc((arm.rests[4].at - arm.rests[2].at).normalized, (half * fore).normalized);
            return new Place(hand, turn * arm.rests[4].turn);
        }

        void FreeArm(int s, Vector3 mix, float move)
        {
            var o = Out(s);
            var hand = Swing(s, mix, move);
            var pole = chest * new Vector3(0.35f * o, -0.4f, -1f);
            var fingers = straight;
            if (givenUp > 0f)
                (hand, fingers) = GiveUp(s, new Hand(hand, straight), ref pole, move);
            var crawl = Calc.Ease(crawl01);
            if (crawl > 0f)
            {
                hand = Place.Between(hand, OnFloor(s, move), crawl);
                pole = Vector3.Lerp(pole, new Vector3(0.45f * o, 0.1f, -1f), crawl);
            }
            Reach(s, new Hand(hand, fingers), pole);
        }

        // ================================================================= on hands and knees
        const float CrawlStride = 0.62f;            // metres for a left and a right step
        const float CrawlSwing = 0.13f;             // how far a knee or a hand goes ahead of the middle, and behind it
        const float KneeHigh = 0.075f, WristHigh = 0.085f;          // above the floor, with trousers and gloves around the bones

        /// <summary>Where a knee or a hand is in its step: z along the way (-1..1), y how far it's lifted (0..1). The right knee goes with the left hand.</summary>
        Vector3 CrawlStep(int s, bool hand, float move)
        {
            const float Down = 0.64f;               // the part of the step it carries weight
            var at = Mathf.Repeat(phase + ((s == 0) == hand ? 0.5f : 0f), 1f);
            var k = (at - Down) / (1f - Down);
            var step = at < Down ? new Vector3(0, 0, 1f - 2f * at / Down) : new Vector3(0, Mathf.Sin(k * Mathf.PI), Mathf.Lerp(-1f, 1f, Calc.Ease(k)));
            return step * move;
        }

        Vector3 CrawlHip(float move, float breath)
        {
            var thighs = Span("upperleg01.L", "lowerleg01.L");
            var sway = Mathf.Sin(phase * Calc.Tau) * move;
            return new Vector3(0.018f * sway, KneeHigh + thighs * 0.965f + 0.004f * breath, -0.27f);
        }

        /// <summary>The back is nearly level: as steep as it takes for the arms to reach the floor.</summary>
        Quaternion CrawlBack(float move, float side)
        {
            var arm = arms[0].arm.Longest * 0.93f + WristHigh;
            var up = arm - CrawlHip(0f, 0f).y;
            var back = Vector3.Distance(HipMiddle, (Rest("upperarm01.L") + Rest("upperarm01.R")) * 0.5f);
            var sway = Mathf.Sin(phase * Calc.Tau) * move;
            return Y(0.07f * side * sway) * X(Mathf.Acos(Mathf.Clamp(up / back, -0.3f, 0.6f)) + 0.012f * Mathf.Sin(time * 2.6f)) * Y(0.06f * side * sway);
        }

        FootPose CrawlFoot(int s, float move)
        {
            var step = CrawlStep(s, false, move);
            var knee = new Vector3(Out(s) * 0.115f, KneeHigh + 0.03f * step.y, CrawlHip(0f, 0f).z + 0.02f) + Y(line) * new Vector3(0, 0, step.z * CrawlSwing);
            return new FootPose { at = knee + new Vector3(Out(s) * 0.015f, 0.055f, -Span("lowerleg01.L", "foot.L") * 0.98f), heel = 98f, yaw = 0f };
        }

        static FootPose Blend(FootPose a, FootPose b, float k) => new FootPose { at = Vector3.Lerp(a.at, b.at, k), heel = Mathf.Lerp(a.heel, b.heel, k), yaw = Calc.Swing(a.yaw, b.yaw, k), knee = a.knee * (1f - k) };

        /// <summary>A hand flat on the floor under its shoulder, fingers ahead and a little outwards.</summary>
        Place OnFloor(int s, float move)
        {
            var o = Out(s);
            var step = CrawlStep(s, true, move);
            var under = OnChest(Rest(upperArm[s]));
            var at = new Vector3(under.x + 0.03f * o, WristHigh + 0.06f * step.y, under.z + 0.02f) + Y(line) * new Vector3(0, 0, step.z * CrawlSwing);
            var side = s == 0 ? ".L" : ".R";
            var wrist = arms[s].arm.rests[4];
            var fingers = (Rest("finger3-1" + side) - wrist.at).normalized;
            var across = Rest("finger2-1" + side) - Rest("finger5-1" + side);       // from the little finger to the first one: towards the middle here
            var was = ArmIK.Frame(fingers, across);
            var now = ArmIK.Frame(Y(0.22f * o) * new Vector3(0, -0.12f - 0.5f * step.y, 1f), new Vector3(-o, 0, 0));
            return new Place(at, now * Quaternion.Inverse(was) * wrist.turn);
        }

        // ================================================================= hands up
        /// <summary>Hands up: elbows out at shoulder height, open hands beside the head with the palms to the front. Not quite the same on both sides.</summary>
        Place Raised(int s)
        {
            var o = Out(s);
            var fingers = chest * new Vector3(0.13f * o, 1f, s == 0 ? 0.10f : 0.16f);
            var across = chest * new Vector3(-o, 0.04f, 0.22f);
            return new Place(OnChest(new Vector3(0.36f * o, s == 0 ? 1.70f : 1.685f, 0.12f)), SurrenderMoves.Turn(arms[s], fingers, across));
        }

        /// <summary>One hand on its way up from where it was, see SurrenderMoves. pole: where the elbow points.</summary>
        (Place, Quaternion[]) GiveUp(int s, Hand from, ref Vector3 pole, float move)
        {
            var pistol = stock == null;
            var k = SurrenderMoves.Rise(givenUp, s, pistol);
            var sway = SurrenderMoves.Sway(givenUp, s, pistol, time, move);
            var to = Raised(s);
            var hand = Place.Between(from.wrist, to, k);
            hand.at += chest * new Vector3(sway.x * Out(s), sway.y, sway.z);
            pole = Vector3.Lerp(pole, chest * new Vector3(Out(s), -0.7f, -0.25f), k);
            return (hand, Grips.Open(from.fingers, SurrenderMoves.Open(givenUp, s, pistol)));
        }

        /// <summary>
        /// With a gun: the left hand lets go and comes up, the right one takes a long gun up over the shoulder, where it slides onto the
        /// back, or puts a pistol on the hip. Then it comes up too.
        /// </summary>
        void PoseGivingUp(Place g, bool pistol, Vector3 mix, float move)
        {
            var left = Grips.Get(gunId, "L");
            var right = Grips.Get(gunId, "R");
            var away = SurrenderMoves.GunAway(givenUp);
            // the first bit of the way: from how it was carried to in front of the chest
            Place Gun(float k) => Place.Between(g, GunOnBack(k), Calc.Smooth(0f, 0.3f, k));
            var with = Gun(Mathf.Min(away, SurrenderMoves.LetsGo(pistol)));
            var poleR = chest * new Vector3(-0.62f, -1f, -0.15f);
            var (wr, fingersR) = GiveUp(1, new Hand(with * right.wrist, right.fingers), ref poleR, move);
            Reach(1, new Hand(wr, fingersR), poleR);
            var was = pistol ? new Hand(Swing(0, mix, move), Grips.Open(left.fingers, 0.45f)) : new Hand(g * left.wrist, left.fingers);
            if (!pistol)
                was = was.Moved(g.turn * ahead * Mathf.Clamp((Vector3.Distance(Shoulder(0, was.wrist.at), was.wrist.at) - arms[0].arm.Longest * 0.97f) * 1.25f, 0f, HandSlide));
            var poleL = chest * new Vector3(0.45f, -1f, -0.05f);
            var (wl, fingersL) = GiveUp(0, was, ref poleL, move);
            Reach(0, new Hand(wl, fingersL), poleL);
            gun.MoveParts(Vector3.zero, true, true, 0f, 0f, null);
            gun.Hold(Gun(away) * new Place(-gun.offset, Quaternion.identity));
        }

        // ================================================================= one leg
        Vector3 HipMiddle => (Rest("upperleg01.L") + Rest("upperleg01.R")) * 0.5f;

        Vector3 HipJoint(int s, Vector3 hip, Quaternion pelvis) => hip + pelvis * (Rest(thigh[s]) - HipMiddle);

        /// <summary>The ankle, lifted so that neither the toes nor the heel go into the floor.</summary>
        Place Ankle(int s, FootPose foot)
        {
            var rest = Rest(footBone[s]);
            var turn = Y(foot.yaw) * X(foot.heel * Mathf.Deg2Rad);
            var ball = Rest(ballBone[s]) - rest;
            var p = foot.at;
            p.y = Mathf.Max(p.y, rest.y + ball.y - (turn * ball).y, -(turn * new Vector3(0, -rest.y, -0.06f)).y);
            return new Place(p, turn);
        }

        /// <summary>How far the hips have to come down for this leg to reach the floor.</summary>
        float TooFar(int s, Vector3 hip, Quaternion pelvis, FootPose foot, float length)
        {
            var from = HipJoint(s, hip, pelvis);
            var ankle = Ankle(s, foot).at;
            var most = leg * length;
            var flat = new Vector2(ankle.x - from.x, ankle.z - from.z).sqrMagnitude;
            return Mathf.Max(0f, from.y - ankle.y - Mathf.Sqrt(Mathf.Max(most * most - flat, 0.01f)));
        }

        void Leg(int s, Quaternion pelvis, Vector3 hip, FootPose foot)
        {
            var from = HipJoint(s, hip, pelvis);
            var a = Ankle(s, foot);
            var l1 = Span(thigh[s], shin[s]);
            var l2 = Span(shin[s], footBone[s]);
            var to = a.at - from;
            var d = Mathf.Clamp(to.magnitude, Mathf.Abs(l1 - l2) + 0.02f, (l1 + l2) * 0.998f);
            var u = to.normalized;
            var ankle = from + u * d;
            // knees go forward, between where the hips face and where the toes point
            var pole = pelvis * new Vector3(Out(s) * 0.10f, 0.1f, 1f) + Y(foot.yaw) * new Vector3(Out(s) * 0.05f, 0, 1f);
            if (foot.knee.sqrMagnitude > 1e-6f)     // running: the knee goes where the animation's does
                pole = Vector3.Lerp(pole.normalized, foot.knee.normalized, Mathf.Min(foot.knee.magnitude, 1f));
            if (s == 1 && crouch > 0f)
                pole = Vector3.Lerp(pole, pelvis * new Vector3(-0.25f, -0.75f, 1f), crouch * (1f - Calc.Ease(move01)));
            if (rope != null)
                pole = Vector3.Lerp(new Vector3(Out(s) * 0.25f, 0.35f, 1f), new Vector3(Out(s) * 0.22f, 1f, 0.2f), rope.inside);
            pole = seat != null || chair != null ? new Vector3(Out(s) * 0.22f, 1f, 0.2f) : Vector3.Lerp(pole, new Vector3(Out(s) * 0.05f, -1f, 0.7f), Calc.Ease(crawl01));
            var bent = (pole - u * Vector3.Dot(pole, u)).normalized;
            var ca = Mathf.Clamp((l1 * l1 + d * d - l2 * l2) / (2f * l1 * d), -1f, 1f);
            var knee = from + (u * ca + bent * Mathf.Sqrt(1f - ca * ca)) * l1;
            var hinge = Vector3.Cross(bent, u);
            var up = ArmIK.Frame(knee - from, hinge) * Quaternion.Inverse(ArmIK.Frame(From(thigh[s], shin[s]), Vector3.right));
            var low = ArmIK.Frame(ankle - knee, hinge) * Quaternion.Inverse(ArmIK.Frame(From(shin[s], footBone[s]), Vector3.right));
            Put(thigh[s], up, from);
            Put(thighLow[s], up, from + up * From(thigh[s], thighLow[s]));
            Put(shin[s], low, knee);
            Put(shinLow[s], low, knee + low * From(shin[s], shinLow[s]));
            Put(footBone[s], a.turn, ankle);
            // the toes stay flat when the heel lifts
            var flat = Calc.About(a.turn * Vector3.right, -Mathf.Clamp(foot.heel, 0f, 55f) * Mathf.Deg2Rad * 0.7f) * a.turn;
            for (var toe = 0; toe < 5; toe++)
            {
                var name = toes[toe][s];
                Put(name, flat, ankle + a.turn * From(footBone[s], name));
            }
        }
    }
}
