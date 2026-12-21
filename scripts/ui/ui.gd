class_name UI
## Places a control relative to a point on the screen (0..1 on each axis),
## so it stays put at any window size or in fullscreen.
##   UI.place(label, 0.5, 0.0, -600, 150, 1200, 120)   -> 1200x120 box, centered, 150 px from the top


static func place(c: Control, ax: float, ay: float, x: float, y: float, w := 0.0, h := 0.0) -> void:
	c.anchor_left = ax
	c.anchor_right = ax
	c.anchor_top = ay
	c.anchor_bottom = ay
	c.offset_left = x
	c.offset_top = y
	c.offset_right = x + w
	c.offset_bottom = y + h
