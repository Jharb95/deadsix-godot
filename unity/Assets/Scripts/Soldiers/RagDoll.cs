using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace DeadSix
{
    /// <summary>
    /// Lets a soldier or a zombie drop when they die: the physics engine moves a handful of solid body parts, tied together at the joints.
    /// They're knocked over backwards first, so they land on their back however they were moving. After a few seconds the pose is
    /// frozen, so the body can sink into the ground. The same numbers as the Godot version's zombie_ragdoll.gd.
    /// </summary>
    public class RagDoll : MonoBehaviour
    {
        const float Tip = 2.5f;                 // how fast it goes over backwards at first, in radians a second
        const float Push = 9f, PushTime = 0.5f; // keeps pushing the chest back, until it is falling by itself
        const float Stiff = 7f, Loose = 0.9f;   // the muscles let go little by little: how much the joints resist turning
        const float LetGo = 0.6f;               // seconds that takes
        const float MostTime = 4.6f;            // frozen after this, or sooner if it lies still

        /// <summary>One solid part. It sits on the bone at its joint, and everything that hangs on that bone goes along.</summary>
        class Part
        {
            public string bone, hangsOn, end;   // end: the bone it points at
            public string[] shapes;             // whose shapes it uses, see ZombieFile.Part
            public float mass;
            public float swing, twist;          // how far the joint bends and twists from the middle, in degrees
            public float forward, outward;      // where the middle is, away from the resting pose
            public float foldFrom, foldTo;      // for joints that only fold one way: + is folding
            public bool Folds => foldTo > 0f;
        }

        static readonly Part[] parts = Both(
            new Part { bone = "root", shapes = new[] { "root" }, mass = 14f },
            new Part { bone = "spine04", hangsOn = "root", end = "spine02", shapes = new[] { "spine04" }, mass = 9f, swing = 16f, twist = 12f },
            new Part { bone = "spine02", hangsOn = "spine04", end = "neck01", shapes = new[] { "spine01" }, mass = 17f, swing = 20f, twist = 16f },
            new Part { bone = "neck02", hangsOn = "spine02", end = "head", shapes = new[] { "head" }, mass = 5f, swing = 38f, twist = 35f },
            new Part { bone = "upperarm01*", hangsOn = "spine02", end = "lowerarm01*", shapes = new[] { "upperarm02*" }, mass = 2.6f, swing = 75f, twist = 45f, forward = 25f, outward = 10f },
            new Part { bone = "lowerarm01*", hangsOn = "upperarm01*", end = "wrist*", shapes = new[] { "lowerarm01*" }, mass = 2.2f, foldFrom = -38f, foldTo = 85f },
            new Part { bone = "upperleg01*", hangsOn = "root", end = "lowerleg01*", shapes = new[] { "upperleg02*" }, mass = 8f, swing = 48f, twist = 22f, forward = 32f, outward = 6f },
            new Part { bone = "lowerleg01*", hangsOn = "upperleg01*", end = "foot*", shapes = new[] { "lowerleg01*" }, mass = 4f, foldFrom = -4f, foldTo = 130f },
            new Part { bone = "foot*", hangsOn = "lowerleg01*", end = "toe2-1*", shapes = new[] { "foot*" }, mass = 1.4f, swing = 28f, twist = 12f });

        /// <summary>A star at the end of a name means there's one on the left and one on the right.</summary>
        static Part[] Both(params Part[] list)
        {
            var all = new List<Part>();
            foreach (var p in list)
            {
                if (!p.bone.EndsWith("*"))
                {
                    all.Add(p);
                    continue;
                }
                foreach (var side in new[] { ".L", ".R" })
                    all.Add(new Part
                    {
                        bone = p.bone.Replace("*", side), hangsOn = p.hangsOn.Replace("*", side), end = p.end.Replace("*", side),
                        shapes = Array.ConvertAll(p.shapes, x => x.Replace("*", side)), mass = p.mass, swing = p.swing, twist = p.twist,
                        forward = p.forward, outward = side == ".L" ? p.outward : -p.outward, foldFrom = p.foldFrom, foldTo = p.foldTo,
                    });
            }
            return all.ToArray();
        }

        readonly List<Rigidbody> bodies = new List<Rigidbody>();
        Rigidbody chest, head, hips;
        Vector3 backwards;
        float t;

        /// <summary>
        /// shapes, meshes: what bullets hit, for each body part. rest: how every bone is turned (locally) when the body isn't posed. moving: their speed. sideways: a shove to the
        /// side, from the shot. headShot: the head snaps back first.
        /// </summary>
        public static RagDoll Start(Transform model, ZombieFile.Part[] shapes, Mesh[] meshes, Dictionary<string, Transform> bones,
            Dictionary<Transform, Quaternion> rest, Vector3 moving, Vector3 sideways, bool headShot)
        {
            var doll = model.gameObject.AddComponent<RagDoll>();
            doll.Build(model, shapes, meshes, bones, rest);
            var facing = model.forward;
            var size = model.lossyScale.y;
            doll.backwards = -facing;
            var spin = Vector3.Cross(Vector3.up, -facing) * (Tip * Random.Range(0.9f, 1.2f)) + Vector3.up * Random.Range(-0.7f, 0.7f);
            foreach (var b in doll.bodies)
            {
                var arm = b.position - model.position;
                // the feet keep running while the chest is stopped short, so they go out from under it
                var low = Mathf.Clamp01(1f - arm.y / (1.1f * size));
                b.linearVelocity = Vector3.Cross(spin, arm) + moving * (low * 0.7f) + sideways * Mathf.Clamp(arm.y, 0f, 1.5f);
                b.angularVelocity = spin;
            }
            if (headShot)
            {
                doll.head.linearVelocity += doll.backwards * 2.5f;
                doll.head.angularVelocity *= 3f;
            }
            return doll;
        }

        void Build(Transform model, ZombieFile.Part[] shapes, Mesh[] meshes, Dictionary<string, Transform> bones, Dictionary<Transform, Quaternion> rest)
        {
            // A joint counts how far it bends from the pose it's made in. So it's made with every bone in the middle of what the
            // joint allows, and then the body gets the pose back that it died in.
            var pose = new Dictionary<Transform, (Vector3 at, Quaternion turn)>();
            foreach (var r in rest)
            {
                pose[r.Key] = (r.Key.localPosition, r.Key.localRotation);
                r.Key.localRotation = r.Value;
            }
            var made = new Dictionary<string, Rigidbody>();
            foreach (var p in parts)
            {
                var bone = bones[p.bone];
                var along = p.end == null ? Vector3.up : (bones[p.end].position - bone.position).normalized;
                var fold = Fold(p, bones, along, model);
                if (p.Folds)
                    bone.rotation = Quaternion.AngleAxis((p.foldFrom + p.foldTo) * 0.5f, fold) * bone.rotation;
                else if (p.forward != 0f)
                    bone.rotation = Quaternion.AngleAxis(-p.outward, model.forward) * Quaternion.AngleAxis(-p.forward, model.right) * bone.rotation;
            }
            Physics.SyncTransforms();
            foreach (var p in parts)
            {
                var bone = bones[p.bone];
                var b = bone.gameObject.AddComponent<Rigidbody>();
                b.mass = p.mass;
                b.linearDamping = 0.05f;
                b.angularDamping = Stiff;
                b.interpolation = RigidbodyInterpolation.Interpolate;
                b.maxAngularVelocity = 20f;
                b.solverIterations = 12;
                foreach (var name in p.shapes)
                {
                    var i = Array.FindIndex(shapes, x => x.bone == name);
                    var go = new GameObject("Solid") { layer = Layers.Loose };          // only bumps into the world
                    go.transform.SetParent(bones[name], false);
                    var c = go.AddComponent<MeshCollider>();
                    c.convex = true;
                    c.sharedMesh = meshes[i];
                }
                made[p.bone] = b;
                bodies.Add(b);
                if (p.hangsOn == null)
                    continue;
                var along = (bones[p.end].position - bone.position).normalized;
                if (p.Folds)
                {
                    var j = bone.gameObject.AddComponent<HingeJoint>();
                    j.connectedBody = made[p.hangsOn];
                    j.anchor = Vector3.zero;
                    j.axis = bone.InverseTransformDirection(Fold(p, bones, along, model));
                    var most = (p.foldTo - p.foldFrom) * 0.5f;
                    j.limits = new JointLimits { min = -most, max = most };
                    j.useLimits = true;
                }
                else
                {
                    var j = bone.gameObject.AddComponent<CharacterJoint>();
                    j.connectedBody = made[p.hangsOn];
                    j.anchor = Vector3.zero;
                    j.axis = bone.InverseTransformDirection(along);
                    j.swingAxis = bone.InverseTransformDirection(Vector3.Cross(along, Mathf.Abs(along.y) > 0.6f ? model.forward : Vector3.up).normalized);
                    j.lowTwistLimit = new SoftJointLimit { limit = -p.twist };
                    j.highTwistLimit = new SoftJointLimit { limit = p.twist };
                    j.swing1Limit = j.swing2Limit = new SoftJointLimit { limit = p.swing };
                    j.enableProjection = true;
                }
            }
            foreach (var r in pose)
            {
                r.Key.localPosition = r.Value.at;
                r.Key.localRotation = r.Value.turn;
            }
            Physics.SyncTransforms();
            hips = made["root"];
            chest = made["spine02"];
            head = made["neck02"];
        }

        /// <summary>
        /// What a knee or elbow turns around, so that turning by a positive angle folds it: the shin swings back, the forearm
        /// swings up and in.
        /// </summary>
        static Vector3 Fold(Part p, Dictionary<string, Transform> bones, Vector3 along, Transform model)
        {
            if (!p.Folds)
                return model.right;
            if (p.bone[0] != 'l' || p.bone.StartsWith("lowerleg"))
                return model.right;
            var upper = (bones[p.bone].position - bones[p.hangsOn].position).normalized;
            return Vector3.Cross(upper, along).normalized;
        }

        void FixedUpdate()
        {
            if (bodies.Count == 0)
                return;
            t += Time.fixedDeltaTime;
            var still = true;
            foreach (var b in bodies)
            {
                b.angularDamping = Mathf.Lerp(Stiff, Loose, t / LetGo);
                still &= b.IsSleeping();
            }
            if (t < PushTime)
            {
                var up = chest.position - hips.position;
                if (Mathf.Atan2(Vector3.Dot(up, backwards), up.y) * Mathf.Rad2Deg < 40f)
                {
                    chest.AddForce(backwards * Push, ForceMode.Acceleration);
                    head.AddForce(backwards * Push, ForceMode.Acceleration);
                }
            }
            if (t > MostTime || still && t > 1f)
                Freeze();
        }

        /// <summary>Stops the physics and keeps the pose; from now on the body moves with the model.</summary>
        public void Freeze()
        {
            foreach (var b in bodies)
            {
                if (b.TryGetComponent<Joint>(out var j))
                    Destroy(j);
                b.isKinematic = true;
                b.interpolation = RigidbodyInterpolation.None;
            }
            bodies.Clear();
        }
    }
}
