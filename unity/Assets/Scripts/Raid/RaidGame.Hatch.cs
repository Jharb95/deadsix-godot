using System.Collections;
using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// The secret way out: steel doors in the ground of a few back alleys, always in the same places, so you can learn them. They're not on
    /// the big map and not in the list of exits. C4 opens one after a few seconds, for everybody and for the rest of the raid. Climb or
    /// step in and you're out at once: no waiting for a helicopter, unlike at the green smoke. Police can't use them.
    /// </summary>
    public partial class RaidGame
    {
        public const float HatchShows = 40f;        // metres: closer than this it's on the small map
        const float ClimbTime = 0.55f;              // seconds until the screen is black

        bool climbing;

        /// <summary>Host.</summary>
        void MakeHatches()
        {
            foreach (var (x, z, yaw) in Hatch.places)
                if (Physics.Raycast(new Vector3(x, 3f, z), Vector3.down, out var ground, 6f, 1 << Layers.World))
                    NewBox("hatch", ground.point, yaw, false, true, LockKind.Blast, "");
        }

        void MarkHatches(Minimap m)
        {
            if (cop)
                return;
            foreach (var b in boxes.Values)
                if (b.IsHatch)
                    m.Hatch(b.transform.position, b.open, ExitZone.green, HatchShows);
        }

        /// <summary>You can also just walk, jump or crawl into an open one.</summary>
        void WatchHatches()
        {
            if (cop || handsUp || Riding || Car.Mine || player.move.flying)
                return;
            foreach (var b in boxes.Values)
                if (b.IsHatch && b.open && Hatch.Over(b.transform, player.transform.position))
                {
                    ClimbDown(b);
                    return;
                }
        }

        void ClimbDown(LootBox b)
        {
            if (climbing || !Inside)
                return;
            climbing = true;
            StartCoroutine(Climb(b));
        }

        IEnumerator Climb(LootBox b)
        {
            job = null;
            byWhom = b.title;
            var hole = b.transform.position;
            // you're safe from now on: the host takes you out of the city, and nothing can hurt you here any more
            CloseMenu();
            Net.Send(new Msg("im out").Put(hole), Net.Host1);
            Me.alive = false;                       // on the host that has just happened; elsewhere word takes a moment
            player.guns.stowed = true;
            hud.Prompt("");
            Sfx.Play("rustle", -4f);
            var dark = hud.Box("Dark", Color.clear, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var eyes = new GameObject("Eyes").transform;          // stays: you look from here until you go home
            var from = player.view.transform.position;
            eyes.SetPositionAndRotation(from, Quaternion.Euler(0, player.move.yaw, 0));
            player.move.Sit(eyes, 0f);
            for (var t = 0f; t < ClimbTime && how == ""; t += Time.deltaTime)
            {
                var k = t / ClimbTime;
                var over = Vector3.Lerp(from, hole, Mathf.SmoothStep(0f, 1f, k * 1.6f));
                eyes.position = new Vector3(over.x, Mathf.Lerp(from.y, hole.y + 0.35f, k * k), over.z);
                player.move.pitch = Mathf.MoveTowards(player.move.pitch, -70f, 260f * Time.deltaTime);
                dark.color = new Color(0f, 0f, 0f, Mathf.Clamp01((k - 0.35f) / 0.55f));
                yield return null;
            }
            Sfx.Play("land", -4f);
            Finish("left");
            Destroy(dark.gameObject);               // the last screen has its own
        }
    }
}
