using System.Collections.Generic;
using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// Plays sound effects. Sfx.Play("buy") for your own sounds, Sfx.PlayAt("zombie_groan1", position) for sounds that
    /// come from a place in the world, Sfx.Shot("ak47") for your own gun. Every .wav in Resources/Sounds is loaded
    /// once at the start, so nothing has to be fetched in the middle of a fight.
    /// Every sound is of one Kind, which has its own volume slider in the pause menu (Prefs.loud). Which kind follows from its name, see Of.
    /// </summary>
    public class Sfx : MonoBehaviour
    {
        const int Shots = 3;            // takes per gun, so a burst doesn't sound like one sound repeating
        const int FarShots = 2;         // and from further away, for everybody else's
        const float SwipeLoudness = 3f; // how loud one swipe is right next to you, in decibels

        /// <summary>What has its own volume slider. Prefs.loud and PauseMenu go by this order.</summary>
        public enum Kind { Guns, Effects, Zombies, Vehicles, Ambience, Menu }
        public static readonly int Kinds = System.Enum.GetValues(typeof(Kind)).Length;
        static readonly string[] samples = { "m4_shot1", "glass_break1", "zombie_groan1", "car_door_shut", "thunder1", "ui_click" };

        /// <summary>A sound that never stops. Its volume is what the game wants; what you hear also follows that kind's slider.</summary>
        public class Looped
        {
            readonly AudioSource source;
            readonly Kind kind;
            float loud;

            internal Looped(AudioSource source, Kind kind, float loud)
            {
                (this.source, this.kind) = (source, kind);
                volume = loud;
            }

            public float volume
            {
                get => loud;
                set
                {
                    loud = value;
                    if (source)
                        source.volume = value * Prefs.loud[(int)kind];
                }
            }

            public float pitch
            {
                get => source ? source.pitch : 1f;
                set
                {
                    if (source)
                        source.pitch = value;
                }
            }

            public void Stop()
            {
                if (source)
                    source.Stop();
            }

            /// <summary>False once the thing it was on is gone.</summary>
            public static implicit operator bool(Looped l) => l != null && l.source;
        }

        static Sfx me;
        static readonly List<Looped> loops = new List<Looped>();
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        readonly Dictionary<AudioClip, Kind> kinds = new Dictionary<AudioClip, Kind>();
        AudioSource sample;             // heard while the game is paused, for the sliders
        float sampleAt = -1f;
        AudioSource[] guns, farGuns, flat, placed, swipes;       // guns and swipes get their own, so none is ever skipped
        int nextGun, nextFar, nextSwipe, take;

        void Awake()
        {
            me = this;
            loops.Clear();
            foreach (var c in Resources.LoadAll<AudioClip>("Sounds"))
                clips[c.name] = c;
            foreach (var c in clips)
                kinds[c.Value] = Of(c.Key);
            sample = Pool("Sample", 1, false)[0];
            sample.ignoreListenerPause = true;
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

        /// <summary>
        /// Which slider a sound follows. Guns: everything of a gun that has shots (ak47_shot1, so also ak47_in). The others by how
        /// their name starts; whatever is left is a sound effect.
        /// </summary>
        Kind Of(string sound)
        {
            bool Starts(params string[] with)
            {
                foreach (var w in with)
                    if (sound.StartsWith(w))
                        return true;
                return false;
            }
            var cut = sound.IndexOf('_');
            if (cut > 0 && clips.ContainsKey(sound.Substring(0, cut) + "_shot1"))
                return Kind.Guns;
            if (Starts("zombie_", "boss_", "brute_", "torch_"))
                return Kind.Zombies;
            if (Starts("car_", "heli_"))
                return Kind.Vehicles;
            if (Starts("ambience_", "thunder"))
                return Kind.Ambience;
            if (Starts("ui_") || sound == "buy" || sound == "deny")
                return Kind.Menu;
            return Kind.Effects;
        }

        /// <summary>After a slider moved: sounds that never stop follow it at once.</summary>
        public static void Refresh()
        {
            loops.RemoveAll(l => !l);
            foreach (var l in loops)
                l.volume = l.volume;
        }

        /// <summary>Lets you hear how loud a kind is now, also while the game is paused. No kind: the whole game.</summary>
        public static void Sample(Kind? kind)
        {
            if (!me || Time.unscaledTime < me.sampleAt + 0.25f || !Find(kind.HasValue ? samples[(int)kind.Value] : "buy", out var clip))
                return;
            me.sampleAt = Time.unscaledTime;
            me.sample.clip = clip;
            me.sample.volume = Calc.Loudness(-4f) * (kind.HasValue ? Prefs.loud[(int)kind.Value] : 1f);
            me.sample.Play();
        }

        void Sound(AudioSource s, AudioClip clip, float decibels, float pitch)
        {
            s.clip = clip;
            s.volume = Mathf.Min(Calc.Loudness(decibels), 1f) * Prefs.loud[(int)kinds[clip]];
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
            if (!me)
                return;
            foreach (var pool in new[] { me.guns, me.farGuns, me.flat, me.placed, me.swipes })
                foreach (var s in pool)
                    s.Stop();
        }

        /// <summary>A sound that never stops, on this object. Heard everywhere, or only within `far` metres.</summary>
        public static Looped Loop(GameObject on, string sound, float decibels, float near = 1.6f, float far = 0f)
        {
            if (!Find(sound, out var clip))
                return null;
            var s = on.AddComponent<AudioSource>();
            s.clip = clip;
            s.loop = true;
            s.dopplerLevel = 0f;
            if (far > 0f)
            {
                s.spatialBlend = 1f;
                s.minDistance = near;
                s.maxDistance = far;
                s.rolloffMode = AudioRolloffMode.Linear;
            }
            loops.RemoveAll(l => !l);
            var looped = new Looped(s, me.kinds[clip], Calc.Loudness(decibels));
            loops.Add(looped);
            s.Play();
            return looped;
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
