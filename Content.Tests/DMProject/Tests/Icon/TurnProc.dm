// turn() gives a new icon and leaves the one it was given as it is. Measured in BYOND 516.1689.

/icon/turn_sub
	var/extra = 5

/proc/pixels(icon/I, state = "")
	if(!istype(I)) // BYOND gives something else for a file
		I = new /icon(I)

	var/list/pixels = list()
	for(var/y in 1 to I.Height())
		for(var/x in 1 to I.Width())
			pixels += I.GetPixel(x, y, state) || "none"
	return jointext(pixels, " ")

/proc/RunTest()
	// Clockwise. Pixels go from left to right, and from the bottom up.
	var/icon/I = icon('hanoi.dmi', "target")
	I.Scale(3, 3)
	I.DrawBox("#000000", 1, 1, 3, 3)
	I.DrawBox("#ff0000", 1, 1)
	I.DrawBox("#00ff00", 3, 1)
	I.DrawBox("#ffffff", 2, 3)
	var/plain = pixels(I)
	var/static/list/expected = list(
		"0" = "#ff0000 #000000 #00ff00 #000000 #000000 #000000 #000000 #ffffff #000000",
		"90" = "#00ff00 #000000 #000000 #000000 #000000 #ffffff #ff0000 #000000 #000000",
		"180" = "#000000 #ffffff #000000 #000000 #000000 #000000 #00ff00 #000000 #ff0000",
		"270" = "#000000 #000000 #ff0000 #ffffff #000000 #000000 #000000 #000000 #00ff00")
	for(var/angle in list(0, 90, 180, 270, 360, 450, -90, -180))
		var/icon/turned = turn(I, angle)
		var/expect = expected["[(angle + 360) % 360]"]
		if(pixels(turned) != expect)
			CRASH("turned by [angle]: expected [expect], got [pixels(turned)]")
		ASSERT(istype(turned) && turned != I)
		ASSERT(pixels(I) == plain)

	// Turning the same one again, like vgstation13's firelocks do
	ASSERT(pixels(turn(I, 90)) == expected["90"])
	ASSERT(pixels(turn(turn(I, 90), 90)) == expected["180"])

	// No angle
	ASSERT(pixels(turn(I, null)) == plain)
	ASSERT(turn(I, null) != I)

	// Changing either one afterwards doesn't change the other
	var/icon/turned = turn(I, 90)
	turned.Blend("#111111", ICON_ADD)
	ASSERT(pixels(I) == plain)
	turned = turn(I, 90)
	I.Blend("#111111", ICON_ADD)
	ASSERT(pixels(turned) == expected["90"])

	// Every state of a file, which stays as it is
	var/icon/whole = new('hanoi.dmi')
	whole.Turn(90)
	plain = pixels('hanoi.dmi', "target")
	var/file = turn('hanoi.dmi', 90)
	ASSERT(isicon(file) && length(icon_states(file)) == length(icon_states('hanoi.dmi')))
	ASSERT(pixels(file, "target") == pixels(whole, "target"))
	ASSERT(pixels(file, "gradient") == pixels(whole, "gradient"))
	ASSERT(pixels('hanoi.dmi', "target") == plain)

	// An icon that isn't square isn't turned, but there's still a new one
	I = icon('hanoi.dmi', "target")
	I.Crop(1, 1, 32, 16)
	turned = turn(I, 90)
	ASSERT(turned != I && turned.Width() == 32 && turned.Height() == 16)
	ASSERT(pixels(turned) == pixels(I))

	// The type stays, with the type's own vars
	var/icon/turn_sub/sub = new('hanoi.dmi')
	sub.extra = 7
	var/icon/turn_sub/turned_sub = turn(sub, 90)
	ASSERT(turned_sub.type == /icon/turn_sub && turned_sub.extra == 5)
