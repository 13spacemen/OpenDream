/obj/animate_vars

// An animation is only for show: the vars have their new values right away
/datum/unit_test/animate_vars/RunTest()
	var/obj/animate_vars/O = new(locate(1, 1, 1))
	animate(O, pixel_x = 5, alpha = 100, time = 10)
	if(O.pixel_x != 5 || O.alpha != 100)
		CRASH("animate() should set pixel_x to 5 and alpha to 100, got [O.pixel_x] and [O.alpha]")

	animate(pixel_x = 10, time = 10)
	if(O.pixel_x != 10)
		CRASH("A chained animate() should set pixel_x to 10, got [O.pixel_x]")

	animate(O, pixel_x = 5, time = 10, delay = 2.5, flags = ANIMATION_RELATIVE)
	if(O.pixel_x != 15)
		CRASH("A relative animate() should set pixel_x to 15, got [O.pixel_x]")

	var/mutable_appearance/M = new(O)
	M.alpha = 50
	M.pixel_x = 20
	M.icon_state = "state"
	animate(O, appearance = M, time = 10)
	if(O.alpha != 50 || O.pixel_x != 20 || O.icon_state != "state")
		CRASH("Animating the appearance should set alpha to 50, pixel_x to 20 and icon_state to \"state\", got [O.alpha], [O.pixel_x] and \"[O.icon_state]\"")

	var/turf/T = locate(1, 1, 1)
	animate(T, alpha = 100, time = 10)
	if(T.alpha != 100)
		CRASH("animate() should set a turf's alpha to 100, got [T.alpha]")
	T.alpha = 255

	del(O)
