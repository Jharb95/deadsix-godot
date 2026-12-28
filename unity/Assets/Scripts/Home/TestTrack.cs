using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// The lot outside the garage doors, to try your cars: a round with a slalom, a circle and a jump. It's part of the scene Home, made by
    /// Editor/TrackBuilder.cs, and can be changed there. This puts the cones you've hit back while you're not looking.
    /// </summary>
    public class TestTrack : MonoBehaviour
    {
        const float After = 6f, Far = 22f, VeryFar = 80f;           // seconds, metres

        Garage garage;
        KnockOver[] things = new KnockOver[0];
        float next;

        /// <summary>Before anybody sees it.</summary>
        public void Ready(Garage of)
        {
            garage = of;
            things = GetComponentsInChildren<KnockOver>(true);
            // A track from before had a moon with shadows. With it on, the ground, the walls and every window turned purple in
            // Unity: their materials can't take a light for the whole scene on top of the lamps' shadows indoors
            foreach (var l in GetComponentsInChildren<Light>(true))
                if (l.type == LightType.Directional && l.name == "Moon")
                    l.gameObject.SetActive(false);
            Shader.SetGlobalTexture("_CitySkyPicture", Resources.Load<Texture2D>("City/sky"));      // the sky needs it, see CityLook.hlsl
        }

        public void StandUp()
        {
            foreach (var t in things)
                if (t)
                    t.StandUp();
        }

        void Update()
        {
            if (Time.time < next || !garage || !garage.Player)
                return;
            next = Time.time + 0.5f;
            var eye = garage.Player.view.transform;
            foreach (var t in things)
            {
                if (!t || !t.Moved || t.Since < After)
                    continue;
                var to = t.transform.position - eye.position;
                if (to.magnitude > VeryFar || to.magnitude > Far && Vector3.Dot(to.normalized, eye.forward) < 0.3f)
                    t.StandUp();
            }
        }
    }
}
