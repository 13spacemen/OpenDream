// Operators on icons do the same as Blend(), or SetIntensity() with a number. All of this was measured in BYOND 516.1689.

/icon/operators_sub
	var/extra = 5

/proc/pixels(icon/I)
	if(!istype(I)) // BYOND gives something else for operators on a file
		I = new /icon(I)

	var/list/pixels = list()
	for(var/state in list("gradient", "reddot", "target"))
		for(var/i in list(1, 2, 12, 16, 20, 32))
			pixels += I.GetPixel(i, i, state) || "none"
	return jointext(pixels, " ")

/proc/binary(operator, a, b)
	switch(operator)
		if("+") return a + b
		if("-") return a - b
		if("*") return a * b
		if("/") return a / b
		if("|") return a | b
		if("&") return a & b

/proc/assign(operator, a, b)
	var/result
	switch(operator)
		if("+") result = (a += b)
		if("-") result = (a -= b)
		if("*") result = (a *= b)
		if("/") result = (a /= b)
		if("|") result = (a |= b)
		if("&") result = (a &= b)
	ASSERT(result == a)
	return a

/proc/check(operator, right, expected)
	var/plain = pixels('hanoi.dmi')
	var/icon/I = new('hanoi.dmi')
	var/icon/alias = I

	// "a - b" gives a new one
	var/result = binary(operator, I, right)
	if(pixels(result) != expected)
		CRASH("/icon [operator] [right]: expected [expected], got [pixels(result)]")
	ASSERT(result != I && istype(result, /icon))
	ASSERT(pixels(I) == plain)

	// "a -= b" changes the same one
	result = assign(operator, I, right)
	ASSERT(result == alias)
	if(pixels(alias) != expected)
		CRASH("/icon [operator]= [right]: expected [expected], got [pixels(alias)]")

	// A file isn't changed
	result = binary(operator, 'hanoi.dmi', right)
	if(pixels(result) != expected)
		CRASH("file [operator] [right]: expected [expected], got [pixels(result)]")
	result = assign(operator, 'hanoi.dmi', right)
	ASSERT(isicon(result) && pixels(result) == expected)
	ASSERT(pixels('hanoi.dmi') == plain)

/proc/check_blend(operator, operation, right)
	var/icon/I = new('hanoi.dmi')
	I.Blend(right, operation)
	check(operator, right, pixels(I))

/proc/check_number(operator, number, intensity)
	var/icon/I = new('hanoi.dmi')
	I.SetIntensity(intensity)
	check(operator, number, pixels(I))

/proc/check_error(operator, left, right)
	var/before = pixels(left)
	var/errors = 0
	try
		binary(operator, left, right)
	catch
		errors++
	try
		assign(operator, left, right)
	catch
		errors++

	if(errors != 2)
		CRASH("[left] [operator] [isnull(right) ? "null" : right] didn't error")
	ASSERT(pixels(left) == before)

/proc/RunTest()
	var/icon/bluedot = icon('hanoi.dmi', "bluedot")
	for(var/right in list("#f00", "red", "#10203080", rgb(0, 0, 0, 1), bluedot, 'hanoi.dmi'))
		check_blend("+", ICON_ADD, right)
		check_blend("-", ICON_SUBTRACT, right)
		check_blend("*", ICON_MULTIPLY, right)
		check_blend("|", ICON_OR, right)
		check_blend("&", ICON_AND, right)

	// Alpha is multiplied, not subtracted. With 1 of 255 little is left.
	check("-", rgb(0, 0, 0, 1), "#0000ff01 #0000ff01 #0000ff01 none none none none none #ff193501 #ff193501 #ff193501 none #d3105d01 #ff000001 #cc7d6601 #43fc1301 #c68c6301 #fe110001")
	check("-", rgb(0, 0, 0, 128), "#0000ff80 #0000ff80 #0000ff47 #0000ff35 #0000ff27 #0000ff0c none none #ff193580 #ff193580 #ff193580 none #d3105d80 #ff000080 #cc7d6680 #43fc1380 #c68c6380 #fe110080")

	// Numbers leave alpha as it is, and halves are rounded up
	check("*", 0.5, "#000080 #000080 #0000808e #0000806a #0000804e #00008017 none none #800d1b #800d1b #800d1b none #6a082f #800000 #663f33 #227e0a #634632 #7f0900")
	for(var/number in list(0, 0.1, 0.5, 1, 1.3, 2, 300, -1))
		check_number("*", number, number)
	check_number("/", 2, 0.5)
	check_number("/", 0.5, 2)

	// What can't be blended
	for(var/left in list(new /icon('hanoi.dmi'), 'hanoi.dmi'))
		for(var/operator in list("+", "-", "*", "|", "&"))
			for(var/right in list(null, "", "nonsense", "hanoi.dmi", list(1), /icon))
				check_error(operator, left, right)
			if(operator != "*")
				check_error(operator, left, 2)
		for(var/right in list(null, 0, "#ff0000", bluedot))
			check_error("/", left, right)

	// With itself
	var/icon/twice = new('hanoi.dmi')
	twice += 'hanoi.dmi'
	var/icon/self = new('hanoi.dmi')
	self += self
	ASSERT(pixels(self) == pixels(twice))

	// The type stays, but a new one has the type's own vars
	var/icon/operators_sub/sub = new('hanoi.dmi')
	sub.extra = 7
	var/icon/operators_sub/new_sub = sub - "#102030"
	ASSERT(new_sub.type == /icon/operators_sub && new_sub.extra == 5)
	sub -= "#102030"
	ASSERT(sub.type == /icon/operators_sub && sub.extra == 7)

	// On a list's element
	var/list/icons = list(new /icon('hanoi.dmi'))
	icons[1] -= "#102030"
	ASSERT(pixels(icons[1]) == pixels('hanoi.dmi' - "#102030"))

	// null on the left
	ASSERT(null + bluedot == bluedot)
	ASSERT((null | bluedot) == bluedot)
	ASSERT((null & bluedot) == 0)
