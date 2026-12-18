// A color matrix given as rows of rgb() strings. The alpha row keeps the alpha if its string has none.
/datum/unit_test/color_matrix_rows/RunTest()
	// Adds a color to a sprite, and keeps its alpha
	check_rows(list("#ff0000", "#00ff00", "#0000ff", "#336699"), list(
		1, 0, 0, 0,
		0, 1, 0, 0,
		0, 0, 1, 0,
		0.2, 0.4, 0.6, 1,
		0, 0, 0, 0))
	check_rows(list("#f00", "#0f0", "#00f", "#369"), list(
		1, 0, 0, 0,
		0, 1, 0, 0,
		0, 0, 1, 0,
		0.2, 0.4, 0.6, 1,
		0, 0, 0, 0))
	check_rows(list("red", "lime", "blue", "white"), list(
		1, 0, 0, 0,
		0, 1, 0, 0,
		0, 0, 1, 0,
		1, 1, 1, 1,
		0, 0, 0, 0))

	// The constant row doesn't add to the alpha
	check_rows(list("#ff0000", "#00ff00", "#0000ff", "#336699", "#996633"), list(
		1, 0, 0, 0,
		0, 1, 0, 0,
		0, 0, 1, 0,
		0.2, 0.4, 0.6, 1,
		0.6, 0.4, 0.2, 0))

	// Alphas that are given are used
	check_rows(list("#ff000033", "#00ff0033", "#0000ff33", "#33669966", "#99663399"), list(
		1, 0, 0, 0.2,
		0, 1, 0, 0.2,
		0, 0, 1, 0.2,
		0.2, 0.4, 0.6, 0.4,
		0.6, 0.4, 0.2, 0.6))
	check_rows(list(null, null, null, "#0000", "#000f"), list(
		1, 0, 0, 0,
		0, 1, 0, 0,
		0, 0, 1, 0,
		0, 0, 0, 0,
		0, 0, 0, 1))

/datum/unit_test/color_matrix_rows/proc/check_rows(list/rows, list/expected)
	var/obj/O = new
	O.color = rows
	var/list/values = O.color
	ASSERT(islist(values))
	ASSERT(length(values) == 20)
	for(var/i in 1 to 20)
		if(abs(values[i] - expected[i]) > 0.001)
			CRASH("Value [i] of [json_encode(rows)] is [values[i]], not [expected[i]]")
