using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DeadSix
{
    /// <summary>
    /// What every way to play has in common: loading behind a black screen, putting you in the map, working out where zombies
    /// can walk, and pausing. The shooting range is RangeGame, zombies mode is ZombiesGame.
    /// </summary>
    public abstract class GameBase : MonoBehaviour
    {
        public Transform start;             // where you begin

        protected Player player;
        protected Hud hud;
        protected bool paused, ready;
        protected Minimap map;              // null if this mode has none
        NavMeshDataInstance walkable;

        /// <summary>The kinds of zombies this mode uses. They're loaded before you start.</summary>
        protected virtual string[] Zombies => new[] { "walker", "runner", "brute" };

        /// <summary>How many metres of the world the map in the corner has a picture of; 0 for no map.</summary>
        protected virtual float MapSize => 0f;

        /// <summary>The middle of that picture.</summary>
        protected virtual Vector3 MapCenter => Vector3.zero;

        /// <summary>The scene the M key goes to while paused.</summary>
        protected virtual string OtherScene => "Menu";

        /// <summary>
        /// Every mode can be played on the same map: the menu says here which one it wants, and that one takes the place of the
        /// one that was saved in the scene.
        /// </summary>
        public static Type wanted;

        bool began;

        void Awake()
        {
            var want = wanted;
            wanted = null;
            if (want == null || want == GetType())
                return;
            enabled = false;
            var other = (GameBase)gameObject.AddComponent(want);
            other.start = start;
            other.TakeOver(this);
            Destroy(this);
        }

        /// <summary>You're played instead of this one: take what you need from it.</summary>
        protected virtual void TakeOver(GameBase from) { }

        IEnumerator Start()
        {
            began = true;
            foreach (var cam in FindObjectsByType<Camera>(FindObjectsInactive.Exclude))
                cam.gameObject.SetActive(false);        // the one that shows the map before you press Play
            // a camera that sees nothing until yours is there: without any, Unity writes "No cameras rendering" over the loading screen
            var blank = new GameObject("Loading camera", typeof(Camera)).GetComponent<Camera>();
            blank.cullingMask = 0;
            blank.clearFlags = CameraClearFlags.SolidColor;
            blank.backgroundColor = Color.black;
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 1;
            Controls.enabled = false;
            AudioListener.pause = false;
            AudioListener.volume = 0f;
            Time.timeScale = 1f;
            Zombie.anyHitKills = false;
            Zombie.newSpot = null;
            new GameObject("Sounds").AddComponent<Sfx>();
            new GameObject("Effects").AddComponent<Fx>();
            hud = Hud.Create();
            hud.Cover(true);
            Application.logMessageReceived += Watch;
            yield return null;

            yield return Load();
            foreach (var probe in FindObjectsByType<ReflectionProbe>(FindObjectsInactive.Exclude))
                probe.RenderProbe();
            walkable = NavMesh.AddNavMeshData(FindWalkable(Walkable));
            player = Player.Create(start.position, start.eulerAngles.y);
            Destroy(blank.gameObject);
            Prey.All.Clear();
            Prey.All.Add(player);
            player.guns.Hit += hud.ShowHit;
            hud.player = player;
            hud.OtherMode("go to the main menu");
            if (MapSize > 0f)
            {
                map = Minimap.Create(hud, player, MapCenter, MapSize);
                hud.MakeRoom(Minimap.Bottom);
                yield return map.TakePicture();
            }
            SetUp();
            yield return WarmUp();

            Application.logMessageReceived -= Watch;
            hud.Cover(false);
            Prefs.Save();                               // also sets the volume
            Controls.enabled = ready = true;
            Lock(true);
            Begin();
        }

        /// <summary>For maps that aren't all in the scene: puts the rest there. Nobody is in it yet, and the screen is black.</summary>
        protected virtual IEnumerator Load() { yield break; }

        /// <summary>The part of the world people and zombies can walk in.</summary>
        protected virtual Bounds Walkable => new Bounds(Vector3.zero, new Vector3(400, 60, 400));

        /// <summary>You're in the map, but the screen is still black.</summary>
        protected virtual void SetUp() { }

        /// <summary>The game starts now.</summary>
        protected virtual void Begin() { }

        /// <summary>Every frame while the game is running and not paused.</summary>
        protected abstract void Play(float dt);

        string broken;                      // the first thing that went wrong while loading

        void Watch(string words, string trace, LogType kind)
        {
            if (kind != LogType.Exception || broken != null)
                return;
            broken = words + "\n" + trace.Substring(0, Mathf.Min(trace.Length, 700));
            hud.Broken(broken);
        }

        protected virtual void OnDestroy()
        {
            Application.logMessageReceived -= Watch;
            if (!began)
                return;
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
            var shown = new List<Zombie>();
            foreach (var kind in Zombies)
                shown.Add(Zombie.Spawn(kind, ahead + Vector3.right * shown.Count, player, false));
            player.guns.left.ShowAll(true);
            var things = WarmUpThings(ahead);
            player.guns.Carry(System.Array.ConvertAll(WeaponData.All, w => w.id));      // every gun, one after the other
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
            player.guns.left.ShowAll(false);
            foreach (var z in shown)
                Destroy(z.gameObject);
            foreach (var t in things)
                Destroy(t);
            WarmedUp();
            Fx.Clean();
            Sfx.Quiet();
            yield return null;
        }

        protected virtual List<GameObject> WarmUpThings(Vector3 at) => new List<GameObject>();

        /// <summary>Give the player their guns with player.guns.Carry: right now they carry all of them.</summary>
        protected abstract void WarmedUp();

        /// <summary>Works out where zombies can walk, from the solid things in the scene.</summary>
        static NavMeshData FindWalkable(Bounds all)
        {
            var sources = new List<NavMeshBuildSource>();
            // things that move around cut their own hole, wherever they are
            var movable = new List<NavMeshBuildMarkup>();
            foreach (var o in FindObjectsByType<NavMeshObstacle>(FindObjectsInactive.Include))
                movable.Add(new NavMeshBuildMarkup { root = o.transform, ignoreFromBuild = true });
            NavMeshBuilder.CollectSources(all, 1 << Layers.World, NavMeshCollectGeometry.PhysicsColliders, 0, movable, sources);
            var size = NavMesh.GetSettingsByIndex(0);
            size.agentRadius = 0.4f;
            size.agentHeight = 1.8f;
            size.agentClimb = 0.35f;
            return NavMeshBuilder.BuildNavMeshData(size, sources, all, Vector3.zero, Quaternion.identity);
        }

        void Update()
        {
            if (!ready)
            {
                if (broken != null && Controls.Pressed(Key.M))
                {
                    Net.Leave();
                    SceneManager.LoadScene("Menu");
                }
                return;
            }
            if (Controls.Pause)
            {
                if (menu)
                    Menu(false);
                else if (paused || !Shut())
                    Lock(paused);
            }
            else if (paused && !menu && Controls.Click)
            {
                Controls.UseClick();
                Lock(true);
            }
            HoldMouse();
            if (!paused || !StopsTime)
                Play(Time.deltaTime);
            if (!paused)
                return;
            WhilePaused();
            hud.Settings();
            if (!Controls.Pressed(Key.M) || !MayLeave())
                return;
            Leaving();
            SceneManager.LoadScene(OtherScene);
        }

        /// <summary>
        /// Escape closes whatever is open, and pauses when nothing is. For things on the screen that aren't a Menu: close them
        /// here and return true.
        /// </summary>
        protected virtual bool Shut() => false;

        float holdUntil;

        /// <summary>In the editor, Unity itself lets go of the mouse at every Escape. Take it back after closing a menu, or at a click.</summary>
        void HoldMouse()
        {
            if (paused || menu || Cursor.lockState == CursorLockMode.Locked || !Application.isFocused)
                return;
            if (Controls.Click)
                Controls.UseClick();
            else if (Time.unscaledTime > holdUntil)
                return;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        /// <summary>Every frame while the pause screen is up: for keys of your own (and see Hud.morePaused).</summary>
        protected virtual void WhilePaused() { }

        /// <summary>The M key was pressed while paused. False if you should think about it first.</summary>
        protected virtual bool MayLeave() => true;

        /// <summary>You're on your way to the menu.</summary>
        protected virtual void Leaving() { }

        void OnApplicationFocus(bool focused)
        {
            if (ready && !focused && !menu)
                Lock(false);
        }

        /// <summary>Can you move and shoot, when it isn't paused?</summary>
        protected virtual bool CanPlay => player.alive;

        /// <summary>False for online games: the world goes on while your pause screen is up, and Play is still called.</summary>
        protected virtual bool StopsTime => true;

        float speed = 1f;

        /// <summary>How fast time goes; for testing.</summary>
        public float Speed
        {
            get => speed;
            set
            {
                speed = value;
                if (Time.timeScale > 0f)
                    Time.timeScale = value;
            }
        }

        protected bool menu;                // a menu of the game mode itself is open, such as a bag or a team list

        /// <summary>
        /// The one way to open a menu: frees the mouse and takes the keys away from the player, while the game goes on.
        /// Escape closes it again; override this to hide what you drew (and call base.Menu).
        /// </summary>
        protected virtual void Menu(bool open)
        {
            menu = open;
            Controls.enabled = !open && CanPlay;
            Controls.UseClick();                    // the click that closed it doesn't fire
            holdUntil = Time.unscaledTime + 0.5f;
            Cursor.lockState = open ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = open;
        }

        /// <summary>Playing (the mouse looks around) or paused (the mouse is free).</summary>
        protected void Lock(bool playing)
        {
            paused = !playing;
            Controls.enabled = playing && CanPlay;
            Time.timeScale = playing || !StopsTime ? speed : 0f;
            AudioListener.pause = paused && StopsTime;
            holdUntil = Time.unscaledTime + 0.5f;
            Cursor.lockState = playing ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !playing;
            hud.ShowPaused(paused);
        }
    }
}
