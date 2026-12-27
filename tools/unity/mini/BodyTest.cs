// Your own body: at the wheel of every car, with its hands going around with the steering wheel, and at home with the gun across the chest.
using System;
using System.Linq;
using DeadSix;
using UnityEngine;
using UnityEngine.InputSystem;

static partial class Program
{
    static void HomeWith(params string[] cars)
    {
        FreshHome("body");
        Profile.Me.cars = cars;
        Profile.Me.kit.worn[0] = Stack.Loaded("m4");
        Profile.Me.Save();
        StartHome();
        if (!Controls.enabled)
            Click("Got it");
        Wait(0.3f);
    }

    static Transform BoneOf(Soldier s, string name) => SoldierLooks.Bones(s.Model)[name];

    /// <summary>How far a hand is from the rim of the steering wheel: the middle of its closed fingers.</summary>
    static float OffRim(Soldier me, Car car, string side)
    {
        var fist = (BoneOf(me, "finger3-2" + side).position + BoneOf(me, "finger3-1" + side).position + BoneOf(me, "finger3-3" + side).position) / 3f;
        var wheel = Looks.Part(car.transform, "Steering");
        var p = wheel.InverseTransformPoint(fist);
        return Mathf.Sqrt(Mathf.Pow(new Vector2(p.x, p.y).magnitude - 0.185f, 2f) + p.z * p.z);
    }

    /// <summary>Where on the rim that is, in degrees. It must not change when the wheel turns.</summary>
    static float AngleOnRim(Soldier me, Car car, string side)
    {
        var p = Looks.Part(car.transform, "Steering").InverseTransformPoint(BoneOf(me, "finger3-2" + side).position);
        return Mathf.Atan2(p.y, p.x) * Mathf.Rad2Deg;
    }

    static void Body()
    {
        HomeWith("falke", "kaze", "hoshi");
        var p = Only<Player>();
        var body = OwnBody.Now;
        Expect(body && body.Me.Model.gameObject.activeInHierarchy, "at home you have a body");
        var neck = BoneOf(body.Me, "neck01");
        void Behind(string when)
        {
            var off = Quaternion.Inverse(p.transform.rotation) * (neck.position - p.view.transform.position);
            Expect(off.z < -0.05f && off.z > -0.2f && off.y < 0f, $"{when}: your eyes are ahead of the neck: {off}");
            Expect(Mathf.Abs(body.Me.transform.position.y - p.transform.position.y) < 0.02f, $"{when}: it stands on the ground");
        }
        Behind("standing");
        Expect(GameObject.Find("Sling"), "the gun hangs on its strap");
        var heads = body.Me.Model.GetComponentsInChildren<Renderer>(true).Where(r => r.enabled && r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly).ToArray();
        Expect(heads.Length > 0 && !heads.Any(r => r.name.StartsWith("part1") || r.name.StartsWith("stump")), "you don't see your own head from inside");
        Keyboard.current[Key.W].Set(true);
        for (var i = 0; i < 40; i++)
        {
            Mini.Frame(Frame);
            Behind("walking");
        }
        Keyboard.current[Key.W].Set(false);

        GoTo(DoorTo(HomeSpot.What.Garage), 1.2f);
        Press(Key.E);
        Wait(0.3f);
        foreach (var k in CarKind.All)
        {
            var car = CarOf(k.id);
            AtDoor(car);
            Press(Key.E);
            Wait(2f);
            Expect(Car.Mine == car && body.Me.ride == car && body.Me.Model.gameObject.activeInHierarchy, $"{k.id}: somebody sits at the wheel");
            Expect(!GameObject.Find("Sling"), $"{k.id}: without the gun");
            var seat = Looks.Part(car.transform, "Driver");
            var head = car.transform.InverseTransformPoint(BoneOf(body.Me, "head").position) - seat.localPosition;
            Expect(Mathf.Abs(head.x) < 0.03f && head.y < 0.12f && head.y > -0.12f && Mathf.Abs(head.z) < 0.3f, $"{k.id}: the head is where the driver's is: {head}");
            foreach (var side in new[] { ".L", ".R" })
                Expect(OffRim(body.Me, car, side) < 0.045f, $"{k.id}: hand {side} holds the wheel: {OffRim(body.Me, car, side)}");
            // all the way, both ways: the hands go around with the wheel, each at its own place on the rim
            float left = AngleOnRim(body.Me, car, ".L"), right = AngleOnRim(body.Me, car, ".R");
            foreach (var key in new[] { Key.D, Key.A })
            {
                Keyboard.current[key].Set(true);
                float off = 0f, slid = 0f, most = 0f;
                for (var i = 0; i < 90; i++)
                {
                    Mini.Frame(Frame);
                    off = Mathf.Max(off, OffRim(body.Me, car, ".L"), OffRim(body.Me, car, ".R"));
                    slid = Mathf.Max(slid, Mathf.Abs(Mathf.DeltaAngle(left, AngleOnRim(body.Me, car, ".L"))), Mathf.Abs(Mathf.DeltaAngle(right, AngleOnRim(body.Me, car, ".R"))));
                    most = Mathf.Max(most, Mathf.Abs(car.WheelAngle));
                }
                Keyboard.current[key].Set(false);
                Debug.Log($"{k.id} {key}: the wheel turns {most:0} degrees, the hands are at most {off * 100f:0.0} cm off the rim and {slid:0} degrees from their place on it");
                Expect(most > 90f && off < 0.05f && slid < 12f, $"{k.id} {key}: the hands turn with the wheel");
            }
            Wait(1.5f);
            Press(Key.E);
            Wait(1.8f);
            Expect(!Car.Mine && body.Me.Model.gameObject.activeInHierarchy && GameObject.Find("Sling"), $"{k.id}: out again, with the gun");
            Behind("out of the car");
        }
        Expect(UnityEngine.Object.FindObjectsByType<OwnBody>(FindObjectsInactive.Include).Length == 1, "only one body");
    }

