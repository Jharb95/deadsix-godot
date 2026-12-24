extends Node
## Online play: hosting, joining with a code, the lobby, and starting the game.
##
## How it connects: the host opens a game on UDP port 24567 and asks the router to
## open that port (UPnP, works on most home routers). The join code is the host's
## internet address + port written as 10 letters and numbers, so no server is needed.
## Friends on the same Wi-Fi can always join (the host is shown a local code too).
## If a friend can't connect from outside, the host may need to forward UDP port
## 24567 on their router by hand.

signal players_changed
signal code_ready(code: String, local_code: String, upnp_ok: bool)
signal joined
signal failed(message: String)
signal left(message: String)
signal waiting                      # you asked to go in, but the host is at home
signal peer_loaded(id: int)         # host: this player's map has loaded

const PORT := 24567
const MAX_PLAYERS := 4            # in Zombies
const MAX_PVP := 8
const MAX_RAID := 25           # as many as a city in ROB RUN
const ALPHABET := "0123456789ABCDEFGHJKMNPQRSTVWXYZ"   # no I, L, O, U (easy to read out)

var players := {}            # peer id -> {"name": String}
var online := false
var in_game := false
var mode := "zombies"       # or "pvp" or "raid", which people can join and leave at any time
var max_players := MAX_PLAYERS
var join_code := ""
var local_code := ""
var upnp_ok := false
var loaded := {}             # peers that finished loading the map (host keeps track)

var _upnp: UPNP
var _packed_map := PackedByteArray()      # the map being played, if it's from the level builder
var _thread: Thread


func _ready() -> void:
	process_mode = Node.PROCESS_MODE_ALWAYS
	multiplayer.peer_connected.connect(_on_peer_connected)
	multiplayer.peer_disconnected.connect(_on_peer_disconnected)
	multiplayer.connected_to_server.connect(_on_connected)
	multiplayer.connection_failed.connect(func(): _fail("Couldn't reach that game. Check the code, or ask the host to forward UDP port %d." % PORT))
	multiplayer.server_disconnected.connect(func(): _drop("The host left the game."))


func my_id() -> int:
	return multiplayer.get_unique_id() if online else 1


func is_host() -> bool:
	return not online or multiplayer.is_server()


func my_name() -> String:
	return Settings.player_name if Settings.player_name != "" else "Player"


# ---------------------------------------------------------------- hosting
func host(most := MAX_PLAYERS) -> Error:
	leave()
	max_players = most
	var peer := ENetMultiplayerPeer.new()
	var err := peer.create_server(PORT, most - 1)
	if err != OK:
		_fail("Couldn't open a game on port %d (is another copy of the game hosting?)." % PORT)
		return err
	multiplayer.multiplayer_peer = peer
	online = true
	players = {1: {"name": my_name()}}
	local_code = encode(_local_ip(), PORT)
	join_code = ""
	players_changed.emit()
	# asking the router can take a few seconds, so do it in the background
	_thread = Thread.new()
	_thread.start(_open_router_port)
	return OK


func _open_router_port() -> void:
	var u := UPNP.new()
	var ok := false
	var ext := ""
	if u.discover(2000, 2) == UPNP.UPNP_RESULT_SUCCESS and u.get_gateway() and u.get_gateway().is_valid_gateway():
		if u.add_port_mapping(PORT, PORT, "DEAD SIX", "UDP") == UPNP.UPNP_RESULT_SUCCESS:
			ok = true
			ext = u.query_external_address()
	call_deferred("_router_done", u, ok, ext)


func _router_done(u: UPNP, ok: bool, ext: String) -> void:
	if _thread:
		_thread.wait_to_finish()
		_thread = null
	_upnp = u if ok else null
	upnp_ok = ok and ext != ""
	join_code = encode(ext, PORT) if upnp_ok else local_code
	code_ready.emit(join_code, local_code, upnp_ok)


func _local_ip() -> String:
	for ip in IP.get_local_addresses():
		if ip.count(".") == 3 and not ip.begins_with("127.") and not ip.begins_with("169.254."):
			if ip.begins_with("192.168.") or ip.begins_with("10.") or ip.begins_with("172."):
				return ip
	return "127.0.0.1"


