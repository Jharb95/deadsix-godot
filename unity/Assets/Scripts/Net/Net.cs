using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using LiteNetLib;
using LiteNetLib.Utils;
using UnityEngine;

namespace DeadSix
{
    /// <summary>Somebody in an online game.</summary>
    public class Person
    {
        public int id;
        public string name = "Player";
        public string role = "squad";       // raids: "squad" (with the host), "rival" or "cop"
        public bool loaded;                 // the host keeps track: their map is there, so they can be told things
    }

    /// <summary>How a message travels.</summary>
    public enum Way
    {
        Sure,                               // always arrives, in order
        Latest,                             // may get lost, and an old one never comes after a newer one: where everybody is
        Fast,                               // may get lost: a shot's flash
    }

    /// <summary>
    /// Online play: hosting, joining with a code, and passing messages around.
    ///
    /// The host opens a game on UDP port 24567 and asks the router to let people in (Router). The join code is the host's
    /// address, so no server is needed. Everybody only talks to the host, who passes on what's meant for others.
    /// Friends in the same house are found by calling out on the network at home, so the same code works for them.
    /// If a friend can't connect from outside, the host has to forward UDP port 24567 on the router by hand.
    ///
    /// Your own id is 1 when you host or play alone. Bots have negative ids; Net doesn't know about them.
    /// </summary>
    public static class Net
    {
        public const int Port = 24567;
        public const int MaxZombies = 4, MaxPvp = 8, MaxRaid = 25;
        public const int Host1 = 1;                     // the host's id
        public const int Everyone = 0;                  // everybody else whose map has loaded
        const int Version = 2;                          // raise it when messages change: different versions can't play together
        const string Game = "dead six unity";
        const float LookAtHome = 0.6f;                  // seconds to look for the game in the same house first
        const int GiveUp = 20000;                       // milliseconds without a sign of life: a slow computer that loads a map gets this long

        enum Kind : byte { Welcome, People, Start, Loaded, Role, AskIn, NotYet, Game }

        public static readonly SortedDictionary<int, Person> People = new SortedDictionary<int, Person>();
        public static bool Online { get; private set; }
        public static bool InGame { get; private set; }
        public static bool IsHost { get; private set; } = true;     // also when you play alone
        public static int MyId { get; private set; } = Host1;
        public static string Mode { get; private set; } = "pvp";    // "zombies", "pvp" or "raid"
        public static string Map { get; private set; } = "";
        public static int Most { get; private set; } = MaxPvp;
        public static string Code { get; private set; } = "";       // for friends anywhere; "" while the router is still thinking
        public static bool FromOutside { get; private set; }        // can people outside your home use it?

        public static event Action PeopleChanged;
        public static event Action CodeReady;
        public static event Action Joined;                  // you're connected; Started comes when there's a game to go to
        public static event Action<string> Failed;          // you couldn't host or join, and why
        public static event Action<string> Left;            // you were in, and it ended, and why
        public static event Action<string, string> Started; // everybody goes to this map, in this mode
        public static event Action NotYet;                  // you asked to be let in, but nothing is being played
        public static event Action<int> PersonLoaded;       // host: they're ready to be told things
        public static event Action<int> PersonLeft;         // host

        /// <summary>Raids: people who are at home right now shouldn't be pulled along when the host starts. Return false to stay.</summary>
        public static Func<string, bool> GoAlong;

        public static string MyName
        {
            get => PlayerPrefs.GetString("playerName", "Player");
            set
            {
                PlayerPrefs.SetString("playerName", Tidy(value));
                PlayerPrefs.Save();
            }
        }

        static NetManager net;
        static NetPeer host;                            // when you've joined somebody
        static readonly Dictionary<int, NetPeer> peers = new Dictionary<int, NetPeer>();       // host: id -> connection
        static int nextId;
        static Router router;
        static int session;                             // goes up with every game, so late answers about an old one are ignored
        static bool begun;                              // the welcome has arrived
        static IPEndPoint goal;
        static string wanted;                           // the code being looked for at home
        static float lookLeft;

        class Listener
        {
            public Action<int, Msg> hear;
            public bool anyone;
            public string name;
        }

        static readonly Dictionary<ushort, Listener> listeners = new Dictionary<ushort, Listener>();

