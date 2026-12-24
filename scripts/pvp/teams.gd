class_name Teams
## The two PvP teams. Change names and colors here; everything else reads them from this list.
##   color   names, scores and the minimap
##   look    the soldier's model and the arms you see, one of SoldierLooks.LIST

const LIST := [
	{"name": "IDF", "color": Color(0.36, 0.66, 1.0), "look": "idf"},
	{"name": "PLO", "color": Color(1.0, 0.36, 0.30), "look": "plo"},
]


static func title(team: int) -> String:
	return LIST[team]["name"]


static func color(team: int) -> Color:
	return LIST[team]["color"]


static func other(team: int) -> int:
	return 1 - team

