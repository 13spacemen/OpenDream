// get_dist(), and the procs that take a Min or a Max distance.
// Everything here passes in BYOND 516 too.

/area/get_dist
/area/get_dist/other

/datum/unit_test/get_dist/proc/check_dist(atom/A, atom/B, expected, what)
	if (get_dist(A, B) != expected || get_dist(B, A) != expected)
		CRASH("get_dist() of [what] is [get_dist(A, B)], not [expected]")

/datum/unit_test/get_dist/RunTest()
	var/old_maxx = world.maxx
	var/old_maxy = world.maxy
	world.maxx = 30
	world.maxy = 30
	world.maxz = world.maxz + 1 // Not world.maxz++, which crashes BYOND 516
	var/z = world.maxz
	var/turf/center = locate(15, 15, z)
	var/mob/M = new(center)
	var/mob/holder = new(center)
	var/obj/bag = new(holder)
	var/obj/item = new(bag)

	// The larger of the two axes, with diagonals no farther than straight lines
	for (var/dx in -10 to 10)
		for (var/dy in -10 to 10)
			var/expected = (dx || dy) ? max(abs(dx), abs(dy)) : -1
			check_dist(center, locate(15 + dx, 15 + dy, z), expected, "two turfs [dx],[dy] apart")
	check_dist(center, locate(15, 15, z - 1), 0, "two turfs above each other")
	check_dist(center, locate(18, 11, z - 1), 4, "two turfs on different z-levels")

	// What's inside something counts from its turf
	check_dist(M, center, 0, "a mob and its turf")
	check_dist(M, holder, 0, "two mobs on one turf")
	check_dist(item, bag, 0, "an item and its bag")
	check_dist(item, locate(18, 11, z), 4, "an item in a held bag and a turf")
	holder.loc = locate(20, 17, z)
	check_dist(item, center, 5, "an item and where its holder was")
	holder.loc = null
	check_dist(item, center, 1#INF, "an item in a mob that's nowhere")

	// Areas have no distance
	var/area/get_dist/A = new
	A.contents += locate(17, 17, z)
	check_dist(A, A, -1, "an area and itself")
	check_dist(A, center, 1#INF, "an area and a turf")
	check_dist(A, locate(17, 17, z), 1#INF, "an area and its turf")
	check_dist(A, new /area/get_dist/other, 1#INF, "two areas")

	// Max is how far it can be and still move. Below 1, it's one more than world.view.
	for (var/max in list(1, 2, 5))
		for (var/distance in 1 to 7)
			for (var/turf/T in list(locate(15 + distance, 15, z), locate(15 - distance, 15 - distance, z)))
				M.loc = T
				ASSERT(!!get_step_away(M, center, max) == (distance <= max))
				ASSERT(!!step_away(M, center, max) == (distance <= max))
				ASSERT(get_dist(M, center) == (distance <= max ? distance + 1 : distance))
	for (var/max in list(0, -1))
		M.loc = locate(15 + world.view + 1, 15, z)
		ASSERT(get_step_away(M, center, max))
		ASSERT(get_step_away(M, center))
		M.loc = locate(15 + world.view + 2, 15, z)
		ASSERT(isnull(get_step_away(M, center, max)))
		ASSERT(isnull(get_step_away(M, center)))
		ASSERT(step_away(M, center) == 0)
	M.loc = center
	ASSERT(get_dist(get_step_away(M, center), center) == 1)
	ASSERT(isnull(get_step_away(M, null)))

	// Min is how close it gets
	for (var/min in 0 to 3)
		for (var/distance in 1 to 4)
			for (var/turf/T in list(locate(15 + distance, 15, z), locate(15 - distance, 15 - distance, z)))
				M.loc = T
				var/list/steps = get_steps_to(M, center, min)
				ASSERT(length(steps) == max(distance - min, 0))
				ASSERT(!!get_step_to(M, center, min) == (distance > min))
				ASSERT(step_to(M, center, min) == (distance > min))
				ASSERT(get_dist(M, center) == (distance > min ? distance - 1 : distance))

	// The turf it gives is still there afterwards
	M.loc = center
	for (var/i in 1 to 3)
		get_step_to(M, locate(20, 15, z))
		get_step_away(M, locate(14, 15, z))
	ASSERT(isturf(locate(16, 15, z)))

	// The same for walks
	var/list/walkers = list()
	for (var/max in 1 to 3)
		var/mob/walker = new(locate(16, 16, z))
		walker.density = 0
		walk_away(walker, center, max, 1)
		walkers[walker] = max + 1
	for (var/min in 1 to 3)
		var/mob/walker = new(locate(20, 20, z))
		walker.density = 0
		walk_to(walker, center, min, 1)
		walkers[walker] = min
	sleep(20)
	for (var/mob/walker in walkers)
		check_dist(walker, center, walkers[walker], "a mob after its walk")
		del(walker)

	del(M)
	del(item)
	del(bag)
	del(holder)
	world.maxx = old_maxx
	world.maxy = old_maxy
	world.maxz = z - 1