        // ================================================================= messages
        /// <summary>What to do with this message when the host sends it. The first argument is always the host's id.</summary>
        public static void FromHost(string name, Action<int, Msg> hear) => Listen(name, hear, false);

        /// <summary>What to do with this message, whoever sends it. The first argument is the sender's id, which can't be faked.</summary>
        public static void FromAnyone(string name, Action<int, Msg> hear) => Listen(name, hear, true);

        static void Listen(string name, Action<int, Msg> hear, bool anyone)
        {
            var id = Msg.NameOf(name);
            if (listeners.TryGetValue(id, out var was) && was.name != name)
                throw new ArgumentException($"\"{name}\" and \"{was.name}\" look the same on the network. Rename one of them.");
            listeners[id] = new Listener { name = name, hear = hear, anyone = anyone };
        }

        /// <summary>Forget every message. Call it when a match ends, before the next one listens.</summary>
        public static void StopListening() => listeners.Clear();

        /// <summary>
        /// Sends to one person, or to Everyone (that's everybody but you). To yourself works too: then it's handled right away.
        /// </summary>
        public static void Send(Msg m, int to = Everyone, Way way = Way.Sure)
        {
            if (to == MyId)
            {
                Hear(MyId, m.Again());
                return;
            }
            if (!Online || net == null)
                return;
            if (!IsHost)
            {
                Post(host, Pack(to, m), way);
                return;
            }
            var pack = Pack(MyId, m);
            if (to != Everyone)
                Post(peers.TryGetValue(to, out var one) ? one : null, pack, way);
            else
                PassOn(pack, way, MyId);
        }

        /// <summary>Who: the receiver on the way to the host, the sender on the way from it.</summary>
        static NetDataWriter Pack(int who, Msg m) => Pack(who, m.name, m.Bytes, 0, m.Length);

        static NetDataWriter Pack(int who, ushort name, byte[] bytes, int from, int length)
        {
            var w = new NetDataWriter();
            w.Put((byte)Kind.Game);
            w.Put(who);
            w.Put(name);
            w.Put(bytes, from, length);
            return w;
        }

        static void PassOn(NetDataWriter pack, Way way, int not)
        {
            foreach (var p in People.Values)
                if (p.loaded && p.id != not && peers.TryGetValue(p.id, out var peer))
                    Post(peer, pack, way);
        }

        static void Post(NetPeer to, NetDataWriter pack, Way way)
        {
            if (to == null || to.ConnectionState != ConnectionState.Connected)
                return;
            var how = way == Way.Sure ? DeliveryMethod.ReliableOrdered : way == Way.Latest ? DeliveryMethod.Sequenced : DeliveryMethod.Unreliable;
            // only the sure way can cut a big message into pieces
            if (way != Way.Sure && pack.Length > to.GetMaxSinglePacketSize(how))
                how = DeliveryMethod.ReliableOrdered;
            to.Send(pack, how);
        }

        static void Hear(int from, Msg m)
        {
            if (!listeners.TryGetValue(m.name, out var l) || !l.anyone && from != Host1)
                return;
            try
            {
                l.hear(from, m);
            }
            catch (FormatException e)
            {
                Debug.LogWarning($"Dropped a broken \"{l.name}\" message from {from}: {e.Message}");
            }
        }

        // ================================================================= hosting
        /// <summary>Opens a game that friends can join. most: how many people, you included.</summary>
        public static bool Host(int most)
        {
            Leave();
            if (!Open(Port))
            {
                Failed?.Invoke($"Couldn't open a game on port {Port}. Is another copy of the game hosting?");
                return false;
            }
            Online = IsHost = begun = true;
            Most = most;
            MyId = Host1;
            nextId = Host1;
            People[MyId] = new Person { id = MyId, name = MyName, loaded = true };
            PeopleChanged?.Invoke();
            asking = Task.Run(() => Router.Open(Port, "DEAD SIX"));
            askingFor = session;
            return true;
        }

        static Task<Router> asking;
        static int askingFor;