    static void BodyPictures(string folder)
    {
        HomeWith("falke", "kaze", "hoshi");
        var p = Only<Player>();
        void At(string name, Vector3 from, Vector3 to, float fov = 45f) => UnityEngine.Picture.Write($"{folder}/{name}.json", from, to, fov);
        void Outside(string name, float side, float ahead)
        {
            var me = OwnBody.Now.Me.transform;
            At(name, me.TransformPoint(side, 1.45f, ahead), me.TransformPoint(0, 1.05f, 0), 48f);
        }
        // seen whole, for the pictures from outside
        void Whole(bool on)
        {
            foreach (var r in OwnBody.Now.Me.Model.GetComponentsInChildren<Renderer>(true))
                if (r.name.StartsWith("part"))
                    r.enabled = !on;
                else if (r is SkinnedMeshRenderer)
                    r.shadowCastingMode = on ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
        }
        p.move.Teleport(new Vector3(-1f, 0.05f, 0f), 100f);
        foreach (var gun in new[] { "m4", "ak47", "mp5", "m870", "svd", "barrett", "jericho" })
        {
            p.guns.Carry(gun);
            foreach (var (name, pitch) in new[] { ("ahead", 0f), ("down", -35f), ("feet", -70f), ("under", -88f) })
            {
                if (gun != "m4" && name is "feet" or "under")
                    continue;
                p.move.pitch = pitch;
                Wait(0.4f);
                UnityEngine.Picture.Write($"{folder}/home-{gun}-{name}.json");
            }
            Whole(true);
            Outside($"home-{gun}-front", 0.35f, 2.4f);
            if (gun == "m4")
            {
                Outside("home-m4-back", -0.9f, -2.1f);
                Outside("home-m4-right", 2.2f, 0.5f);
            }
            Whole(false);
        }
        p.guns.Carry("m4");
        p.move.pitch = 0f;
        Keyboard.current[Key.W].Set(true);
        Wait(0.35f);
        UnityEngine.Picture.Write($"{folder}/home-walk.json");
        Keyboard.current[Key.W].Set(false);
        GoTo(DoorTo(HomeSpot.What.Garage), 1.2f);
        Press(Key.E);
        Wait(0.3f);
        foreach (var k in CarKind.All)
        {
            var car = CarOf(k.id);
            AtDoor(car);
            Press(Key.E);
            Wait(2.2f);
            var c = car.transform;
            Looks.Part(c, "Far").gameObject.SetActive(false);              // both are drawn in these pictures
            At($"car-{k.id}-side", c.TransformPoint(-2.1f, 1.25f, 0.5f), c.TransformPoint(-0.3f, 0.95f, 0f), 40f);
            At($"car-{k.id}-front", c.TransformPoint(-0.9f, 1.5f, 3f), c.TransformPoint(-0.3f, 1f, 0f), 32f);
            var shut = Looks.Part(c, "Door_FL");
            shut.gameObject.SetActive(false);
            At($"car-{k.id}-open", c.TransformPoint(-1.7f, 1.05f, 0.15f), c.TransformPoint(-0.3f, 0.72f, 0.05f), 50f);
            shut.gameObject.SetActive(true);
            Press(Key.V);
            Wait(0.8f);
            UnityEngine.Picture.Write($"{folder}/car-{k.id}-seat.json");
            if (k.id == "falke")
            {
                Keyboard.current[Key.D].Set(true);
                foreach (var n in new[] { 1, 2, 3, 4 })
                {
                    Wait(0.12f);
                    UnityEngine.Picture.Write($"{folder}/car-falke-turn{n}.json");
                }
                Keyboard.current[Key.D].Set(false);
            }
            Press(Key.V);
            Wait(1f);
            Press(Key.E);
            Wait(1.8f);
        }
    }
}
