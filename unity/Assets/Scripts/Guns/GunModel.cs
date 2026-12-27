using System.Collections.Generic;
using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// A gun you can hold: the model from Resources/Guns, its moving parts, its sight and its muzzle flash.
    /// Every gun file carries markers: Grip_R (right palm), Grip_L (support hand), Eye (where your eye goes
    /// when aiming), Attach_Muzzle and Trigger.
    /// </summary>
    public class GunModel
    {
        // where a gun sits when you're not aiming, seen from the eyes
        static readonly Vector3 hipLong = new Vector3(0.125f, -0.13f, -0.22f);
        public static readonly Vector3 HipPistol = new Vector3(0.17f, -0.10f, -0.46f);
        static readonly Vector3 gripPoint = new Vector3(0, -0.07f, 0.03f);      // where the right palm is, inside the gun's own object
        const float FlashSize = 0.12f;          // muzzle flash from the hip, in metres
        const float FlashFar = 0.20f;           // on a gun somebody else is holding
        const float FlashAimMost = 0.45f;       // and how much of that is left while aiming, at most
        const float ShoveFull = 0.045f;         // the recoil that counts as one full shove
        const float ShoveGlass = 0.25f;         // most of the way from sight glass to eye that one aimed shot may use up
        const float ShoveGlassMost = 0.4f;      // and the most that any number of shots together may use up

        public Weapon stats { get; private set; }
        public int level;                       // times it has been through the Temper Press
        public bool loan;                       // lent to you while the press has your only gun
        public readonly GameObject root;
        public readonly Vector3 hip, aim;       // where it is held
        public readonly Vector3 offset;         // the model inside the root
        public readonly Vector3 palm, eye;      // the right palm, and where the eye goes, in the model
        public readonly Vector3 gripL;          // the left hand on the handguard
        public readonly Vector3 magWay;         // which way the magazine comes out
        public readonly float slideAim;         // how far one full shove slides it back while aiming...
        public readonly float slideMost;        // ...and the most it may slide then
        public readonly Transform muzzle;
        public readonly Transform mag;
        public readonly bool hasPump;
        public readonly Vector3 lens;           // middle of the sight glass, in the root
        public readonly float lensRadius;       // 0 without a scope

        // while you play
        public int inMag, reserve;
        public Vector3 heldAt, heldTurn;
        public float sprint;

        readonly Transform model, bolt, pump, lifter, rounds, shell, flash;
        readonly Vector3 magHome, boltHome, pumpHome;
        readonly float flashAim;

        /// <param name="layer">Layers.Gun for your own, Layers.World for a gun somebody else is holding</param>
        public GunModel(Weapon stats, Transform parent, int layer = Layers.Gun)
        {
            this.stats = stats;
            root = new GameObject(stats.id);
            root.transform.SetParent(parent, false);
            var instance = Object.Instantiate(Resources.Load<GameObject>("Guns/" + stats.id), root.transform, false);
            model = instance.transform;
            var parts = new Dictionary<string, Transform>();
            foreach (var t in instance.GetComponentsInChildren<Transform>(true))
                parts[t.name] = t;

            Vector3 Marker(string name) => parts.TryGetValue(name, out var t) ? Axes.Read(t, model).at : Vector3.zero;
            Transform Part(string name, out Vector3 home)
            {
                parts.TryGetValue(name, out var t);
                home = t ? Axes.Flip(t.localPosition) : Vector3.zero;
                return t;
            }

            palm = Marker("Grip_R");
            eye = Marker("Eye");
            gripL = Marker("Grip_L");
            offset = gripPoint - palm;
            model.localPosition = Axes.Flip(offset);
            mag = Part("Mag", out magHome);
            bolt = Part("Bolt", out boltHome);
            pump = Part("Pump", out pumpHome);
            hasPump = pump;
            lifter = Part("Lifter", out _);
            rounds = Part("Rounds", out _);
            magWay = ReloadMoves.MagInGrip(stats.id) ? -(Axes.Read(parts["Grip_R"], model).turn * Vector3.up) : Vector3.down;

            // Long guns are held in close, so only a short piece of your left arm shows. Guns with a short handguard
            // sit a little further out, and guns with a tall scope a little lower, so neither blocks the view.
            var reach = palm.z - Marker("Grip_L").z;
            hip = stats.OneHanded ? HipPistol
                : hipLong - new Vector3(0, Mathf.Max(eye.y - palm.y - 0.15f, 0f), Mathf.Max(0.33f - reach, 0f) * 0.45f);
            aim = new Vector3(0, -(eye.y + offset.y), -(eye.z + offset.z));

            // a sniper scope sits very close to the eye, so those get less room to slide back while aiming
            slideAim = 0.085f * 0.5f;
            slideMost = 10f;
            if (parts.TryGetValue("Lens", out var glass))
            {
                var place = Marker("Lens");
                if (stats.scope)
                {
                    lens = place + offset;
                    lensRadius = glass.localScale.x;
                }
                else if (glass.TryGetComponent<Renderer>(out var pane))
                {
                    pane.sharedMaterial = Looks.RedDot(stats.ring);
                    pane.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    place = Axes.Flip(model.InverseTransformPoint(pane.bounds.center));
                }
                var room = eye.z - place.z;
                slideMost = room * ShoveGlassMost;
                slideAim = Mathf.Min(slideAim, room * ShoveGlass * ShoveFull / stats.recoil);
            }

            if (layer != Layers.Gun)
                Far.Gun(root, model, "Guns/" + stats.id);
            muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(root.transform, false);
            muzzle.localPosition = Axes.Flip(Marker("Attach_Muzzle") + offset);
            flash = Looks.Quad("Flash", Looks.Flash, muzzle).transform;
            flash.localPosition = Axes.Flip(new Vector3(0, 0, -0.01f));     // just in front of the barrel, so the gun covers the middle of it
            // while aiming, the flash has to fit under the line you look along
            var underSight = Mathf.Max(eye.y - Marker("Attach_Muzzle").y, 0f) * 0.8f;
            flashAim = Mathf.Clamp(underSight * 2f / FlashSize, 0.05f, FlashAimMost);

            if (hasPump)
                shell = MakeShell(model);
            Layers.Set(root, layer);
            ShowFlash(false, 0f);
            Fill();
            root.SetActive(false);
        }

        /// <summary>Make it the gun of this level, full of ammunition.</summary>
        public void SetLevel(int to)
        {
            level = to;
            stats = WeaponData.Upgraded(stats.id, to);
            Looks.Temper(model.gameObject, stats.look);
            Fill();
        }

        public void Fill()
        {
            inMag = stats.mag;
            reserve = stats.reserve;
        }

        /// <summary>Hold it here (seen from the eyes).</summary>
        public Place Hold(Place at)
        {
            Axes.Put(root.transform, at);
            return at * new Place(offset, Quaternion.identity);         // where the model itself ends up
        }

        public void ShowFlash(bool on, float aiming)
        {
            flash.gameObject.SetActive(on);
            if (!on)
                return;
            flash.localRotation = Quaternion.Euler(0, 0, Random.value * 360f);
            flash.localScale = Vector3.one * (FlashSize * Mathf.Lerp(1f, flashAim, aiming));
        }

        /// <summary>The flash of somebody else's gun, turned to whoever is looking.</summary>
        public void ShowFlash(bool on, Vector3 seenFrom)
        {
            if (on && !flash.gameObject.activeSelf)
            {
                flash.localScale = Vector3.one * FlashFar;
                flash.rotation = Quaternion.LookRotation(flash.position - seenFrom) * Quaternion.Euler(0, 0, Random.value * 360f);
            }
            flash.gameObject.SetActive(on);
        }

        /// <summary>Put the moving parts where they belong. magAt, boltBack and pumpBack: how far they have moved, in metres.</summary>
        public void MoveParts(Vector3 magAt, bool magSeen, bool roundsSeen, float boltBack, float pumpBack, ReloadPose reload)
        {
            if (mag)
            {
                mag.localPosition = Axes.Flip(magHome + magAt);
                mag.gameObject.SetActive(magSeen);
            }
            if (rounds)
                rounds.gameObject.SetActive(roundsSeen);
            if (bolt)
                bolt.localPosition = Axes.Flip(boltHome + new Vector3(0, 0, boltBack));
            if (pump)
                pump.localPosition = Axes.Flip(pumpHome + new Vector3(0, 0, pumpBack));
            if (lifter)
                Axes.Put(lifter, ShellReload.Lifter(reload?.lifter ?? 0f));
            if (shell)
            {
                var seen = reload != null && reload.shellSeen;
                shell.gameObject.SetActive(seen);
                if (seen)
                    Axes.Put(shell, reload.shell);
            }
        }

        /// <summary>
        /// A 12 gauge shell, nose along -z, its middle at the origin: red plastic with a folded nose, a brass head
        /// with its rim, and the primer.
        /// </summary>
        static Transform MakeShell(Transform parent)
        {
            var root = new GameObject("Shell").transform;
            root.SetParent(parent, false);
            var plastic = Looks.Solid(new Color(0.50f, 0.035f, 0.03f), 0f, 0.6f);
            var brass = Looks.Solid(new Color(0.80f, 0.60f, 0.27f), 1f, 0.7f);
            var half = ShellReload.ShellLength * 0.5f;
            void Tube(float from, float to, float front, float back, Material look)
            {
                var go = new GameObject("Part", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(root, false);
                go.GetComponent<MeshFilter>().sharedMesh = Shapes.Tube(from - half, to - half, front, back, 24);
                go.GetComponent<MeshRenderer>().sharedMaterial = look;
            }
            Tube(0f, 0.003f, 0.0086f, 0.0101f, plastic);
            Tube(0.003f, 0.043f, 0.0101f, 0.0102f, plastic);
            Tube(0.043f, 0.0568f, 0.0104f, 0.0104f, brass);
            Tube(0.0568f, 0.058f, 0.0111f, 0.0111f, brass);
            Tube(0.0579f, 0.0582f, 0.0029f, 0.0029f, Looks.Solid(new Color(0.62f, 0.55f, 0.45f), 1f, 0.65f));
            return root;
        }
    }
}
