using System.Collections;
using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// Little visual effects: tracers, sparks, dust, blood, bullet holes and the light of a shot. Everything is made once
    /// at the start and used again and again, so a shot never has to wait for something new.
    /// </summary>
    public class Fx : MonoBehaviour
    {
        const float TracerTime = 0.06f;
        const float StainLife = 30f, StainFade = 2f;

        static Fx me;
        static readonly int baseColor = Shader.PropertyToID("_BaseColor");

        ParticleSystem sparks, dust, blood, smoke, fire, streaks, plume;
        float smokeLeft;
        readonly LineRenderer[] tracers = new LineRenderer[32];
        readonly float[] tracerLeft = new float[32];
        readonly MeshRenderer[] stains = new MeshRenderer[120];
        readonly float[] stainLeft = new float[120];
        MaterialPropertyBlock block;
        Light flash;
        float flashLeft;
        int nextTracer, nextStain;

        void Awake()
        {
            me = this;
            block = new MaterialPropertyBlock();
            sparks = Burst("Sparks", Looks.Spark, 1f);
            dust = Burst("Dust", Looks.Dust, 0.05f);
            blood = Burst("Blood", Looks.Dust, 1f);
            smoke = Burst("Tire smoke", Looks.Smoke, -0.012f);
            var grows = smoke.sizeOverLifetime;
            grows.enabled = true;
            grows.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.22f), new Keyframe(0.35f, 0.7f), new Keyframe(1f, 1f)));
            fire = Burst("Fireball", Looks.Fire, -0.08f);
            plume = Burst("Blast smoke", Looks.Smoke, -0.006f);
            foreach (var p in new[] { fire, plume })
            {
                var swells = p.sizeOverLifetime;
                swells.enabled = true;
                swells.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.3f), new Keyframe(0.2f, 0.75f), new Keyframe(1f, 1f)));
                var slows = p.limitVelocityOverLifetime;
                slows.enabled = true;
                slows.limit = p == fire ? 1.2f : 0.35f;
                slows.dampen = p == fire ? 0.16f : 0.12f;
            }
            streaks = Burst("Streaks", Looks.Spark, 0.35f);
            var drawn = streaks.GetComponent<ParticleSystemRenderer>();
            drawn.renderMode = ParticleSystemRenderMode.Stretch;
            drawn.velocityScale = 0.055f;
            drawn.lengthScale = 1f;
            for (var i = 0; i < tracers.Length; i++)
            {
                var go = new GameObject("Tracer");
                go.transform.SetParent(transform, false);
                var l = tracers[i] = go.AddComponent<LineRenderer>();
                l.sharedMaterial = Looks.Tracer;
                l.positionCount = 2;
                l.useWorldSpace = true;
                l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                l.enabled = false;
            }
            for (var i = 0; i < stains.Length; i++)
            {
                stains[i] = Looks.Quad("Stain", Looks.Hole, transform);
                stains[i].enabled = false;
            }
            for (var i = 0; i < Looks.Cracks; i++)       // drawn now, so the first shot at a window doesn't have to wait for it
                Looks.Crack(i);
            flash = new GameObject("Muzzle light").AddComponent<Light>();
            flash.transform.SetParent(transform, false);
            flash.type = LightType.Point;
            flash.color = new Color(1f, 0.78f, 0.45f);
            flash.intensity = 1.1f;
            flash.range = 7f;
            flash.shadows = LightShadows.None;
            flash.enabled = false;
        }

        void OnDestroy()
        {
            if (me == this)
                me = null;
        }

        ParticleSystem Burst(string name, Material look, float gravity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var p = go.AddComponent<ParticleSystem>();
            p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = p.main;
            main.playOnAwake = false;
            main.loop = false;
            main.maxParticles = 600;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = gravity;
            var emission = p.emission;
            emission.enabled = false;               // only when told to
            var shape = p.shape;
            shape.enabled = false;
            var fade = p.colorOverLifetime;
            fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            fade.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = look;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return p;
        }

        static void Throw(ParticleSystem p, Vector3 at, Vector3 dir, int count, float speed, float size, Color color, float life)
        {
            var turn = Quaternion.FromToRotation(Vector3.up, dir);
            for (var i = 0; i < count; i++)
            {
                var a = Random.value * Calc.Tau;
                var wide = Mathf.Sqrt(Random.value) * 0.6f;
                var way = turn * new Vector3(Mathf.Cos(a) * wide, 1f, Mathf.Sin(a) * wide).normalized;
                p.Emit(new ParticleSystem.EmitParams
                {
                    position = at,
                    velocity = way * (speed * Random.Range(0.4f, 1f)),
                    startSize = size * Random.Range(0.4f, 1f),
                    startLifetime = life * Random.Range(0.7f, 1f),
                    startColor = color,
                }, 1);
            }
        }

        public static void Tracer(Vector3 from, Vector3 to)
        {
            if (!me || Vector3.Distance(from, to) < 1.5f)
                return;
            var i = me.nextTracer;
            me.nextTracer = (i + 1) % me.tracers.Length;
            me.tracers[i].SetPosition(0, Vector3.Lerp(from, to, 0.08f));
            me.tracers[i].SetPosition(1, to);
            me.tracerLeft[i] = TracerTime;
            me.Thin(i);                         // now, not in the next Update: until then a line is a metre wide
            me.tracers[i].enabled = true;
        }

        /// <summary>A bullet hits the world: sparks, dust and a hole.</summary>
        public static void Impact(Vector3 at, Vector3 normal, Transform on, bool metal)
        {
            if (!me)
                return;
            Throw(me.sparks, at + normal * 0.02f, normal, metal ? 14 : 6, metal ? 7f : 5f, 0.035f, new Color(1f, 0.8f, 0.45f), 0.25f);
            if (!metal)
                Throw(me.dust, at + normal * 0.03f, normal, 5, 1.3f, 0.2f, new Color(0.55f, 0.5f, 0.45f, 0.5f), 0.7f);
            me.Stain(at, normal, Looks.Hole, 0.07f, on);
        }

        /// <summary>A bullet goes into a wooden target: splinters fly, and the hole stays on the wood when it falls.</summary>
        public static void Wood(Vector3 at, Vector3 normal, Transform on)
        {
            if (!me)
                return;
            Throw(me.blood, at + normal * 0.02f, normal, 9, 2.6f, 0.028f, new Color(0.62f, 0.45f, 0.27f), 0.7f);
            Throw(me.dust, at + normal * 0.03f, normal, 4, 0.9f, 0.16f, new Color(0.66f, 0.54f, 0.38f, 0.45f), 0.6f);
            me.Stain(at, normal, Looks.WoodHole, 0.05f, on);
        }

        public static void Blood(Vector3 at, Vector3 dir, bool big)
        {
            if (!me)
                return;
            Throw(me.blood, at, (dir + Vector3.up * 0.3f).normalized, big ? 22 : 12, big ? 3.5f : 2.4f, big ? 0.06f : 0.045f, new Color(0.5f, 0.02f, 0.02f), 0.6f);
            // a splat on the ground, or the wall behind
            var way = dir * 1.5f + Vector3.down * 2.5f;
            if (Physics.Raycast(at, way.normalized, out var hit, way.magnitude, 1 << Layers.World))
                me.Stain(hit.point, hit.normal, Looks.Blood(Random.Range(0, 3)), Random.Range(0.5f, 0.9f) * (big ? 1.6f : 1f), hit.transform);
        }

        /// <summary>Blood that comes out of a wound in spurts.</summary>
        public static void Gush(Vector3 at, Vector3 way, float speed, int count)
        {
            if (me && speed > 0.05f)
                Throw(me.blood, at, (way.normalized + Vector3.up * 0.35f).normalized, count, speed, 0.055f, new Color(0.42f, 0.015f, 0.015f), 0.75f);
        }

        /// <summary>Blood on the ground under a wound, if that's close.</summary>
        public static void Pool(Vector3 at, float size)
        {
            if (me && Physics.Raycast(at + Vector3.up * 0.15f, Vector3.down, out var hit, 0.9f, 1 << Layers.World, QueryTriggerInteraction.Ignore))
                me.Stain(hit.point, hit.normal, Looks.Blood(Random.Range(0, 3)), size, hit.transform);
        }

        /// <summary>Something pushes up out of the ground.</summary>
        public static void Dirt(Vector3 at)
        {
            if (me)
                Throw(me.dust, at + Vector3.up * 0.05f, Vector3.up, 26, 3.2f, 0.35f, new Color(0.28f, 0.22f, 0.16f, 0.9f), 0.9f);
        }

        /// <summary>A little dust, blown out of a gap.</summary>
        public static void Dust(Vector3 at, Vector3 way, int count)
        {
            if (me)
                Throw(me.dust, at, way.normalized, count, 0.7f, 0.45f, new Color(0.5f, 0.47f, 0.42f, 0.35f), 2.2f);
        }

        /// <summary>A tire that slides over the road.</summary>
        public static void TireSmoke(Vector3 at, Vector3 going, float much)
        {
            if (me)
                Throw(me.dust, at + Vector3.up * 0.08f, (Vector3.up + going * 0.12f).normalized, 1, 1.2f, 1.1f, new Color(0.72f, 0.72f, 0.74f, 0.10f + 0.16f * much), 1.3f);
        }

        /// <summary>
        /// One rear wheel of a burnout, called every frame: thick white smoke that shoots out behind the tire, slows down and hangs over the road.
        /// much: 0..1, how fast it spins.
        /// </summary>
        public static void Burnout(Vector3 at, Vector3 back, float much, float dt)
        {
            if (!me)
                return;
            me.smokeLeft = Mathf.Min(me.smokeLeft + dt * 34f * much, 6f);
            for (; me.smokeLeft >= 1f; me.smokeLeft--)
            {
                var way = back * Random.Range(0.2f, 1.7f) + new Vector3(Random.Range(-0.7f, 0.7f), Random.Range(0.15f, 0.7f), Random.Range(-0.7f, 0.7f));
                var gray = Random.Range(0.42f, 0.56f);
                me.smoke.Emit(new ParticleSystem.EmitParams
                {
                    position = at + Vector3.up * 0.12f, velocity = way, startSize = Random.Range(2f, 3.6f), startLifetime = Random.Range(1.8f, 3.6f),
                    startColor = new Color(gray, gray, gray * 1.03f, Random.Range(0.22f, 0.38f)), rotation = Random.Range(0f, 360f), angularVelocity = Random.Range(-25f, 25f),
                }, 1);
            }
        }

        /// <summary>Metal on metal.</summary>
        public static void Sparks(Vector3 at, Vector3 way)
        {
            if (me)
                Throw(me.sparks, at, way.normalized, 40, 4.5f, 0.03f, new Color(1f, 0.7f, 0.3f), 0.6f);
        }

        /// <summary>Something heavy hits the ground: lumps fly up and dust rolls outwards.</summary>
        public static void GroundHit(Vector3 at, float reach)
        {
            if (!me)
                return;
            Throw(me.blood, at + Vector3.up * 0.1f, Vector3.up, 40, 6.5f, 0.11f, new Color(0.17f, 0.15f, 0.13f), 1.1f);
            for (var i = 0; i < 34; i++)
            {
                var a = i * Calc.Tau / 34f;
                Throw(me.dust, at + Vector3.up * 0.15f, new Vector3(Mathf.Cos(a), 0.12f, Mathf.Sin(a)), 1, reach * 1.6f, 1.3f, new Color(0.45f, 0.4f, 0.34f, 0.5f), 1f);
            }
            me.Stain(at, Vector3.up, Looks.Hole, reach * 0.5f, null);
        }

        /// <summary>A Nuke: a ring of light that rolls over the ground, and a flash.</summary>
        public static void Blast(Vector3 at, float reach, float takes)
        {
            if (me)
                me.StartCoroutine(me.Roll(at, reach, takes));
        }

        IEnumerator Roll(Vector3 at, float reach, float takes)
        {
            var ring = Looks.Quad("Blast", Looks.Ring, transform);
            ring.transform.SetPositionAndRotation(at + Vector3.up * 0.25f, Quaternion.Euler(90, 0, 0));
            var lamp = new GameObject("Blast light").AddComponent<Light>();
            lamp.transform.SetParent(ring.transform, false);
            lamp.transform.position = at + Vector3.up * 3f;
            lamp.color = new Color(1f, 0.85f, 0.55f);
            lamp.range = reach * 1.5f;
            for (var t = 0f; t < takes; t += Time.deltaTime)
            {
                var k = t / takes;
                ring.transform.localScale = Vector3.one * (2f * reach * Mathf.Max(k, 0.02f));
                lamp.intensity = 60f * (1f - k) * (1f - k);
                yield return null;
            }
            Destroy(ring.gameObject);
        }

        /// <summary>
        /// C4 on a door: out of `at`, to both sides of it. way: to the street, or straight up for a hatch in the ground: then it all goes up. The times are those of the vault in the prologue of
        /// GTA 5, see BankDoor.
        /// </summary>
        public static void Explosion(Vector3 at, Vector3 way)
        {
            if (me)
                me.StartCoroutine(me.Explode(at, way));
        }

        IEnumerator Explode(Vector3 at, Vector3 way)
        {
            var ground = way.y > 0.5f;
            var (side, other) = ground ? (Vector3.right, Vector3.forward) : (Vector3.Cross(Vector3.up, way), Vector3.up);
            Vector3 Out(float along, float wide) => way * (ground ? Mathf.Abs(along) : along) + side * Random.Range(-wide, wide) + other * Random.Range(-wide, wide);
            void Puff(ParticleSystem p, Vector3 from, Vector3 speed, float size, float life, Color color) => p.Emit(new ParticleSystem.EmitParams
            {
                position = from, velocity = speed, startSize = size, startLifetime = life, startColor = color, rotation = Random.Range(0f, 360f), angularVelocity = Random.Range(-40f, 40f),
            }, 1);
            float Either() => !ground && Random.value < 0.5f ? -1f : 1f;
            // light and splinters shoot out of the gap before there's any fire
            for (var i = 0; i < 70; i++)
                streaks.Emit(new ParticleSystem.EmitParams
                {
                    position = at + other * Random.Range(-0.8f, ground ? 0.8f : 1.1f), velocity = (Out(Either() * Random.Range(0.3f, 1f), 1f) + Vector3.up * 0.35f).normalized * Random.Range(9f, 26f),
                    startSize = Random.Range(0.02f, 0.05f), startLifetime = Random.Range(0.18f, 0.5f), startColor = new Color(1f, 0.82f, 0.5f),
                }, 1);
            float t = 0f, burns = 0f, smokes = 0f, hangs = 0f;
            for (; t < 9f; t += Time.deltaTime)
            {
                for (var n = Mathf.Min(t / 0.24f, 1f) * 46f; burns < n; burns++)
                {
                    var late = burns / 46f;                             // white first, orange later
                    Puff(fire, at + Out(Random.Range(-0.3f, 0.3f), 0.35f + 0.6f * late), Out(Either() * Random.Range(1f, 7.5f), 2.4f) + Vector3.up * 0.8f, Random.Range(1.3f, 2.9f), Random.Range(0.28f, 0.62f),
                        Color.Lerp(new Color(1f, 1f, 1f, 0.95f), new Color(1f, 0.62f, 0.4f, 0.8f), late));
                }
                for (var n = Mathf.Clamp01((t - 0.12f) / 0.75f) * 70f; smokes < n; smokes++)
                {
                    var gray = Random.Range(0.05f, 0.15f);
                    Puff(plume, at + Out(Random.Range(-0.6f, 0.6f), 0.9f), Out(Either() * Random.Range(0.6f, 6f), 1.6f) + Vector3.up * Random.Range(0.1f, 1.4f), Random.Range(1.8f, 4.2f), Random.Range(3.5f, 8f),
                        new Color(gray * 1.06f, gray, gray * 0.95f, Random.Range(0.45f, 0.75f)));
                    if (smokes % 2 == 0)                                // embers rain out of it
                        Throw(sparks, at + Out(Random.Range(-1.5f, 1.5f), 1.2f), Vector3.up, 3, 3.6f, 0.035f, new Color(1f, 0.55f, 0.2f), 2.1f);
                }
                for (var n = Mathf.Max(t - 1f, 0f) * 7f; hangs < n; hangs++)      // and it goes on smoking for a while
                {
                    var gray = Random.Range(0.10f, 0.2f);
                    Puff(plume, at + Out(Random.Range(-0.5f, 0.5f), 1f), new Vector3(0f, Random.Range(0.2f, 0.6f), 0f) + way * Random.Range(-0.2f, 0.5f), Random.Range(1.4f, 2.6f), Random.Range(2.5f, 4.5f),
                        new Color(gray, gray, gray, 0.26f * (1f - t / 9f)));
                }
                yield return null;
            }
        }

        /// <summary>
        /// The first bullet through a pane: a hole with cracks around it, a puff of glass dust on both sides, and the sound. It stays on `on`
        /// (or where it is, without one) until you destroy it. Null if there's nothing to draw it with. quiet: only the hole, it was there before.
        /// </summary>
        public static GameObject GlassCrack(Vector3 at, Vector3 normal, Transform on, bool quiet = false)
        {
            if (!me)
                return null;
            var q = Looks.Quad("Crack", Looks.Crack(Random.Range(0, Looks.Cracks)), me.transform);
            q.transform.SetPositionAndRotation(at + normal * 0.003f, Quaternion.LookRotation(-normal) * Quaternion.Euler(0, 0, Random.value * 360f));
            q.transform.localScale = Vector3.one * Random.Range(0.42f, 0.6f);
            if (on)
                q.transform.SetParent(on, true);
            if (quiet)
                return q.gameObject;
            foreach (var way in new[] { normal, -normal })
                Throw(me.dust, at + way * 0.02f, way, 4, 1.6f, 0.07f, new Color(0.92f, 0.96f, 0.96f, 0.5f), 0.35f);
            Sfx.PlayAt("glass_crack" + Random.Range(1, 4), at, -3f, Random.Range(0.92f, 1.08f));
            return q.gameObject;
        }

        /// <summary>
        /// A pane comes down: shards that fly the way the bullet went, fall, and lie on the ground for a while, and the sound.
        /// normal: out of the pane, either side. size: how wide and how tall it was. way: where the bullet was going.
        /// </summary>
        public static void GlassShatter(Vector3 middle, Vector3 normal, Vector2 size, Vector3 way)
        {
            if (!me)
                return;
            var along = Vector3.Dot(way, normal) < 0f ? -normal : normal;
            GlassShards.Throw(me.transform, middle, normal, size, along);
            Throw(me.dust, middle, along, 16, 3.5f, 0.3f, new Color(0.9f, 0.95f, 0.95f, 0.3f), 0.6f);
            Sfx.PlayAt("glass_break" + Random.Range(1, 4), middle, 0f, Random.Range(0.94f, 1.06f));
        }

        /// <summary>Fire licked this.</summary>
        public static void Scorch(Vector3 at, Vector3 normal)
        {
            if (me)
                me.Stain(at, normal, Looks.Soot, Random.Range(1.2f, 2f), null);
        }

        /// <summary>A burst of green light where a power-up was.</summary>
        public static void PowerBurst(Vector3 at)
        {
            if (me)
                Throw(me.sparks, at, Vector3.up, 34, 5f, 0.06f, new Color(0.4f, 1f, 0.15f), 0.8f);
        }

        /// <summary>
        /// The light of a shot. It hangs a bit in front of and above the muzzle: Unity's lights get four times as bright at half the
        /// distance, so right at the muzzle it would turn the gun and your hand white.
        /// </summary>
        public static void MuzzleLight(Vector3 at, Vector3 ahead)
        {
            if (!me)
                return;
            me.flash.transform.position = at + ahead * 0.35f + Vector3.up * 0.4f;
            me.flash.enabled = true;
            me.flashLeft = 0.05f;
        }

        /// <summary>Wipes away every hole and splat.</summary>
        public static void Clean()
        {
            if (!me)
                return;
            foreach (var s in me.stains)
                if (s)
                    s.enabled = false;
        }

        void Stain(Vector3 at, Vector3 normal, Material look, float size, Transform on)
        {
            var i = nextStain;
            nextStain = (i + 1) % stains.Length;
            if (!stains[i])                 // it was on something that's gone
                stains[i] = Looks.Quad("Stain", look, transform);
            var s = stains[i];
            s.sharedMaterial = look;
            s.SetPropertyBlock(null);
            s.enabled = true;
            stainLeft[i] = StainLife;
            var t = s.transform;
            t.SetParent(transform, false);
            t.SetPositionAndRotation(at + normal * 0.004f, Quaternion.LookRotation(-normal) * Quaternion.Euler(0, 0, Random.value * 360f));
            t.localScale = Vector3.one * size;
            if (on && on.GetComponentInParent<WoodTarget>())       // it moves, so the hole goes along
                t.SetParent(on, true);
        }

        /// <summary>A streak gets thinner while it fades.</summary>
        void Thin(int i)
        {
            var cam = Camera.main ? Camera.main.transform.position : Vector3.zero;
            var k = Mathf.Lerp(0.3f, 1f, tracerLeft[i] / TracerTime);
            tracers[i].startWidth = 0.012f * k;
            // far away it would be thinner than a pixel, so it widens a little
            tracers[i].endWidth = (0.012f + 0.0006f * Vector3.Distance(cam, tracers[i].GetPosition(1))) * k;
        }

        void Update()
        {
            for (var i = 0; i < tracers.Length; i++)
            {
                if (!tracers[i].enabled)
                    continue;
                tracerLeft[i] -= Time.deltaTime;
                Thin(i);
                tracers[i].enabled = tracerLeft[i] > 0f;
            }
            for (var i = 0; i < stains.Length; i++)
            {
                if (!stains[i] || !stains[i].enabled)
                    continue;
                stainLeft[i] -= Time.deltaTime;
                if (stainLeft[i] < StainFade)
                {
                    block.SetColor(baseColor, new Color(1, 1, 1, Mathf.Clamp01(stainLeft[i] / StainFade)));
                    stains[i].SetPropertyBlock(block);
                }
                stains[i].enabled = stainLeft[i] > 0f;
            }
            flashLeft -= Time.deltaTime;
            if (flashLeft <= 0f)
                flash.enabled = false;
        }
    }
}