# ---------------------------------------------------------------- joining
func join(code_or_ip: String) -> Error:
	leave()
	var addr := decode(code_or_ip)
	if addr.is_empty():
		_fail("That code doesn't look right. It's 10 letters and numbers, like 4KX9P-2M7QD.")
		return ERR_INVALID_PARAMETER
	var peer := ENetMultiplayerPeer.new()
	var err := peer.create_client(addr["ip"], addr["port"])
	if err != OK:
		_fail("Couldn't start connecting.")
		return err
	multiplayer.multiplayer_peer = peer
	online = true
	return OK


func _on_connected() -> void:
	_lenient(1)
	_register.rpc_id(1, my_name())
	joined.emit()


@rpc("any_peer", "reliable")
func _register(player_name: String) -> void:
	if not multiplayer.is_server():
		return
	var id := multiplayer.get_remote_sender_id()
	var late := in_game and mode != "zombies"
	if (in_game and not late) or players.size() >= max_players:
		_kick.rpc_id(id, "That game is full or already started.")
		return
	players[id] = {"name": player_name.strip_edges().left(16)}
	_sync_players.rpc(players)
	players_changed.emit()
	if late:
		_start.rpc_id(id, Settings.map_id, _packed_map, mode)


@rpc("authority", "reliable")
func _kick(message: String) -> void:
	_drop(message)


@rpc("authority", "reliable")
func _sync_players(list: Dictionary) -> void:
	players = list
	players_changed.emit()


func _on_peer_connected(id: int) -> void:
	_lenient(id)


## Don't drop someone whose game freezes for a few seconds (loading a map, a slow PC).
func _lenient(id: int) -> void:
	var p := multiplayer.multiplayer_peer as ENetMultiplayerPeer
	if p and (id == 1 or multiplayer.is_server()):      # friends only connect to the host, not to each other
		var pp := p.get_peer(id)
		if pp:
			pp.set_timeout(64, 20000, 60000)


func _on_peer_disconnected(id: int) -> void:
	if players.erase(id):
		if multiplayer.is_server():
			_sync_players.rpc(players)
		players_changed.emit()
	loaded.erase(id)
	var g := get_tree().current_scene
	if g and g.has_method("on_peer_left"):
		g.on_peer_left(id)


# ---------------------------------------------------------------- starting
## Host only: everyone loads the map and the game starts.
func start_game(map_id: String, p_mode := "zombies") -> void:
	if not multiplayer.is_server():
		return
	in_game = true
	loaded = {}
	# a map from the level builder only exists on this computer, so send it along
	var custom := LevelData.load_map(map_id) if LevelData.is_custom(map_id) else {}
	_packed_map = LevelData.to_text(custom).to_utf8_buffer().compress(FileAccess.COMPRESSION_DEFLATE) if not custom.is_empty() else PackedByteArray()
	_start.rpc(map_id, _packed_map, p_mode)


@rpc("authority", "call_local", "reliable")
func _start(map_id: String, custom: PackedByteArray, p_mode: String) -> void:
	in_game = true
	mode = p_mode
	if not custom.is_empty() and not multiplayer.is_server():
		var text := custom.decompress_dynamic(4 << 20, FileAccess.COMPRESSION_DEFLATE).get_string_from_utf8()
		LevelData.received[map_id] = LevelData.parse(text)
	Settings.map_id = map_id
	if mode == "raid":
		var scene := get_tree().current_scene
		if scene and scene.has_method("raid_opened") and not scene.raid_opened():
			in_game = false             # still packing at home; they ask to be let in later
			return
		Loading.go("res://scenes/raid.tscn", map_id)
		return
	get_tree().change_scene_to_file("res://scenes/pvp.tscn" if mode == "pvp" else "res://scenes/zombies.tscn")


## Each player tells the host when their map has loaded.
func report_loaded() -> void:
	if not online:
		return
	if multiplayer.is_server():
		loaded[1] = true
	else:
		_loaded.rpc_id(1)