        /// <summary>Has the router answered? Runs on the game's own thread.</summary>
        static void WatchRouter()
        {
            if (asking == null || !asking.IsCompleted)
                return;
            var done = asking.Status == TaskStatus.RanToCompletion ? asking.Result : null;
            asking = null;
            if (askingFor != session || !Online || !IsHost)
            {
                done?.Close();                  // you've stopped hosting in the meantime
                return;
            }
            router = done;
            FromOutside = done != null;
            Code = JoinCode.Make(done?.Address ?? Router.MyAddresses()[0], Port);
            CodeReady?.Invoke();
        }

        static bool Open(int port)
        {
            var on = new EventBasedNetListener();
            on.ConnectionRequestEvent += Knock;
            on.PeerConnectedEvent += Came;
            on.PeerDisconnectedEvent += Went;
            on.NetworkReceiveEvent += (peer, data, channel, how) =>
            {
                try
                {
                    Got(peer, data, how);
                }
                catch (Exception e) when (e is FormatException || e is IndexOutOfRangeException || e is ArgumentException)
                {
                    Debug.LogWarning("Dropped a broken message: " + e.Message);
                }
                finally
                {
                    data.Recycle();
                }
            };
            on.NetworkReceiveUnconnectedEvent += Called;
            net = new NetManager(on)
            {
                IPv6Enabled = false,
                DisconnectTimeout = GiveUp,
                UnconnectedMessagesEnabled = true,
                BroadcastReceiveEnabled = true,
                ReuseAddress = false,
                MaxConnectAttempts = 12,
            };
            Application.runInBackground = true;         // or the match would stop for everybody when the host looks at another window
            Runner.Make();
            session++;
            if (port == 0 ? net.Start() : net.Start(port))
                return true;
            net = null;
            return false;
        }

        // ================================================================= joining
        public static bool Join(string code)
        {
            Leave();
            var to = JoinCode.Read(code, Port);
            if (to == null)
            {
                Failed?.Invoke("That code doesn't look right. It's 10 letters and numbers, like 4KX9P-2M7QD.");
                return false;
            }
            if (!Open(0))
            {
                Failed?.Invoke("Couldn't start connecting.");
                return false;
            }
            Online = true;
            IsHost = begun = false;
            goal = to;
            // First see if it's a game in this same house: many routers don't let you reach your own address from the inside.
            wanted = JoinCode.Make(to.Address.ToString(), to.Port);
            lookLeft = LookAtHome;
            var w = new NetDataWriter();
            w.Put(Game);
            w.Put(wanted);
            net.SendBroadcast(w, Port);
            return true;
        }

        static void Connect(IPEndPoint to)
        {
            wanted = null;
            var w = new NetDataWriter();
            w.Put(Game);
            w.Put(Version);
            w.Put(MyName);
            host = net.Connect(to, w);
        }

        /// <summary>Somebody calls out on the network at home, or answers.</summary>
        static void Called(IPEndPoint from, NetPacketReader data, UnconnectedMessageType kind)
        {
            if (!data.TryGetString(out var game) || game != Game || !data.TryGetString(out var code))
                return;
            if (IsHost && Online && kind == UnconnectedMessageType.Broadcast)
            {
                if (code != Code && !Router.MyAddresses().Any(a => JoinCode.Make(a, Port) == code))
                    return;
                var w = new NetDataWriter();
                w.Put(Game);
                w.Put(code);
                net.SendUnconnectedMessage(w, from);
            }
            else if (!IsHost && wanted != null && code == wanted)
                Connect(from);
        }

        /// <summary>Host: somebody wants to come in.</summary>
        static void Knock(ConnectionRequest ask)
        {
            string no = null;
            if (!IsHost || !Online || !ask.Data.TryGetString(out var game) || game != Game || !ask.Data.TryGetInt(out var version))
                no = "That isn't a Dead Six game.";
            else if (version != Version)
                no = "You and the host have different versions of the game. Both get the newest one, then try again.";
            else if (InGame && Mode == "zombies")
                no = "That game has already started.";
            else if (People.Count >= Most)
                no = "That game is full.";
            if (no != null)
            {
                var w = new NetDataWriter();
                w.Put(no);
                ask.Reject(w);
                return;
            }
            ask.Data.TryGetString(out var name);
            var id = ++nextId;                      // never used twice, so late news about somebody who left can't hit somebody new
            var peer = ask.Accept();
            peer.Tag = id;
            peers[id] = peer;
            People[id] = new Person { id = id, name = Tidy(name) };
        }

