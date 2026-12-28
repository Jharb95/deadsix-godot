using System.Collections.Generic;
using UnityEngine;

namespace DeadSix
{
    /// <summary>A way out of the city that's open this raid: green smoke you can see from far away. Walking into the ring calls the helicopter, see RaidGame.Heli.cs.</summary>
    public class ExitZone : MonoBehaviour
    {
        public const float Radius = 4f;
        public static readonly Color green = new Color(0.25f, 0.95f, 0.4f);

        public string title;
        public Helicopter heli;                     // once somebody has called it
        ParticleSystem smoke;

        /// <summary>It's on its way, or it's here.</summary>
        public bool Called => heli && heli.gameObject.activeSelf;

        /// <summary>Where the rope comes down: beside the smoke grenade, on the side the smoke doesn't drift to.</summary>
        public Vector3 RopeSpot
        {
            get
            {
                var at = transform.position + new Vector3(-1.1f, 0, -0.45f);
                return Physics.Raycast(at + Vector3.up * 1.2f, Vector3.down, out var hit, 3f, 1 << Layers.World) ? hit.point : at;
            }
        }

        /// <summary>The helicopter's wind, 0..1: the smoke can't rise any more and goes flat along the ground, in all directions.</summary>
        public void Blow(float wind)
        {
            if (!smoke)
                return;
            var main = smoke.main;
            main.startLifetime = Mathf.Lerp(7f, 2.6f, wind);
            main.startSpeed = new ParticleSystem.MinMaxCurve(Mathf.Lerp(1.3f, 0.3f, wind), Mathf.Lerp(2f, 0.9f, wind));
            var emission = smoke.emission;
            emission.rateOverTime = Mathf.Lerp(6f, 13f, wind);
            var shape = smoke.shape;
            shape.angle = Mathf.Lerp(9f, 80f, wind);
            var out_ = smoke.velocityOverLifetime;
            out_.enabled = wind > 0f;
            out_.radial = 3.2f * wind;
        }

        public static ExitZone Make(Transform parent, string title, Vector3 at)
        {
            var go = new GameObject("Exit " + title);
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            var e = go.AddComponent<ExitZone>();
            e.title = title;

            var ring = new GameObject("Ring", typeof(MeshFilter), typeof(MeshRenderer));
            ring.transform.SetParent(go.transform, false);
            ring.GetComponent<MeshFilter>().sharedMesh = Ring();
            var r = ring.GetComponent<MeshRenderer>();
            r.sharedMaterial = Looks.Beam(green);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // the smoke grenade it comes out of
            var can = new GameObject("Smoke grenade", typeof(MeshFilter), typeof(MeshRenderer));
            can.transform.SetParent(go.transform, false);
            can.transform.localPosition = Vector3.up * 0.033f;
            can.transform.localRotation = Quaternion.Euler(0, 35, 0);
            can.GetComponent<MeshFilter>().sharedMesh = Shapes.Tube(-0.07f, 0.07f, 0.032f, 0.032f, 14);
            can.GetComponent<MeshRenderer>().sharedMaterial = Looks.Solid(new Color(0.16f, 0.2f, 0.17f), 0.6f, 0.5f);

            var l = new GameObject("Light").AddComponent<Light>();
            l.transform.SetParent(go.transform, false);
            l.transform.localPosition = Vector3.up * 1.2f;
            l.type = LightType.Point;
            l.color = green;
            l.intensity = 4f;
            l.range = 9f;
            l.shadows = LightShadows.None;
            e.smoke = Smoke(go.transform);
            return e;
        }

        public bool Holds(Vector3 at)
        {
            var by = at - transform.position;
            return new Vector2(by.x, by.z).magnitude < Radius && Mathf.Abs(by.y) < 2.5f;
        }

        static Mesh ring;

        static Mesh Ring()
        {
            const int round = 64;
            if (ring)
                return ring;
            var points = new List<Vector3>();
            var faces = new List<int>();
            for (var i = 0; i <= round; i++)
            {
                var way = Quaternion.Euler(0, i * 360f / round, 0) * Vector3.forward;
                points.Add(way * (Radius - 0.08f) + Vector3.up * 0.04f);
                points.Add(way * Radius + Vector3.up * 0.04f);
                if (i == round)
                    break;
                var n = i * 2;
                faces.AddRange(new[] { n, n + 1, n + 3, n, n + 3, n + 2 });
            }
            ring = new Mesh { name = "Ring" };
            ring.SetVertices(points);
            ring.SetTriangles(faces, 0);
            ring.RecalculateBounds();
            return ring;
        }

        static ParticleSystem Smoke(Transform parent)
        {
            var go = new GameObject("Smoke");
            go.transform.SetParent(parent, false);
            var p = go.AddComponent<ParticleSystem>();
            p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = p.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = 7f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.3f, 2f);
            main.startSize = new ParticleSystem.MinMaxCurve(1f, 1.5f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Calc.Tau);
            main.maxParticles = 60;
            var emission = p.emission;
            emission.rateOverTime = 6f;
            var shape = p.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 9f;
            shape.radius = 0.05f;
            shape.rotation = new Vector3(-90, 0, 0);                // up
            var wind = p.forceOverLifetime;
            wind.enabled = true;
            wind.space = ParticleSystemSimulationSpace.World;
            wind.x = 0.10f;
            wind.z = 0.04f;
            var grow = p.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(3.4f, new AnimationCurve(new Keyframe(0f, 0.08f), new Keyframe(0.4f, 0.5f), new Keyframe(1f, 1f)));
            var fade = p.colorOverLifetime;
            fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(0.10f, 0.42f, 0.16f), 0f), new GradientColorKey(new Color(0.10f, 0.22f, 0.13f), 1f) },
                new[] { new GradientAlphaKey(0.6f, 0f), new GradientAlphaKey(0.34f, 0.35f), new GradientAlphaKey(0f, 1f) });
            fade.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = Looks.Smoke;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            p.Play();
            return p;
        }
    }
}
