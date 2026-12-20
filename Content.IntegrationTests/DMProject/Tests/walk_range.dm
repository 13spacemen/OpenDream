// How close walk_to() gets with a Min, and how far walk_away() goes with a Max. Passes in BYOND 516 too.

/datum/unit_test/walk_range/RunTest()
	var/turf/target = locate(1, 1, 1)
	var/list/walkers = list()

	for (var/max in 1 to 3)
		var/mob/walker = new(locate(2, 2, 1))
		walker.density = 0
		walk_away(walker, target, max, 1)
		walkers[walker] = max + 1
	for (var/min in 1 to 3)
		var/mob/walker = new(locate(5, 5, 1))
		walker.density = 0
		walk_to(walker, target, min, 1)
		walkers[walker] = min

	sleep(6)
	for (var/mob/walker in walkers)
		var/distance = get_dist(walker, target)
		if (distance != walkers[walker])
			CRASH("A mob ended its walk [distance] tiles away, not [walkers[walker]]")
		del(walker)