        static void Came(NetPeer peer)
        {
            if (!IsHost || !(peer.Tag is int id))
                return;                             // you joined somebody: the welcome comes next
            var w = new NetDataWriter();
            w.Put((byte)Kind.Welcome);
            w.Put(id);
            w.Put(Most);
            Post(peer, w, Way.Sure);
            TellPeople();
            if (InGame)
                Post(peer, StartPack(), Way.Sure);
        }

        static string Tidy(string name)
        {
            // no angle brackets: Unity's text would read them as formatting
            var n = new string((name ?? "").Where(c => !char.IsControl(c) && c != '<' && c != '>').ToArray()).Trim();
            if (n.Length > 16)
                n = n.Substring(0, 16).Trim();
            return n == "" ? "Player" : n;
        }

        static void TellPeople()
        {
            var w = new NetDataWriter();
            w.Put((byte)Kind.People);
            w.Put(People.Count);
            foreach (var p in People.Values)
            {
                w.Put(p.id);
                w.Put(p.name);
                w.Put(p.role);
            }
            foreach (var peer in peers.Values)
                Post(peer, w, Way.Sure);
            PeopleChanged?.Invoke();
        }

        // ================================================================= what arrives
        static void Got(NetPeer peer, NetPacketReader data, DeliveryMethod how)
        {
            var kind = (Kind)data.GetByte();
            if (IsHost)
            {
                if (!(peer.Tag is int id) || !People.TryGetValue(id, out var who))
                    return;
                switch (kind)
                {
                    case Kind.Game:
                        var to = data.GetInt();
                        var name = data.GetUShort();
                        var bytes = data.GetRemainingBytes();
                        if (to != Host1)
                        {
                            // pass it on the way it came, with the real sender on it
                            var way = how == DeliveryMethod.Sequenced ? Way.Latest : how == DeliveryMethod.Unreliable ? Way.Fast : Way.Sure;
                            var pack = Pack(id, name, bytes, 0, bytes.Length);
                            if (to == Everyone)
                                PassOn(pack, way, id);
                            else if (People.TryGetValue(to, out var other) && other.loaded && peers.TryGetValue(to, out var p))
                                Post(p, pack, way);
                        }
                        if (to == Host1 || to == Everyone)
                            Hear(id, new Msg(name, bytes, 0, bytes.Length));
                        break;
                    case Kind.Loaded:
                        who.loaded = true;
                        PersonLoaded?.Invoke(id);
                        break;
                    case Kind.Role:
                        var role = data.GetString(16);
                        if (role == "squad" || role == "rival" || role == "cop")
                        {
                            who.role = role;
                            TellPeople();
                        }
                        break;
                    case Kind.AskIn:
                        if (InGame)
                            Post(peer, StartPack(), Way.Sure);
                        else
                            Post(peer, Only(Kind.NotYet), Way.Sure);
                        break;
                }
                return;
            }
            switch (kind)
            {
                case Kind.Welcome:
                    MyId = data.GetInt();
                    Most = data.GetInt();
                    begun = true;
                    Joined?.Invoke();
                    break;
                case Kind.People:
                    People.Clear();
                    for (var n = data.GetInt(); n > 0; n--)
                    {
                        var p = new Person { id = data.GetInt(), name = data.GetString(), role = data.GetString() };
                        People[p.id] = p;
                    }
                    PeopleChanged?.Invoke();
                    break;
                case Kind.Start:
                    Mode = data.GetString();
                    Map = data.GetString();
                    if (GoAlong != null && !GoAlong(Mode))
                        break;
                    InGame = true;
                    Started?.Invoke(Map, Mode);
                    break;
                case Kind.NotYet:
                    NotYet?.Invoke();
                    break;
                case Kind.Game:
                    var from = data.GetInt();
                    var what = data.GetUShort();
                    var rest = data.GetRemainingBytes();
                    Hear(from, new Msg(what, rest, 0, rest.Length));
                    break;
            }
        }

        static NetDataWriter Only(Kind kind)
        {
            var w = new NetDataWriter();
            w.Put((byte)kind);
            return w;
        }