@rpc("any_peer", "reliable")
func _loaded() -> void:
	var id := multiplayer.get_remote_sender_id()
	loaded[id] = true
	peer_loaded.emit(id)


func all_loaded() -> bool:
	for id in players:
		if not loaded.has(id):
			return false
	return true


# ---------------------------------------------------------------- raids: people go home and come back while the host's city goes on
## What you want to be: "squad" (with the host), "rival" or "cop".
func tell_role(role: String) -> void:
	if online and not multiplayer.is_server():
		_role.rpc_id(1, role)


@rpc("any_peer", "reliable")
func _role(role: String) -> void:
	var id := multiplayer.get_remote_sender_id()
	if multiplayer.is_server() and players.has(id) and role in ["squad", "rival", "cop"]:
		players[id]["role"] = role


## From the home base: let me into the city that's being played right now.
func ask_in() -> void:
	if online and not multiplayer.is_server():
		_let_in.rpc_id(1)


@rpc("any_peer", "reliable")
func _let_in() -> void:
	var id := multiplayer.get_remote_sender_id()
	if multiplayer.is_server() and players.has(id):
		if in_game and mode == "raid":
			_start.rpc_id(id, Settings.map_id, _packed_map, mode)
		else:
			_not_yet.rpc_id(id)


@rpc("authority", "reliable")
func _not_yet() -> void:
	waiting.emit()


# ---------------------------------------------------------------- leaving
func leave() -> void:
	if _thread:
		_thread.wait_to_finish()
		_thread = null
	if _upnp:
		_upnp.delete_port_mapping(PORT, "UDP")
		_upnp = null
	if multiplayer.multiplayer_peer and not (multiplayer.multiplayer_peer is OfflineMultiplayerPeer):
		multiplayer.multiplayer_peer.close()
	multiplayer.multiplayer_peer = OfflineMultiplayerPeer.new()
	online = false
	in_game = false
	players = {}
	loaded = {}
	join_code = ""
	mode = "zombies"
	max_players = MAX_PLAYERS


func _fail(message: String) -> void:
	leave()
	failed.emit(message)


func _drop(message: String) -> void:
	var was_in_game := in_game
	leave()
	var scene := get_tree().current_scene
	if scene and scene.has_method("on_host_lost"):      # raids and the home base carry on by themselves
		scene.on_host_lost(message)
		return
	left.emit(message)
	if was_in_game:
		Engine.time_scale = 1.0
		get_tree().paused = false
		get_tree().change_scene_to_file("res://scenes/main_menu.tscn")
		Settings.set_meta("menu_message", message)


func _exit_tree() -> void:
	leave()


# ---------------------------------------------------------------- join codes
## IPv4 address + port -> "4KX9P-2M7QD" (48 bits as 10 base-32 characters).
static func encode(ip: String, port: int) -> String:
	var parts := ip.split(".")
	if parts.size() != 4:
		return ""
	var n := 0
	for p in parts:
		n = (n << 8) | (int(p) & 255)
	n = (n << 16) | (port & 0xFFFF)
	var s := ""
	for i in 10:
		s = ALPHABET[n & 31] + s
		n >>= 5
	return s.substr(0, 5) + "-" + s.substr(5)


## Accepts a join code, or a plain address like 192.168.1.20 (or 1.2.3.4:24567).
static func decode(code: String) -> Dictionary:
	var c := code.strip_edges().to_upper()
	if c.count(".") == 3:
		var hp := c.split(":")
		return {"ip": hp[0], "port": int(hp[1]) if hp.size() > 1 else PORT}
	c = c.replace("-", "").replace(" ", "").replace("O", "0").replace("I", "1").replace("L", "1")
	if c.length() != 10:
		return {}
	var n := 0
	for ch in c:
		var v := ALPHABET.find(ch)
		if v < 0:
			return {}
		n = (n << 5) | v
	var port := n & 0xFFFF
	n >>= 16
	var ip := "%d.%d.%d.%d" % [(n >> 24) & 255, (n >> 16) & 255, (n >> 8) & 255, n & 255]
	return {"ip": ip, "port": port}
