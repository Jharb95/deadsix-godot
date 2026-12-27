using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace DeadSix
{
    /// <summary>
    /// A limb that was shot off. The body changes to the version in pieces (tools/gore/build.py), which looks the same but has a wound where
    /// the limb was; the limb itself becomes a small rag doll of its own, flies off the way the bullet went and stays on the ground.
    /// It sinks into the ground and disappears together with the body, whose script calls Sink and Destroy.
    /// </summary>
    public class Severed : MonoBehaviour
    {
        const float Bleeds = 2.4f;              // seconds the blood keeps coming
        const float Every = 0.05f;

        public Limb limb;
        public RagDoll doll;
        /// <summary>For the rag doll: where the cut is and which way the limb was, in the world, at the moment it came off.</summary>
        public Vector3 at, way;

        Transform stump, end;                   // the bone with the wound, on the body and on the limb
        Vector3 cutAt, cutWay;                  // the wound, in that bone's own space
        float t, next, pool = 0.7f, fell;
        bool landed;

        /// <summary>
        /// Takes it off. Null if this model has no pieces, and then nothing has changed. Do this in the pose they died in, before the rag doll.
        /// paths: the model, and what's worn on top of it.
        /// </summary>
        public static Severed Off(Limb limb, Transform model, Dictionary<string, Transform> bones, params string[] paths)
        {
            var from = limb == Limb.None ? null : Limbs.Pieces(paths[0]);
            if (!from)
                return null;
            var (bone, towards, share) = Limbs.Cut(limb);
            if (!bones.TryGetValue(bone, out var a) || !bones.TryGetValue(towards, out var b))
                return null;

            var old = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var looks = new Dictionary<string, Material>();             // the ones it wears now: they may be dyed
            foreach (var r in old)
                foreach (var m in r.sharedMaterials)
                    if (m)
                        looks[m.name] = m;

            var all = Instantiate(from);
            all.name = "Limb " + limb;
            all.transform.SetPositionAndRotation(model.position, model.rotation);
            all.transform.localScale = model.lossyScale;
            var own = SoldierLooks.Bones(all.transform);
            foreach (var (name, t) in own)
                if (t != all.transform && bones.TryGetValue(name, out var same) && same != model)
                {
                    t.localPosition = same.localPosition;
                    t.localRotation = same.localRotation;
                    t.localScale = same.localScale;
                }
            var layer = old.Length > 0 ? old[0].gameObject.layer : 0;
            Share(all, limb, model, bones, own, looks, layer, all.transform);
            foreach (var path in paths)
            {
                if (path == paths[0] || !Limbs.Pieces(path))
                    continue;
                var worn = Instantiate(Limbs.Pieces(path));
                Share(worn, limb, model, bones, own, looks, layer, all.transform);
                Destroy(worn);
            }
            // The skin at the neck also follows the bones of the chest. On a loose head those have to come along, so they now hang on it.
            var cut = own[bone];
            var top = cut;
            while (top.parent != all.transform)
                top = top.parent;
            cut.SetParent(all.transform, true);
            if (top != cut)
                top.SetParent(cut, true);
            if (model.TryGetComponent<LODGroup>(out var far))
                far.enabled = false;
            foreach (var r in old)
                r.enabled = false;

            var s = all.AddComponent<Severed>();
            s.limb = limb;
            s.at = Vector3.Lerp(a.position, b.position, share);
            s.way = (b.position - a.position).normalized;
            s.stump = a;
            s.end = own[bone];
            s.cutAt = a.InverseTransformPoint(s.at);
            s.cutWay = a.InverseTransformDirection(s.way);
            Sfx.PlayAt("limb_off" + Random.Range(1, 4), s.at, 2f, Random.Range(0.92f, 1.08f));
            Fx.Gush(s.at, s.way, 1.6f, 26);
            return s;
        }

        /// <summary>Gives the pieces of one model to the body and to the limb, and throws away the wounds it doesn't have.</summary>
        static void Share(GameObject from, Limb limb, Transform model, Dictionary<string, Transform> body, Dictionary<string, Transform> own,
            Dictionary<string, Material> looks, int layer, Transform loose)
        {
            foreach (var skin in from.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var (what, number) = Read(skin.name);
                var gone = what == "part" ? Limbs.Takes(limb, number) : what == "end";
                if (what == "" || what != "part" && number != (int)limb)
                {
                    Destroy(skin.gameObject);
                    continue;
                }
                var to = gone ? own : body;
                var mine = skin.bones;
                for (var i = 0; i < mine.Length; i++)
                    if (to.TryGetValue(mine[i].name, out var same))
                        mine[i] = same;
                skin.bones = mine;
                if (skin.rootBone && to.TryGetValue(skin.rootBone.name, out var root))
                    skin.rootBone = root;
                skin.transform.SetParent(gone ? loose : model, false);
                skin.gameObject.layer = layer;
                skin.updateWhenOffscreen = true;            // or it would vanish while lying down
                var worn = skin.sharedMaterials;
                for (var i = 0; i < worn.Length; i++)
                    if (worn[i] && looks.TryGetValue(worn[i].name, out var now))
                        worn[i] = now;
                skin.sharedMaterials = worn;
            }
        }

        /// <summary>"stump4_1" is the wound of limb 4.</summary>
        static (string what, int limb) Read(string name)
        {
            foreach (var what in new[] { "part", "stump", "end" })
                if (name.StartsWith(what) && name.Length > what.Length && char.IsDigit(name[what.Length]))
                    return (what, name[what.Length] - '0');
            return ("", 0);
        }

        /// <summary>Together with the body, into the ground.</summary>
        public void Sink(float by)
        {
            if (doll)
                doll.Freeze();
            transform.position += Vector3.down * by;
        }

        void Update()
        {
            t += Time.deltaTime;
            Land();
            if (t > Bleeds || !stump)
                return;
            next -= Time.deltaTime;
            if (next > 0f)
                return;
            next = Every;
            var left = 1f - t / Bleeds;
            var beat = 0.35f + 0.65f * Mathf.Pow(Mathf.Abs(Mathf.Sin(t * 7f)), 2f);          // the heart is still going
            var from = stump.TransformPoint(cutAt);
            Fx.Gush(from, stump.TransformDirection(cutWay), 2.6f * left * beat, 3);
            if (t < Bleeds * 0.5f)
                Fx.Gush(end.TransformPoint(cutAt), -end.TransformDirection(cutWay), 0.8f * left, 1);
            pool -= Every;
            if (pool > 0f)
                return;
            pool = 0.75f;
            Fx.Pool(from, 0.55f + t * 0.3f);
            Fx.Pool(end.TransformPoint(cutAt), 0.35f + t * 0.12f);
        }

        /// <summary>A wet thud the first time it hits the ground.</summary>
        void Land()
        {
            if (landed || !doll || !doll.Main)
                return;
            var falls = doll.Main.linearVelocity.y;
            if (fell < -1.4f && falls > fell * 0.45f)
            {
                landed = true;
                Sfx.PlayAt("limb_land" + Random.Range(1, 3), doll.Main.position, -4f, Random.Range(0.9f, 1.1f));
            }
            fell = falls;
        }
    }
}
