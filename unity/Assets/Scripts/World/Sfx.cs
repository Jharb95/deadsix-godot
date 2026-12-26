using System.Collections.Generic;
using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// Plays sound effects. Sfx.Play("buy") for your own sounds, Sfx.PlayAt("zombie_groan1", position) for sounds that
    /// come from a place in the world, Sfx.Shot("ak47") for your own gun. Every .wav in Resources/Sounds is loaded
    /// once at the start, so nothing has to be fetched in the middle of a fight.
    /// </summary>
    public class Sfx : MonoBehaviour
    {
        const int Shots = 3;            // takes per gun, so a burst doesn't sound like one sound repeating
        const int FarShots = 2;         // and from further away, for everybody else's
        const float SwipeLoudness = 3f; // how loud one swipe is right next to you, in decibels

        static Sfx me;
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        AudioSource[] guns, farGuns, flat, placed, swipes;       // guns and swipes get their own, so none is ever skipped
        int nextGun, nextFar, nextSwipe, take;

        void Awake()
        {
            me = this;
            foreach (var c in Resources.LoadAll<AudioClip>("Sounds"))
                clips[c.name] = c;
            guns = Pool("Guns", 16, false);
            farGuns = Pool("Far guns", 24, true);
            foreach (var s in farGuns)
            {
                s.minDistance = 10f;
                s.maxDistance = 250f;           // shots carry much further than footsteps
            }
            flat = Pool("Flat", 16, false);
            placed = Pool("Placed", 32, true);
            swipes = Pool("Swipes", 24, true);
        }

        void OnDestroy()
        {
            if (me == this)
                me = null;
        }

        AudioSource[] Pool(string what, int count, bool inWorld)
        {
            var all = new AudioSource[count];
            for (var i = 0; i < count; i++)
            {
                var go = new GameObject(what);
                go.transform.SetParent(transform, false);
                var s = all[i] = go.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = inWorld ? 1f : 0f;
                s.minDistance = 6f;
                s.maxDistance = 60f;
                s.dopplerLevel = 0f;
                s.priority = inWorld ? 128 : 32;
            }
            return all;
        }

        void Sound(AudioSource s, AudioClip clip, float decibels, float pitch)
        {
            s.clip = clip;
            s.volume = Mathf.Min(Calc.Loudness(decibels), 1f);
            s.pitch = pitch;
            s.Play();
        }

        static bool Find(string sound, out AudioClip clip)
        {
            clip = null;
            if (!me)
                return false;
            if (me.clips.TryGetValue(sound, out clip))
                return true;
            Debug.LogWarning("Missing sound " + sound);
            return false;
        }

        static AudioSource Free(AudioSource[] pool)
        {
            foreach (var s in pool)
                if (!s.isPlaying)
                    return s;
            return null;
        }

        /// <summary>Somebody else's gun: recorded from further away.</summary>
        public static void ShotAt(string gun, Vector3 at)
        {
            if (!Find($"{gun}_far{Random.Range(1, FarShots + 1)}", out var clip))
                return;
            var s = me.farGuns[me.nextFar];
            me.nextFar = (me.nextFar + 1) % me.farGuns.Length;
            s.transform.position = at;
            me.Sound(s, clip, -3f, Random.Range(0.97f, 1.03f));
        }

        public static void Shot(string gun)
        {
            if (!me)
                return;
            me.take = (me.take + Random.Range(1, Shots)) % Shots;       // never the same take twice in a row
            if (!Find($"{gun}_shot{me.take + 1}", out var clip))
                return;
            var s = me.guns[me.nextGun];
            me.nextGun = (me.nextGun + 1) % me.guns.Length;             // the oldest one, which has almost faded out
            me.Sound(s, clip, -1f, Random.Range(0.98f, 1.02f));
        }

        public static void Play(string sound, float decibels = 0f, float pitch = 1f)
        {
            if (Find(sound, out var clip))
                me.Sound(Free(me.flat) ?? me.flat[0], clip, decibels, pitch);
        }

        public static void PlayAt(string sound, Vector3 at, float decibels = 0f, float pitch = 1f)
        {
            if (!Find(sound, out var clip))
                return;
            var s = Free(me.placed);
            if (s == null)
                return;                 // too many sounds at once; skip this one
            s.transform.position = at;
            me.Sound(s, clip, decibels, pitch);
        }

        /// <summary>Stops everything that's sounding, except what Loop started.</summary>
        public static void Quiet()
        {
            foreach (var pool in new[] { me.guns, me.farGuns, me.flat, me.placed, me.swipes })
                foreach (var s in pool)
                    s.Stop();
        }

        /// <summary>A sound that never stops, on this object. Heard everywhere, or only within `far` metres.</summary>
        public static AudioSource Loop(GameObject on, string sound, float decibels, float near = 1.6f, float far = 0f)
        {
            if (!Find(sound, out var clip))
                return null;
            var s = on.AddComponent<AudioSource>();
            s.clip = clip;
            s.loop = true;
            s.dopplerLevel = 0f;
            s.volume = Calc.Loudness(decibels);
            if (far > 0f)
            {
                s.spatialBlend = 1f;
                s.minDistance = near;
                s.maxDistance = far;
                s.rolloffMode = AudioRolloffMode.Linear;
            }
            s.Play();
            return s;
        }

        /// <summary>
        /// A zombie swinging at someone. Always plays. The more swipes near this one are already sounding, the quieter
        /// it is, so a whole crowd together is about as loud as one or two.
        /// </summary>
        public static void SwipeAt(string sound, Vector3 at, float pitch)
        {
            if (!Find(sound, out var clip))
                return;
            var crowd = 1;
            foreach (var q in me.swipes)
                if (q.isPlaying && Vector3.Distance(q.transform.position, at) < 6f)
                    crowd++;
            var s = me.swipes[me.nextSwipe];
            me.nextSwipe = (me.nextSwipe + 1) % me.swipes.Length;
            s.transform.position = at;
            me.Sound(s, clip, SwipeLoudness - 10f * Mathf.Log10(crowd), pitch);
        }
    }
}
