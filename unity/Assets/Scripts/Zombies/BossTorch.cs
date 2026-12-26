using System.Collections.Generic;
using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// Big Weld's blowtorch, and everything his right hand does with it on top of the animations: the fingers stay closed around
    /// the bottle, the arm lifts it and aims it, and while he needs that hand for a rock it hangs on his belt. Boss.cs says when
    /// it burns; the fire, the light and the sound are made here. Who gets burned is up to Boss.cs too.
    /// </summary>
    public class BossTorch
    {
        public const float Reach = 9f;                              // metres of fire
        const float Size = 1.2f, Bottle = 0.035f * Size;            // his hands are big: a bit larger than life, on the model
        const float Palm = 0.02f, Finger = 0.013f;                  // from the bones to the skin
        const float Speed = 15f, Puffs = 95f;                       // of the fire, and how many balls of it a second
        const float Grip = 0.045f, Tip = 38f;                       // he holds it right under the valve; the burner points this far up
        static readonly Quaternion ahead = Quaternion.Euler(-Tip, 0, 0);
        static readonly Vector3 nozzle = new Vector3(0, 0.212f, 0) + ahead * new Vector3(0, 0, 0.231f);

        readonly Transform model, torch, wrist, hip, shoulder, elbow, pilot, emitters;
        readonly Quaternion inHand, onHip;                          // how the torch is turned, in the bone's own directions
        readonly Vector3 handAt, hipAt;
        readonly List<(Transform bone, Quaternion closed)> fingers = new List<(Transform, Quaternion)>();
        readonly ParticleSystem fire, smoke, sparks;
        readonly Light light;
        readonly AudioSource hiss, roar;
        float raised, hung, burns, owed, scorch;
        bool gone;

        /// <summary>Call this while the model still stands as it was made.</summary>
        public BossTorch(Transform model, Dictionary<string, Transform> bones)
        {
            this.model = model;
            wrist = bones["wrist.R"];
            shoulder = bones["upperarm01.R"];
            elbow = bones["lowerarm01.R"];
            hip = bones["root"];
            var big = model.lossyScale.x;

            // where a stick would lie in that hand: along the knuckles, in front of the palm
            Vector3 first = bones["finger2-1.R"].position, last = bones["finger5-1.R"].position;
            var along = (first - last).normalized;
            var front = Vector3.ProjectOnPlane((first + last) * 0.5f - wrist.position, along).normalized;
            var palm = Vector3.Cross(along, front);
            if (Vector3.Dot(palm, bones["finger1-3.R"].position - wrist.position) < 0f)
                palm = -palm;
            var middle = (first + last) * 0.5f - front * (0.012f * big) + palm * ((Bottle + Palm) * big);
            for (var f = 1; f <= 5; f++)
                Close(bones, f, middle, along, Vector3.Cross(front, palm), (Bottle + Finger) * big);

            torch = Object.Instantiate(Resources.Load<GameObject>("Things/torch"), model, false).transform;
            torch.name = "Blowtorch";
            torch.localScale = Vector3.one * Size;
            inHand = Quaternion.Inverse(wrist.rotation) * Quaternion.LookRotation(front, along);
            handAt = wrist.InverseTransformPoint(middle - along * (Grip * Size * big));
            // on his right hip, a little to the back, the nozzle pointing away from his leg
            onHip = Quaternion.Inverse(hip.rotation) * model.rotation * Quaternion.Euler(8f, 60f, 0f);
            hipAt = hip.InverseTransformPoint(bones["upperleg01.R"].position + model.TransformVector(new Vector3(0.17f, 0.02f, -0.03f)));

            pilot = new GameObject("Pilot flame").transform;
            pilot.SetParent(torch, false);
            pilot.localPosition = nozzle;
            pilot.localRotation = ahead;
            for (var i = 0; i < 2; i++)
                Looks.Quad("Flame", Looks.Pilot, pilot).transform.localRotation = Quaternion.AngleAxis(i * 90f, Vector3.forward) * Quaternion.Euler(90f, 0f, 0f);

            emitters = new GameObject("Fire").transform;
            emitters.SetParent(model.parent, false);
            (fire, smoke, sparks) = (Fire(emitters), Smoke(emitters), Sparks(emitters));
            light = new GameObject("Fire light").AddComponent<Light>();
            light.transform.SetParent(emitters, false);
            light.type = LightType.Point;
            light.color = new Color(1f, 0.52f, 0.2f);
            light.range = 15f;
            light.shadows = LightShadows.None;
            light.enabled = false;
            hiss = Sfx.Loop(torch.gameObject, "torch_hiss", -17f, 2f, 14f);
            roar = Sfx.Loop(torch.gameObject, "torch_fire", 0f, 8f, 55f);
            if (roar)
                roar.volume = 0f;
            Place(0f);
        }

        /// <summary>Bends one finger, joint by joint, until it touches the bottle, and remembers that.</summary>
        void Close(Dictionary<string, Transform> bones, int finger, Vector3 middle, Vector3 along, Vector3 bend, float touch)
        {
            var joints = new[] { bones[$"finger{finger}-1.R"], bones[$"finger{finger}-2.R"], bones[$"finger{finger}-3.R"] };
            var was = System.Array.ConvertAll(joints, j => j.localRotation);
            var tip = joints[2].InverseTransformPoint(joints[2].position + (joints[2].position - joints[1].position) * 0.8f);
            for (var i = 0; i < 3; i++)
            {
                var from = joints[i].position;
                var part = (i < 2 ? joints[i + 1].position : joints[2].TransformPoint(tip)) - from;
                // the thumb comes from the other side
                var axis = finger > 1 ? bend : Vector3.Cross(part, Vector3.ProjectOnPlane(middle - from, along)).normalized;
                float best = 0f, off = float.MaxValue;
                for (var a = finger > 1 ? 0f : -40f; a <= 100f; a += 2f)
                {
                    var far = Vector3.ProjectOnPlane(from + Quaternion.AngleAxis(a, axis) * part - middle, along).magnitude - touch;
                    if (Mathf.Abs(far) < off)
                        (best, off) = (a, Mathf.Abs(far));
                    if (far < 0f && a >= 0f)
                        break;
                }
                joints[i].rotation = Quaternion.AngleAxis(best, axis) * joints[i].rotation;
            }
            for (var i = 0; i < 3; i++)
            {
                fingers.Add((joints[i], joints[i].localRotation));
                joints[i].localRotation = was[i];
            }
        }

        /// <summary>The end of the burner.</summary>
        public Vector3 Nozzle => torch.TransformPoint(nozzle);

        /// <summary>
        /// After the animation, every frame.
        /// way: where it points while it's raised. up: raise it. lit: fire comes out. belt: he needs that hand.
        /// </summary>
        public void Update(float dt, Vector3 way, bool up, bool lit, bool belt)
        {
            if (gone)
                return;
            raised = Mathf.MoveTowards(raised, up ? 1f : 0f, dt / 0.5f);
            hung = Mathf.MoveTowards(hung, belt ? 1f : 0f, dt / 0.22f);
            if (raised > 0f)
                Aim(way.normalized, Calc.Ease(raised));
            var open = Calc.Ease(hung);
            foreach (var (bone, closed) in fingers)
                bone.localRotation = Quaternion.Slerp(closed, bone.localRotation, open);
            Place(open);
            Burn(dt, way.normalized, lit);
        }

        /// <summary>The elbow stays low, the forearm points where the fire goes, the bottle leans back in his fist.</summary>
        void Aim(Vector3 way, float k)
        {
            var flat = new Vector3(way.x, 0, way.z).normalized;
            var right = Vector3.Cross(Vector3.up, flat);
            Point(shoulder, elbow, (flat * 0.5f + Vector3.down * 0.8f + right * 0.38f).normalized, k);
            Point(elbow, wrist, (way + Vector3.up * 0.1f - right * 0.12f).normalized, k);
            wrist.rotation = Quaternion.Slerp(wrist.rotation, Quaternion.LookRotation(way, Vector3.up) * Quaternion.Inverse(inHand * ahead), k);
        }

        static void Point(Transform bone, Transform end, Vector3 way, float k) =>
            bone.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(end.position - bone.position, way), k) * bone.rotation;

        void Place(float open)
        {
            torch.SetPositionAndRotation(Vector3.Lerp(wrist.TransformPoint(handAt), hip.TransformPoint(hipAt), open),
                Quaternion.Slerp(wrist.rotation * inHand, hip.rotation * onHip, open));
        }

        // ================================================================= fire
        void Burn(float dt, Vector3 way, bool lit)
        {
            if (lit && burns <= 0f)
                Sfx.PlayAt("torch_light", Nozzle, 4f);
            else if (!lit && burns >= 1f)
                Sfx.PlayAt("torch_off", Nozzle, 0f);
            burns = Mathf.MoveTowards(burns, lit ? 1f : 0f, dt / (lit ? 0.3f : 0.2f));
            var flicker = 0.7f + 0.6f * Mathf.PerlinNoise(Time.time * 13f, 3.7f);
            // small and blue; out while it hangs on his belt
            var tall = (0.08f + 0.06f * raised) * (1f - hung) * (0.8f + 0.4f * flicker);
            foreach (Transform q in pilot)
            {
                q.localScale = new Vector3(0.04f, tall, 1f);
                q.localPosition = new Vector3(0, 0, tall * 0.5f - 0.012f);      // from just inside the pipe
            }
            if (roar)
                roar.volume = burns;
            light.enabled = burns > 0f;
            light.intensity = 15f * burns * flicker;
            var from = Nozzle;
            light.transform.position = from + way * 2.4f + Vector3.up * 0.3f;
            if (!lit)
                return;
            owed += dt * Puffs;
            for (; owed >= 1f; owed--)
                Puff(from, way);
            scorch -= dt;
            if (scorch > 0f)
                return;
            scorch = 0.16f;
            if (Physics.Raycast(from, Wide(way + Vector3.down * 0.12f, 0.16f), out var hit, Reach, 1 << Layers.World))
                Fx.Scorch(hit.point, hit.normal);
        }

        static Vector3 Wide(Vector3 way, float by) => (way.normalized + Random.insideUnitSphere * by).normalized;

        void Puff(Vector3 from, Vector3 way)
        {
            var to = Wide(way, 0.11f);
            var speed = Speed * Random.Range(0.75f, 1.1f);
            var far = Reach * Random.Range(0.8f, 1.05f);
            if (Physics.Raycast(from, to, out var wall, far, 1 << Layers.World))
                far = Mathf.Max(wall.distance, 0.4f);           // it doesn't go through walls
            fire.Emit(new ParticleSystem.EmitParams
            {
                position = from + to * Random.Range(0f, 0.25f), velocity = to * speed, startLifetime = far / speed,
                startSize = Random.Range(1.1f, 2f), rotation = Random.Range(0f, 360f), angularVelocity = Random.Range(-160f, 160f), startColor = Color.white,
            }, 1);
            if (Random.value < 0.22f)
                smoke.Emit(new ParticleSystem.EmitParams
                {
                    position = from + to * (far * Random.Range(0.55f, 1f)) + Vector3.up * 0.4f, velocity = to * 1.6f + Vector3.up * Random.Range(1f, 2f),
                    startLifetime = Random.Range(1.2f, 2f), startSize = Random.Range(1.4f, 2.4f), rotation = Random.Range(0f, 360f), angularVelocity = Random.Range(-30f, 30f),
                    startColor = new Color(0.05f, 0.046f, 0.042f, 0.34f),
                }, 1);
            if (Random.value < 0.35f)
                sparks.Emit(new ParticleSystem.EmitParams
                {
                    position = from + to * 0.3f, velocity = Wide(way, 0.3f) * (speed * Random.Range(0.5f, 0.9f)),
                    startLifetime = Random.Range(0.4f, 1.1f), startSize = Random.Range(0.015f, 0.04f), startColor = new Color(1f, 0.6f, 0.2f),
                }, 1);
        }

        static ParticleSystem Fire(Transform on) => Emitter(on, "Flames", Looks.Fire, -0.25f, new AnimationCurve(new Keyframe(0f, 0.1f), new Keyframe(0.12f, 0.2f), new Keyframe(0.4f, 0.55f), new Keyframe(1f, 1f)),
            new[]
            {
                new GradientColorKey(new Color(0.12f, 0.42f, 1f), 0f), new GradientColorKey(new Color(0.2f, 0.5f, 1f), 0.05f), new GradientColorKey(new Color(1f, 0.72f, 0.36f), 0.13f), new GradientColorKey(new Color(1f, 0.55f, 0.2f), 0.45f),
                new GradientColorKey(new Color(0.95f, 0.32f, 0.08f), 0.75f), new GradientColorKey(new Color(0.4f, 0.08f, 0.02f), 1f),
            },
            new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0.85f, 0.1f), new GradientAlphaKey(0.6f, 0.6f), new GradientAlphaKey(0f, 1f) });

        static ParticleSystem Smoke(Transform on) => Emitter(on, "Smoke", Looks.Smoke, -0.05f, new AnimationCurve(new Keyframe(0f, 0.4f), new Keyframe(1f, 1f)),
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0f, 1f) });

        static ParticleSystem Sparks(Transform on) => Emitter(on, "Sparks", Looks.Spark, 0.25f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.4f)),
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.4f, 0.2f), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });

        static ParticleSystem Emitter(Transform on, string name, Material look, float falls, AnimationCurve grows, GradientColorKey[] colors, GradientAlphaKey[] fades)
        {
            var go = new GameObject(name);
            go.transform.SetParent(on, false);
            var p = go.AddComponent<ParticleSystem>();
            p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = p.main;
            main.playOnAwake = false;
            main.loop = false;
            main.maxParticles = 300;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = falls;
            var emission = p.emission;
            emission.enabled = false;               // only when told to
            var shape = p.shape;
            shape.enabled = false;
            var g = new Gradient();
            g.SetKeys(colors, fades);
            var tint = p.colorOverLifetime;
            tint.enabled = true;
            tint.color = g;
            var size = p.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, grows);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = look;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return p;
        }

        // ================================================================= the end
        /// <summary>He's dead: it falls out of his hand and goes out.</summary>
        public void Drop(Vector3 moving)
        {
            if (gone)
                return;
            gone = true;
            pilot.gameObject.SetActive(false);
            light.enabled = false;
            foreach (var s in new[] { hiss, roar })
                if (s)
                    s.Stop();
            var loose = new GameObject("Dropped blowtorch") { layer = Layers.Loose };
            loose.transform.SetPositionAndRotation(torch.position, torch.rotation);
            torch.SetParent(loose.transform, true);
            var size = torch.lossyScale.x;
            var box = loose.AddComponent<BoxCollider>();
            box.center = new Vector3(0, 0.05f, 0) * size;
            box.size = new Vector3(0.075f, 0.37f, 0.075f) * size;
            var solid = loose.AddComponent<Rigidbody>();
            solid.mass = 5f;
            solid.linearVelocity = moving;
            solid.angularVelocity = Random.insideUnitSphere * 3f;
            Object.Destroy(loose, 40f);
        }

        /// <summary>One of everything, so that nothing has to be prepared in the middle of a fight.</summary>
        public static GameObject WarmUp(Vector3 at)
        {
            var all = Object.Instantiate(Resources.Load<GameObject>("Things/torch"));
            all.transform.position = at;
            foreach (var look in new[] { Looks.Fire, Looks.Smoke, Looks.Pilot, Looks.Soot })
                Looks.Quad("Fire", look, all.transform);
            return all;
        }
    }
}
