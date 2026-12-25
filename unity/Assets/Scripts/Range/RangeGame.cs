using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace DeadSix
{
    /// <summary>
    /// The shooting range: puts you at the firing line with every gun, and sends zombies when you ask for them.
    /// The place itself is made by the menu Dead Six, Build the shooting range (Editor/RangeBuilder.cs).
    /// </summary>
    public class RangeGame : MonoBehaviour
    {
        const int MostZombies = 24, EachTime = 6;

        public Transform start;             // where you begin
        public Transform zombieField;       // zombies rise around here...
        public Vector2 fieldSize = new Vector2(20, 14);     // ...within this many metres

        Player player;
        Hud hud;
        bool paused, runners, ready;
        readonly List<Zombie> zombies = new List<Zombie>();
        NavMeshDataInstance walkable;

        IEnumerator Start()
        {
            foreach (var cam in FindObjectsByType<Camera>(FindObjectsInactive.Exclude))
                cam.gameObject.SetActive(false);        // the one that shows the range before you press Play
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 1;
            Controls.enabled = false;
            AudioListener.pause = false;
            AudioListener.volume = 0f;
            new GameObject("Sounds").AddComponent<Sfx>();
            new GameObject("Effects").AddComponent<Fx>();
            hud = Hud.Create();
            hud.Cover(true);
            yield return null;

            foreach (var probe in FindObjectsByType<ReflectionProbe>(FindObjectsInactive.Exclude))
                probe.RenderProbe();
            walkable = NavMesh.AddNavMeshData(FindWalkable());
            player = Player.Create(start.position, start.eulerAngles.y);
            player.guns.Hit += hud.ShowHit;
            player.Died += () => StartCoroutine(StandUpAgain());
            hud.player = player;
            yield return WarmUp();

            hud.Cover(false);
            Prefs.Save();                               // also sets the volume
            Controls.enabled = ready = true;
            Lock(true);
        }

        void OnDestroy()
        {
            walkable.Remove();
            Controls.enabled = true;
            Time.timeScale = 1f;
        }

        /// <summary>
        /// Shows everything once behind a black screen, so nothing has to load the first time you see it in play.
        /// That is what caused the small freezes in the Godot version.
        /// </summary>
        IEnumerator WarmUp()
        {
            var ahead = player.transform.position + player.transform.forward * 4f;
            foreach (var kind in new[] { "walker", "runner", "brute", "boss" })
                zombies.Add(Zombie.Spawn(kind, ahead + Vector3.right * zombies.Count, player, false));
            for (var i = 0; i < player.guns.Count; i++)
            {
                player.guns.Show(i);
                Fx.Impact(ahead, Vector3.up, null, true);
                Fx.Impact(ahead, Vector3.up, null, false);
                Fx.Blood(ahead + Vector3.up, Vector3.forward, true);
                Fx.Tracer(ahead, ahead + Vector3.up * 3f);
                Fx.MuzzleLight(ahead);
                yield return null;
            }
            player.guns.Show(4);
            Clear();
            Fx.Clean();
            yield return null;
        }

        /// <summary>Works out where zombies can walk, from the solid things in the scene.</summary>
        NavMeshData FindWalkable()
        {
            var sources = new List<NavMeshBuildSource>();
            var all = new Bounds(Vector3.zero, new Vector3(400, 60, 400));
            NavMeshBuilder.CollectSources(all, 1 << Layers.World, NavMeshCollectGeometry.PhysicsColliders, 0, new List<NavMeshBuildMarkup>(), sources);
            var size = NavMesh.GetSettingsByIndex(0);
            size.agentRadius = 0.4f;
            size.agentHeight = 1.8f;
            return NavMeshBuilder.BuildNavMeshData(size, sources, all, Vector3.zero, Quaternion.identity);
        }

        void Update()
        {
            if (!ready)
                return;
            if (Controls.Pause)
                Lock(paused);
            else if (paused && Controls.Click)
            {
                Controls.UseClick();
                Lock(true);
            }
            if (paused)
            {
                hud.Settings();
                return;
            }
            if (Controls.Runners)
            {
                runners = !runners;
                hud.Say(runners ? "The next zombies run" : "The next zombies walk");
            }
            if (Controls.SendZombies)
                Send();
            if (Controls.ClearZombies)
            {
                Clear();
                Fx.Clean();
            }
            hud.zombies = 0;
            foreach (var z in zombies)
                if (z.Alive)
                    hud.zombies++;
        }

        void OnApplicationFocus(bool focused)
        {
            if (ready && !focused)
                Lock(false);
        }

        /// <summary>Playing (the mouse looks around) or paused (the mouse is free).</summary>
        void Lock(bool playing)
        {
            paused = !playing;
            Controls.enabled = playing && player.alive;
            Time.timeScale = playing ? 1f : 0f;
            AudioListener.pause = paused;
            Cursor.lockState = playing ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !playing;
            hud.ShowPaused(paused);
        }

        void Send()
        {
            for (var i = 0; i < EachTime && zombies.Count < MostZombies; i++)
            {
                var at = zombieField.TransformPoint(new Vector3(Random.Range(-0.5f, 0.5f) * fieldSize.x, 0, Random.Range(-0.5f, 0.5f) * fieldSize.y));
                if (!NavMesh.SamplePosition(at, out var spot, 3f, NavMesh.AllAreas))
                    continue;
                var dice = Random.value;
                var z = Zombie.Spawn(dice < 0.6f ? "walker" : dice < 0.85f ? "runner" : "brute", spot.position, player, runners);
                z.Gone += gone => zombies.Remove(gone);
                zombies.Add(z);
            }
        }

        void Clear()
        {
            foreach (var z in zombies.ToArray())
                Destroy(z.gameObject);
            zombies.Clear();
        }

        IEnumerator StandUpAgain()
        {
            Controls.enabled = false;
            hud.Say("They got you. Back to the firing line...");
            yield return new WaitForSeconds(2.5f);
            Clear();
            player.StandUp(start.position, start.eulerAngles.y);
            Controls.enabled = !paused;
        }
    }
}
