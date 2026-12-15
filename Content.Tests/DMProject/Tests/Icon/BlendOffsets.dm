// Blend()'s x and y put the blended icon's bottom left pixel there, counted from the bottom left,
// and cut off what falls outside. Each pattern is the 4x4 result's rows, top row first, as BYOND 516 draws them.

/proc/blend_solid(color, size)
	var/icon/I = icon('expected_results/DrawBox.dmi', "")
	I.Scale(size, size)
	I.DrawBox(color, 1, 1, size, size)
	return I

/proc/blend_pattern(icon/I)
	. = ""
	for(var/y = I.Height() to 1 step -1)
		for(var/x = 1 to I.Width())
			var/pixel = I.GetPixel(x, y)
			. += (pixel == "#ffffff") ? "W" : (pixel == "#ff0000") ? "R" : (pixel == "#00ff00") ? "G" : "?"
		. += "/"

/proc/blend_offset_test(function, x, y, expected)
	var/icon/I = blend_solid("#ffffff", 4)
	I.Blend(blend_solid("#ff0000", 2), function, x, y)
	var/actual = blend_pattern(I)
	if(actual != expected)
		CRASH("Blend([function]) at [x],[y] gave [actual], expected [expected]")

/proc/RunTest()
	for(var/function in list(ICON_OVERLAY, ICON_MULTIPLY))
		blend_offset_test(function, 1, 1, "WWWW/WWWW/RRWW/RRWW/")
		blend_offset_test(function, 3, 3, "WWRR/WWRR/WWWW/WWWW/")
		blend_offset_test(function, 2, 1, "WWWW/WWWW/WRRW/WRRW/")
		blend_offset_test(function, 0, 0, "WWWW/WWWW/WWWW/RWWW/")
		blend_offset_test(function, 4, 4, "WWWR/WWWW/WWWW/WWWW/")
		blend_offset_test(function, -1, 2, "WWWW/WWWW/WWWW/WWWW/")

	// A bigger icon is lined up by its bottom left pixel too
	var/icon/big = blend_solid("#ff0000", 6)
	big.DrawBox("#00ff00", 1, 1)
	var/icon/I = blend_solid("#ffffff", 4)
	I.Blend(big, ICON_OVERLAY)
	ASSERT(blend_pattern(I) == "RRRR/RRRR/RRRR/GRRR/")

	// A color ignores x and y
	I = blend_solid("#ffffff", 4)
	I.Blend("#ff0000", ICON_MULTIPLY, 3, 3)
	ASSERT(blend_pattern(I) == "RRRR/RRRR/RRRR/RRRR/")

	// Icon arithmetic lines the icons up
	var/icon/marked = blend_solid("#ff0000", 4)
	marked.DrawBox("#00ff00", 1, 1)
	I = blend_solid("#000000", 4)
	I += marked
	ASSERT(blend_pattern(I) == "RRRR/RRRR/RRRR/GRRR/")
