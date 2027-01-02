using System;
using System.Collections;
using System.Collections.Generic;
using DeadSixGraphics;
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

        /// <summary>
        /// For maps with holes in their edge: how far from the middle you can go, in every direction. Walls you can't see stand
        /// there, and nobody starts or walks behind them. 0 for none.
        /// </summary>
        protected virtual float Edge => 0f;

        /// <summary>The scene you go to from the pause menu.</summary>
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
            Loading.Begin(SceneManager.GetActiveScene().name);          // it's usually there already
            foreach (var cam in FindObjectsByType<Camera>(FindObjectsInactive.Exclude))
                cam.gameObject.SetActive(false);        // the one that shows the map before you press Play
            // a camera that sees nothing until yours is there: without any, Unity writes "No cameras rendering" over the loading screen
            var blank = new GameObject("Loading camera", typeof(Camera)).GetComponent<Camera>();
            blank.cullingMask = 0;
            blank.clearFlags = CameraClearFlags.SolidColor;
            blank.backgroundColor = Color.black;
            Smooth.allPixels = AllPixels;
            gameObject.AddComponent<Smooth>();
            Controls.enabled = false;
            AudioListener.pause = false;
            AudioListener.volume = 0f;
            Time.timeScale = 1f;
            Zombie.anyHitKills = false;
            Zombie.newSpot = null;
            new GameObject("Sounds").AddComponent<Sfx>();
            new GameObject("Effects").AddComponent<Fx>();
            hud = Hud.Create();
            yield return null;

            Loading.Step("The map", 0.05f);
            yield return Load();
            Loading.Step("Light and reflections", 0.6f);
            yield return null;
            if (Edge > 0f)
            {
                Corners.Fix();                          // Downtown's walls
                Floors.Fix();                           // and the tiles in its shops
            }
            foreach (var probe in FindObjectsByType<ReflectionProbe>(FindObjectsInactive.Exclude))
                probe.RenderProbe();
            CloseEdge();
            yield return FindWalkable(Walkable);
            Loading.Step("You", 0.8f);
            yield return null;
            player = Player.Create(start.position, start.eulerAngles.y);
            Destroy(blank.gameObject);
            Prey.All.Clear();
            Prey.All.Add(player);
            player.guns.Hit += hud.ShowHit;
            hud.player = player;
            if (MapSize > 0f)
            {
                map = Minimap.Create(hud, player, MapCenter, MapSize);
                hud.MakeRoom(Minimap.Bottom);
                Loading.Step("The little map", 0.84f);
                yield return map.TakePicture();
            }
            Loading.Step("The rules", 0.86f);
            SetUp();
            yield return WarmUp();

            Loading.Done();
            Prefs.Save();                               // also sets the volume
            Controls.enabled = ready = true;
            Lock(true);
            Begin();
            DeadSixGraphics.WorldLook.Attach(player.view);
            FromBehind = ThirdPerson.wanted;
            // Check exact types here. Raids inherit from PvP and have their own host-only F1 tools.
            var mode = GetType();
            studioMode = !Net.Online && (mode == typeof(RangeGame) || mode == typeof(HubGame) || mode == typeof(PvpGame));
        }

        void CloseEdge()
        {
            const float tall = 60f, thick = 1f;
            for (var i = 0; i < 4 && Edge > 0f; i++)
            {
                var wall = new GameObject("Edge") { layer = Layers.World }.AddComponent<BoxCollider>();
                wall.transform.SetParent(transform, false);
                wall.transform.SetPositionAndRotation(Quaternion.Euler(0, i * 90f, 0) * Vector3.forward * (Edge + thick / 2f), Quaternion.Euler(0, i * 90f, 0));
                wall.size = new Vector3(Edge * 2f + thick * 2f, tall, thick);
            }
            Physics.SyncTransforms();
        }

        /// <summary>For maps that aren't all in the scene: puts the rest there. Nobody is in it yet, and the screen is black.</summary>
        /// <summary>Never draw this place with fewer pixels to keep it quick.</summary>
        protected virtual bool AllPixels => false;
        protected virtual IEnumerator Load() { yield break; }

        /// <summary>The part of the world people and zombies can walk in.</summary>
        protected virtual Bounds Walkable => new Bounds(Vector3.zero, Edge > 0f ? new Vector3(Edge * 2f, 60, Edge * 2f) : new Vector3(400, 60, 400));

        /// <summary>You're in the map, but the screen is still black.</summary>
        protected virtual void SetUp() { }

        /// <summary>The game starts now.</summary>
        protected virtual void Begin() { }

        /// <summary>Every frame while the game is running and not paused.</summary>
        protected abstract void Play(float dt);

        protected virtual void OnDestroy()
        {
            if (!began)
                return;
            walkable.Remove();
            Controls.enabled = true;
            Controls.legsOnly = false;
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
                Fx.MuzzleLight(ahead, Vector3.forward);
                Loading.Step("Guns and people", Mathf.Lerp(0.88f, 1f, (i + 1f) / player.guns.Count));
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
        IEnumerator FindWalkable(Bounds all)
        {
            var sources = new List<NavMeshBuildSource>();
            // things that move around cut their own hole, wherever they are
            var movable = new List<NavMeshBuildMarkup>();
            foreach (var o in FindObjectsByType<NavMeshObstacle>(FindObjectsInactive.Include))
                movable.Add(new NavMeshBuildMarkup { root = o.transform, ignoreFromBuild = true });
            NavMeshBuilder.CollectSources(all, 1 << Layers.World | 1 << Layers.Glass, NavMeshCollectGeometry.PhysicsColliders, 0, movable, sources);     // nobody plans a way through a window
            var size = NavMesh.GetSettingsByIndex(0);
            size.agentRadius = 0.4f;
            size.agentHeight = 1.8f;
            size.agentClimb = 0.35f;
            // in the background: in the city it takes a while, and the game would stand still
            var data = new NavMeshData(size.agentTypeID);
            var work = NavMeshBuilder.UpdateNavMeshDataAsync(data, size, sources, all);
            while (!work.isDone)
            {
                Loading.Step("Where people can walk", Mathf.Lerp(0.62f, 0.8f, work.progress));
                yield return null;
            }
            walkable = NavMesh.AddNavMeshData(data);
        }

        void Update()
        {
            if (!ready)
                return;
            bool handled = studioMode && StudioKeys();
            if (!handled && Controls.Pause)
            {
                if (ItemMenu.Shut())
                {
                }
                else if (menu)
                    Menu(false);
                else if (paused || !Shut())
                    Lock(paused);
            }
            if (Controls.ChangeView && !menu)
            {
                FromBehind = !FromBehind;
                hud.Say(FromBehind ? "Third person. Y: other shoulder, P: back to your eyes" : "First person");
            }
            HoldMouse();
            LookDown();
            if (!paused || !StopsTime)
                Play(Time.deltaTime);
        }

        // The debug menu of the modes that have no menu of their own (the shooting range, the motel, PvP alone). Not in online
        // games: what it changes is only on this computer.
        bool studioMode;
        DebugMenu studio;

        /// <summary>For a mode to add its own categories to the debug menu that every mode has.</summary>
        protected virtual void DebugRows(DebugMenu menu) { }

        bool StudioKeys()
        {
            bool open = studio && studio.Open;
            if (!Net.Online && !paused && (open || !menu) && DebugMenu.Unlock() is string message)
                hud.Say(message);
            if (open)
            {
                if (Net.Online || paused || !CanPlay || !DebugMenu.Available || Controls.Pause || DebugMenu.KeyPressed)
                    CloseStudio();
                return true;
            }
            if (Net.Online || paused || menu || !CanPlay || !DebugMenu.KeyPressed)
                return false;
            if (!studio)
            {
                studio = DebugMenu.Create(() =>
                    $"{WorldLook.Label}    {Screen.width} x {Screen.height}    Render {Smooth.Scale:P0}    FOV {player.view.fieldOfView:0}°\n" +
                    $"CPU {Smooth.Game:0.0} ms    GPU {Smooth.Card:0.0} ms    Speed {Speed:0.00}x", () => { });
                var armed = !player.guns.stowed;        // in the motel your gun stays put away
                studio.Category("Player");
                DebugTools.You(studio, this, player, armed);
                studio.Row(true, ("Teleport to start", () => player.move.Teleport(start.position, start.eulerAngles.y)));
                if (armed)
                {
                    DebugTools.Zombies(studio, player);
                    DebugTools.Perks(studio, player);
                }
                DebugTools.Models(studio, player);
                DebugRows(studio);
                DebugTools.Graphics(studio);
                studio.Category("Motion");
                studio.Section("Motion test");
                studio.Slide("Game speed", .25f, 2f, () => Speed, x => Speed = x, x => $"{x:0.00}x", true);
                studio.Row(true, ("Slow motion", () => Speed = .5f), ("Reset speed", () => Speed = 1f));
                DebugTools.Tuning(studio, hud.Say);
                studio.Close("Close and reset speed   (F1 / Esc)", CloseStudio);
            }
            Menu(true);
            studio.Show(true);
            return true;
        }

        void CloseStudio()
        {
            Speed = 1f;
            studio.Show(false);
            Menu(false);
        }

        // ================================================================= third person
        ThirdPerson behind;

        /// <summary>You watch yourself over your shoulder, in any mode. It's remembered until you close the game.</summary>
        public bool FromBehind
        {
            get => FreeCam.On ? FreeCam.After : behind;
            set
            {
                ThirdPerson.wanted = value;
                if (FreeCam.On)
                    FreeCam.After = value;          // the free camera needs your soldier to be there: this counts once it's off
                else
                    Watch(value);
            }
        }

        /// <summary>Makes the soldier that shows you and its camera, or takes them away. What you chose stays what it was.</summary>
        public bool Watched
        {
            get => behind;
            set
            {
                if (value == (bool)behind)
                    return;
                if (value)
                    behind = ThirdPerson.Create(player);
                else
                {
                    Destroy(behind.gameObject);
                    behind = null;
                }
            }
        }

        void Watch(bool on) => Watched = on;

        // ================================================================= falling out of the map
        const float Bottom = -12f;                  // nothing you can stand on is this low
        Vector3? stood;                             // the last place you stood

        void LookDown()
        {
            var move = player.move;
            if (move.grounded && player.alive)
                stood = player.transform.position;
            if (move.flying || player.transform.position.y > Bottom)
                return;
            move.Teleport(stood ?? start.position, move.yaw);
            if (player.alive)
                FellOut();
        }

        /// <summary>You fell out of the map, and lie where you last stood.</summary>
        protected virtual void FellOut()
        {
            if (!player.vitals.god)
                player.SetHealth(0f, 0f);
        }

        /// <summary>The button at the bottom of the pause menu.</summary>
        void Leave()
        {
            if (!MayLeave())
                return;
            Prefs.Save();
            Leaving();
            Loading.Go(OtherScene);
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

        PauseMenu pause;

        /// <summary>Put choices of your own in the pause menu.</summary>
        protected virtual void PauseRows(PauseMenu menu) { }

        /// <summary>What it says on the button to leave.</summary>
        protected virtual string LeaveWords => "Main menu";

        /// <summary>Can you close the whole game from the pause menu?</summary>
        protected virtual bool MayQuit => true;

        /// <summary>You pressed the button to leave. False if you should think about it first.</summary>
        protected virtual bool MayLeave() => true;

        /// <summary>You're on your way to the menu.</summary>
        protected virtual void Leaving() { }

        void OnApplicationFocus(bool focused)
        {
            if (!focused && studio && studio.Open)
                CloseStudio();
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
            if (paused && !pause)
                pause = PauseMenu.Open(() => Lock(true), PauseRows, () => LeaveWords, Leave, MayQuit);
            else if (!paused && pause)
            {
                Destroy(pause.gameObject);
                pause = null;
                Prefs.Save();
            }
        }
    }
}
