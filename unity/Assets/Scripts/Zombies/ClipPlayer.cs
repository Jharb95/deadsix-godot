using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace DeadSix
{
    /// <summary>
    /// Plays a model's animations by name and fades from one to the next. Used instead of an Animator Controller,
    /// so there is no state chart to keep up: the code just says what it wants to see.
    /// </summary>
    public class ClipPlayer
    {
        class Slot
        {
            public AnimationClipPlayable clip;
            public string name;
            public float weight, length;
            public bool loops;
        }

        const int Slots = 4;

        readonly Dictionary<string, AnimationClip> clips;
        readonly PlayableGraph graph;
        readonly AnimationMixerPlayable mixer;
        readonly Slot[] slots = new Slot[Slots];
        int now = -1;
        float fade;

        public ClipPlayer(Animator animator, Dictionary<string, AnimationClip> clips)
        {
            this.clips = clips;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;       // the hitboxes follow the bones
            graph = PlayableGraph.Create(animator.name);
            graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            mixer = AnimationMixerPlayable.Create(graph, Slots);
            AnimationPlayableOutput.Create(graph, "Body", animator).SetSourcePlayable(mixer);
            graph.Play();
        }

        public void Destroy()
        {
            if (graph.IsValid())
                graph.Destroy();
        }

        /// <summary>Goes up every time an animation starts.</summary>
        public int Started { get; private set; }
        /// <summary>How fast it was told to play.</summary>
        public float Speed { get; private set; }

        public string Now => now < 0 ? "" : slots[now].name;

        /// <summary>Where the current animation is, in seconds.</summary>
        public float Time => now < 0 ? 0f : (float)(slots[now].clip.GetTime() % slots[now].length);

        /// <param name="blend">seconds to fade over from what was playing</param>
        /// <param name="again">start over if it's already playing</param>
        public void Play(string name, float blend, float speed, bool loops, bool again = false, float from = 0f)
        {
            Speed = speed;
            if (Now == name && !again)
            {
                slots[now].clip.SetSpeed(speed);
                return;
            }
            Started++;
            // the free place, or the one you can see least of
            var to = 0;
            for (var i = 0; i < Slots; i++)
            {
                if (slots[i] == null)
                {
                    to = i;
                    break;
                }
                if (slots[i].weight < slots[to].weight)
                    to = i;
            }
            if (slots[to] != null)
            {
                mixer.DisconnectInput(to);
                slots[to].clip.Destroy();
            }
            var clip = clips[name];
            var s = slots[to] = new Slot { name = name, length = clip.length, loops = loops, clip = AnimationClipPlayable.Create(graph, clip) };
            s.clip.SetTime(from * clip.length);
            s.clip.SetSpeed(speed);
            graph.Connect(s.clip, 0, mixer, to);
            now = to;
            fade = blend;
            if (blend <= 0f)
            {
                foreach (var other in slots)
                    if (other != null)
                        other.weight = 0f;
                s.weight = 1f;
            }
            // Something that was just connected counts fully until it's told otherwise. Together with the old animation that is
            // twice a body: for one frame it stood twice as high.
            for (var i = 0; i < Slots; i++)
                if (slots[i] != null)
                    mixer.SetInputWeight(i, slots[i].weight);
        }

        public void Update(float dt)
        {
            if (now < 0)
                return;
            var current = slots[now];
            var was = current.weight;
            current.weight = fade <= 0f ? 1f : Mathf.Min(1f, was + dt / fade);
            var rest = was < 1f ? (1f - current.weight) / (1f - was) : 0f;
            for (var i = 0; i < Slots; i++)
            {
                var s = slots[i];
                if (s == null)
                    continue;
                if (i != now)
                    s.weight *= rest;
                mixer.SetInputWeight(i, s.weight);
                // imported animations always loop, so the ones that shouldn't are held on their last moment
                if (!s.loops && s.clip.GetTime() + dt * s.clip.GetSpeed() >= s.length - 0.01f)
                {
                    s.clip.SetSpeed(0);
                    s.clip.SetTime(s.length - 0.01f);
                }
            }
        }
    }
}
