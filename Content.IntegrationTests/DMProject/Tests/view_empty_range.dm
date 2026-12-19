// view(), range() and the like with a size that covers no tiles: a distance of -1 or less, or a "WxH" with a side of 0 or
// less. Only what's inside the center is in view, and nothing can see or hear it.
// The expected results are what BYOND 516 returns for the same setups.

/obj/empty_range_thing
/mob/empty_range_mob

/datum/unit_test/view_empty_range/proc/check(name, size, list/got, list/expected)
	if(got.len != expected.len || length(got ^ expected))
		CRASH("[name] with a size of [size]: expected \[[jointext(expected, ", ")]], got \[[jointext(got, ", ")]]")

/datum/unit_test/view_empty_range/proc/check_all(size, atom/center, list/in_view, list/in_oview)
	check("view", size, view(size, center), in_view)
	check("view, swapped", size, view(center, size), in_view)
	check("range", size, range(size, center), in_view)
	check("range, swapped", size, range(center, size), in_view)
	check("oview", size, oview(size, center), in_oview)
	check("oview, swapped", size, oview(center, size), in_oview)
	check("orange", size, orange(size, center), in_oview)
	check("orange, swapped", size, orange(center, size), in_oview)

	check("viewers", size, viewers(size, center), list())
	check("viewers, swapped", size, viewers(center, size), list())
	check("hearers", size, hearers(size, center), list())
	check("hearers, swapped", size, hearers(center, size), list())
	check("oviewers", size, oviewers(size, center), list())
	check("oviewers, swapped", size, oviewers(center, size), list())
	check("ohearers", size, ohearers(size, center), list())
	check("ohearers, swapped", size, ohearers(center, size), list())

/datum/unit_test/view_empty_range/RunTest()
	var/turf/T = locate(3, 3, 1)
	var/mob/empty_range_mob/M = new(T)
	var/obj/empty_range_thing/carried = new(M)
	var/obj/empty_range_thing/container = new(T)
	var/mob/empty_range_mob/inside = new(container)
	M.see_in_dark = 2

	for(var/size in list(-1, -1.5, -2, -3, -1000, -100000, "0x0", "-1x-1", "3x0", "3x-1"))
		check_all(size, M, list(carried), list())
		check_all(size, T, list(), list())
		// From inside something, the size never matters
		check_all(size, inside, list(container, inside), list(container))

	// 0, and anything that rounds to it, still covers the center's tile
	for(var/size in list(0, -0.5, "1x1"))
		check("view", size, view(size, M), list(carried, T, T.loc, M, container))
		check("range", size, range(size, M), list(carried, T, T.loc, M, container))
		check("viewers", size, viewers(size, M), list(M))
		check("hearers", size, hearers(size, M), list(M))

	del(inside)
	del(container)
	del(carried)
	del(M)