        static NetDataWriter StartPack()
        {
            var w = Only(Kind.Start);
            w.Put(Mode);
            w.Put(Map);
            return w;
        }

        // ================================================================= starting, and going in and out
        /// <summary>Host, or alone: everybody goes to this map. Started is raised here too.</summary>
        public static void StartGame(string map, string mode)
        {
            if (!IsHost)
                return;
            Map = map;
            Mode = mode;
            InGame = true;
            foreach (var p in People.Values)
                p.loaded = p.id == MyId;
            foreach (var peer in peers.Values)
                Post(peer, StartPack(), Way.Sure);
            Started?.Invoke(map, mode);
        }

        /// <summary>Your map is there and you're listening: from now on you hear what's going on.</summary>
        public static void ReportLoaded()
        {
            if (Online && !IsHost)
                Post(host, Only(Kind.Loaded), Way.Sure);
        }

        /// <summary>Host: this person is out of the game for now (home from a raid), but stays connected.</summary>
        public static void Unload(int id)
        {
            if (IsHost && id != MyId && People.TryGetValue(id, out var p))
                p.loaded = false;
        }

        /// <summary>Host: nothing is being played any more.</summary>
        public static void EndGame()
        {
            if (IsHost)
                InGame = false;
        }

        public static void TellRole(string role)
        {
            if (IsHost)
            {
                if (People.TryGetValue(MyId, out var me))
                {
                    me.role = role;
                    TellPeople();
                }
                return;
            }
            var w = Only(Kind.Role);
            w.Put(role);
            Post(host, w, Way.Sure);
        }

        /// <summary>From the home base: let me into what's being played right now. Started or NotYet is the answer.</summary>
        public static void AskIn()
        {
            if (Online && !IsHost)
                Post(host, Only(Kind.AskIn), Way.Sure);
        }

        // ================================================================= leaving
        static void Went(NetPeer peer, DisconnectInfo why)
        {
            if (IsHost)
            {
                if (!(peer.Tag is int id) || !People.Remove(id))
                    return;
                peers.Remove(id);
                PersonLeft?.Invoke(id);
                TellPeople();
                return;
            }
            if (peer != host)
                return;
            if (begun)
            {
                Leave();
                Left?.Invoke(why.Reason == DisconnectReason.RemoteConnectionClose ? "The host left the game." : "The connection to the host was lost.");
                return;
            }
            var said = why.Reason == DisconnectReason.ConnectionRejected && why.AdditionalData != null && why.AdditionalData.TryGetString(out var words) ? words
                : $"Couldn't reach that game. Check the code. If it's right, the host has to forward UDP port {Port} on their router.";
            Leave();
            Failed?.Invoke(said);
        }

        /// <summary>Stop hosting, or leave the game you joined. Fine to call when you're in neither.</summary>
        public static void Leave()
        {
            session++;
            net?.Stop(true);
            net = null;
            host = null;
            router?.Close();
            router = null;
            peers.Clear();
            People.Clear();
            Online = InGame = FromOutside = false;
            IsHost = true;
            MyId = Host1;
            Code = "";
            wanted = null;
        }

        /// <summary>Once a frame: takes in what has arrived.</summary>
        static void Update(float dt)
        {
            WatchRouter();
            net?.PollEvents();
            if (net == null || wanted == null)
                return;
            lookLeft -= dt;
            if (lookLeft <= 0f)
                Connect(goal);                      // nobody at home has it: it's out on the internet
        }

        /// <summary>Lives through every change of scene and keeps Net going.</summary>
        class Runner : MonoBehaviour
        {
            static Runner me;

            public static void Make()
            {
                if (me)
                    return;
                me = new GameObject("Online").AddComponent<Runner>();
                DontDestroyOnLoad(me.gameObject);
            }

            void Update() => Net.Update(Mathf.Min(Time.unscaledDeltaTime, 0.1f));

            void OnDestroy() => Leave();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Fresh()
        {
            // In the editor these stay from the last time you pressed Play.
            Leave();
            listeners.Clear();
            asking = null;
            GoAlong = null;
            PeopleChanged = CodeReady = Joined = NotYet = null;
            Failed = Left = null;
            Started = null;
            PersonLoaded = PersonLeft = null;
        }
    }
}
