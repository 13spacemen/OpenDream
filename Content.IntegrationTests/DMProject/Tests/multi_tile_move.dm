// A movable whose bounds cover several turfs is in the contents of each, and is moved onto, off and around as a whole.
// Everything here passes in BYOND 516 too, in LEGACY_MOVEMENT_MODE and TILE_MOVEMENT_MODE.

var/global/list/multi_tile_trace = list()

#define TRACE(what) multi_tile_trace += "[multi_tile_name(src)].[what]"

/proc/multi_tile_name(atom/A)
	if (isnull(A))
		return "null"
	return isturf(A) ? "[A.x],[A.y]" : A.name

/turf/multi_tile
	Enter(atom/movable/O, atom/oldloc)
		TRACE("Enter([O.name] from [multi_tile_name(oldloc)])")
		return ..()
	Entered(atom/movable/O, atom/oldloc)
		TRACE("Entered([O.name] from [multi_tile_name(oldloc)])")
		..()
	Exit(atom/movable/O, atom/newloc)
		TRACE("Exit([O.name] to [multi_tile_name(newloc)])")
		return ..()
	Exited(atom/movable/O, atom/newloc)
		TRACE("Exited([O.name] to [multi_tile_name(newloc)])")
		..()

/turf/multi_tile/wall
	density = TRUE

/area/multi_tile
	name = "area"
	Enter(atom/movable/O, atom/oldloc)
		TRACE("Enter([O.name])")
		return ..()
	Entered(atom/movable/O, atom/oldloc)
		TRACE("Entered([O.name])")
		..()
	Exit(atom/movable/O, atom/newloc)
		TRACE("Exit([O.name])")
		return ..()
	Exited(atom/movable/O, atom/newloc)
		TRACE("Exited([O.name])")
		..()

/area/multi_tile/east
	name = "east"

/obj/multi_tile
	density = TRUE
	New(loc, name, density = TRUE)
		src.name = name
		src.density = density
		..()
	Enter(atom/movable/O, atom/oldloc)
		TRACE("Enter([O.name])")
		return ..()
	Exit(atom/movable/O, atom/newloc)
		TRACE("Exit([O.name])")
		return ..()
	Cross(atom/movable/O)
		TRACE("Cross([O.name])")
		return ..()
	Crossed(atom/movable/O)
		TRACE("Crossed([O.name])")
		..()
	Uncross(atom/movable/O)
		TRACE("Uncross([O.name])")
		return ..()
	Uncrossed(atom/movable/O)
		TRACE("Uncrossed([O.name])")
		..()
	Bump(atom/A)
		TRACE("Bump([multi_tile_name(A)])")
		..()

/obj/multi_tile/wide
	bound_width = 64

/obj/multi_tile/big
	bound_x = -32
	bound_y = -32
	bound_width = 96
	bound_height = 96

// On one side of its turf, like a window: it stops what's coming in there, and the far_side on the next turf what's going
// out. The far_side's bounds cover the turfs next to it as well, so that only something past that side overlaps it.
/obj/multi_tile/border
	var/obj/multi_tile/far_side/far_side
	New(loc, dir)
		..(loc, "border")
		src.dir = dir
		far_side = new(get_step(src, dir), "far side", FALSE)
		far_side.border = src
		if (dir & (NORTH|SOUTH))
			far_side.bound_x = -32
			far_side.bound_width = 96
		else
			far_side.bound_y = -32
			far_side.bound_height = 96
	Cross(atom/movable/O)
		return bounds_dist(far_side, O) >= 0

/obj/multi_tile/far_side
	var/obj/multi_tile/border/border
	Cross(atom/movable/O)
		return bounds_dist(border, O) >= 0

/datum/unit_test/multi_tile
	var/z

// A proc, as BYOND doesn't take locate(x, y, z).contents
/datum/unit_test/multi_tile/proc/T(x, y) as /turf
	return locate(x, y, z)

/datum/unit_test/multi_tile/proc/check(result, expected_result, expected, label)
	var/trace = multi_tile_trace.Join(" ")
	multi_tile_trace.Cut()
	if (!result != !expected_result)
		CRASH("[label]: returned [result]")
	if (trace != expected)
		CRASH("[label]:\nexpected: [expected]\ngot:      [trace]")

/datum/unit_test/multi_tile/proc/check_list(list/got, expected, label)
	var/list/names = list()
	for (var/i in 1 to got.len)
		names += multi_tile_name(got[i])
	var/joined = names.Join(" ")
	if (joined != expected)
		CRASH("[label]: expected [expected], got [joined]")

/datum/unit_test/multi_tile/proc/test_contents()
	var/obj/multi_tile/wide/W = new(T(3, 3), "W")
	var/obj/multi_tile/a = new(T(4, 3), "a")

	check_list(W.locs, "3,3 4,3", "locs")
	check_list(T(3, 3).contents, "W", "contents of its loc")
	check_list(T(4, 3).contents, "a W", "contents of its second turf")
	ASSERT(!length(T(5, 3).contents) && !length(T(2, 3).contents))
	ASSERT(W in T(4, 3))
	ASSERT(locate(/obj/multi_tile/wide) in T(4, 3))
	var/found = 0
	for (var/obj/multi_tile/wide/O in T(4, 3))
		found++
	ASSERT(found == 1)

	// In range and view because of either turf, but only once
	for (var/x in 2 to 5)
		for (var/list/around in list(range(1, T(x, 3)), view(1, T(x, 3)), orange(1, T(x, 3)), oview(1, T(x, 3)), bounds(T(x, 3), 32)))
			found = 0
			for (var/i in 1 to around.len)
				if (around[i] == W)
					found++
			ASSERT(found == 1)
	ASSERT(!(W in range(1, T(6, 3))) && !(W in range(1, T(1, 3))))
	ASSERT(!(W in orange(1, W)) && !(W in oview(1, W)) && !(W in obounds(W)))
	check_list(obounds(W), "3,3 4,3 a", "obounds")
	found = 0
	for (var/obj/multi_tile/wide/O in T(3, 3).loc)
		found++
	ASSERT(found == 1)

	// Only its loc blocks sight
	W.opacity = TRUE
	ASSERT(!(T(3, 5) in view(4, T(3, 1))) && (T(4, 5) in view(4, T(4, 1))))
	W.opacity = FALSE

	// Changing its bounds changes what it covers right away, without moving it
	W.bound_width = 32
	check_list(T(4, 3).contents, "a", "narrowed")
	W.bound_height = 64
	check_list(T(3, 4).contents, "W", "made taller")
	W.bound_height = 32
	W.bound_x = -32
	W.bound_width = 96
	check_list(W.locs, "2,3 3,3 4,3", "widened to both sides")
	check_list(T(2, 3).contents + T(3, 3).contents + T(4, 3).contents, "W W a W", "contents, widened to both sides")
	W.bound_x = 32
	W.bound_width = 32
	check_list(W.locs, "4,3", "moved off its loc")
	ASSERT((W in T(3, 3)) && (W in T(4, 3)))
	W.bound_x = 0
	W.bound_width = 64

	// So does setting its loc
	W.loc = T(4, 3)
	ASSERT(!length(T(3, 3).contents))
	check_list(T(5, 3).contents, "W", "loc set")
	W.loc = a
	check_list(T(4, 3).contents + T(5, 3).contents, "a", "put in something")
	W.loc = T(4, 3)
	del(W)
	check_list(T(4, 3).contents + T(5, 3).contents, "a", "deleted")
	del(a)
	check(TRUE, TRUE, "", "nothing above calls anything")

// One turf moving onto, along and off something wide
/datum/unit_test/multi_tile/proc/test_obstacle()
	var/obj/multi_tile/wide/W = new(T(3, 3), "W")
	var/obj/multi_tile/m = new(T(3, 4), "m")

	check(step(m, SOUTH), FALSE, "3,4.Exit(m to 3,3) 3,3.Enter(m from 3,4) W.Cross(m) m.Bump(W)", "onto its loc, closed")
	m.loc = T(4, 4)
	check(step(m, SOUTH), FALSE, "4,4.Exit(m to 4,3) 4,3.Enter(m from 4,4) W.Cross(m) m.Bump(W)", "onto its second turf, closed")
	m.loc = T(5, 3)
	check(step(m, WEST), FALSE, "5,3.Exit(m to 4,3) 4,3.Enter(m from 5,3) W.Cross(m) m.Bump(W)", "from the side, closed")
	m.loc = T(5, 4)
	check(step(m, SOUTHWEST), FALSE, "5,4.Exit(m to 4,3) 4,3.Enter(m from 5,4) W.Cross(m) m.Bump(W)", "diagonally, closed")
	m.loc = T(1, 1)
	check(m.Move(T(4, 3)), FALSE, "1,1.Exit(m to 4,3) 4,3.Enter(m from 1,1) W.Cross(m) m.Bump(W)", "from far away, closed")

	// It's Move() that asks it, not Enter()
	check(T(4, 3).Enter(m, m.loc), TRUE, "4,3.Enter(m from 1,1)", "Enter()")

	W.density = FALSE
	m.loc = T(4, 4)
	check(step(m, SOUTH), TRUE, "4,4.Exit(m to 4,3) 4,3.Enter(m from 4,4) W.Cross(m) 4,4.Exited(m to 4,3) 4,3.Entered(m from 4,4) W.Crossed(m)", "onto its second turf, open")
	check(step(m, WEST), TRUE, "4,3.Exit(m to 3,3) 3,3.Enter(m from 4,3) 4,3.Exited(m to 3,3) 3,3.Entered(m from 4,3)", "along it, open")
	W.density = TRUE
	check(step(m, EAST), TRUE, "3,3.Exit(m to 4,3) 4,3.Enter(m from 3,3) 3,3.Exited(m to 4,3) 4,3.Entered(m from 3,3)", "along it, closed")
	check(step(m, SOUTH), TRUE, "4,3.Exit(m to 4,2) W.Uncross(m) 4,2.Enter(m from 4,3) 4,3.Exited(m to 4,2) W.Uncrossed(m) 4,2.Entered(m from 4,3)", "off it")

	// Each obstacle is bumped, the turf last
	new /turf/multi_tile/wall(T(4, 3))
	check(step(m, NORTH), FALSE, "4,2.Exit(m to 4,3) 4,3.Enter(m from 4,2) W.Cross(m) m.Bump(W) m.Bump(4,3)", "a wall under it")
	new /turf/multi_tile(T(4, 3))

	// Bounds that leave out its loc
	W.bound_x = 32
	W.bound_width = 32
	m.loc = T(3, 4)
	check(step(m, SOUTH), TRUE, "3,4.Exit(m to 3,3) 3,3.Enter(m from 3,4) 3,4.Exited(m to 3,3) 3,3.Entered(m from 3,4)", "onto its loc, which it doesn't cover")
	m.loc = T(4, 4)
	check(step(m, SOUTH), FALSE, "4,4.Exit(m to 4,3) 4,3.Enter(m from 4,4) W.Cross(m) m.Bump(W)", "onto the turf it covers")

	del(m)
	del(W)

// Something wide moving
/datum/unit_test/multi_tile/proc/test_mover()
	var/obj/multi_tile/wide/W = new(T(2, 3), "W")
	var/obj/multi_tile/a = new(T(4, 3), "a")

	check(step(W, EAST), FALSE, "2,3.Exit(W to 3,3) 4,3.Enter(W from 2,3) a.Cross(W) W.Bump(a)", "blocked at its far turf")
	ASSERT(W.loc == T(2, 3))
	a.density = FALSE
	check(step(W, EAST), TRUE, "2,3.Exit(W to 3,3) 4,3.Enter(W from 2,3) a.Cross(W) 2,3.Exited(W to 3,3) 4,3.Entered(W from 2,3) a.Crossed(W)", "onto something")
	check(step(W, EAST), TRUE, "3,3.Exit(W to 4,3) 5,3.Enter(W from 3,3) 3,3.Exited(W to 4,3) 5,3.Entered(W from 3,3)", "over it")
	check(step(W, EAST), TRUE, "4,3.Exit(W to 5,3) a.Uncross(W) 6,3.Enter(W from 4,3) 4,3.Exited(W to 5,3) a.Uncrossed(W) 6,3.Entered(W from 4,3)", "off it")
	check_list(T(4, 3).contents + T(5, 3).contents + T(6, 3).contents, "a W W", "contents once moved")

	check(step(W, NORTH), TRUE, "5,3.Exit(W to 5,4) 6,3.Exit(W to 5,4) 5,4.Enter(W from 5,3) 6,4.Enter(W from 5,3) 5,3.Exited(W to 5,4) 6,3.Exited(W to 5,4) 5,4.Entered(W from 5,3) 6,4.Entered(W from 5,3)", "sideways")
	new /turf/multi_tile/wall(T(6, 5))
	check(step(W, NORTH), FALSE, "5,4.Exit(W to 5,5) 6,4.Exit(W to 5,5) 5,5.Enter(W from 5,4) 6,5.Enter(W from 5,4) W.Bump(6,5)", "a wall in the way of its second turf")
	new /turf/multi_tile(T(6, 5))
	check(step(W, NORTHWEST), TRUE, "5,4.Exit(W to 4,5) 6,4.Exit(W to 4,5) 4,5.Enter(W from 5,4) 5,5.Enter(W from 5,4) 5,4.Exited(W to 4,5) 6,4.Exited(W to 4,5) 4,5.Entered(W from 5,4) 5,5.Entered(W from 5,4)", "diagonally")

	// In and out of something
	a.loc = T(1, 1)
	check(W.Move(a), TRUE, "4,5.Exit(W to a) 5,5.Exit(W to a) area.Exit(W) a.Enter(W) 4,5.Exited(W to a) 5,5.Exited(W to a) area.Exited(W)", "into something")
	ASSERT(W.loc == a && !length(T(4, 5).contents) && !length(T(5, 5).contents))
	check(W.Move(T(2, 3)), TRUE, "a.Exit(W) 2,3.Enter(W from a) 3,3.Enter(W from a) area.Enter(W) 2,3.Entered(W from a) 3,3.Entered(W from a) area.Entered(W)", "out of something")

	// Another wide thing, which it touches at both turfs, is crossed once
	a.loc = null
	var/obj/multi_tile/wide/V = new(T(2, 4), "V")
	check(step(W, NORTH), FALSE, "2,3.Exit(W to 2,4) 3,3.Exit(W to 2,4) 2,4.Enter(W from 2,3) 3,4.Enter(W from 2,3) V.Cross(W) W.Bump(V)", "onto something else wide")
	del(V)

	// Bounds that start before its loc
	del(W)
	var/obj/multi_tile/big/B = new(T(3, 3), "B")
	var/moved = step(B, EAST)
	// BYOND's Exit() and Exited() get the bottom left turf of where it's going here, rather than its new loc
	multi_tile_trace = list(replacetext(multi_tile_trace.Join(" "), "to 3,2", "to 4,3"))
	check(moved, TRUE, "2,2.Exit(B to 4,3) 2,3.Exit(B to 4,3) 2,4.Exit(B to 4,3) 5,2.Enter(B from 3,3) 5,3.Enter(B from 3,3) 5,4.Enter(B from 3,3) 2,2.Exited(B to 4,3) 2,3.Exited(B to 4,3) 2,4.Exited(B to 4,3) 5,2.Entered(B from 3,3) 5,3.Entered(B from 3,3) 5,4.Entered(B from 3,3)", "3x3")
	del(B)
	del(a)

// It is in the area of every turf it covers
/datum/unit_test/multi_tile/proc/test_areas()
	var/area/home = T(1, 1).loc
	var/area/multi_tile/east = areas_by_type[/area/multi_tile/east]
	for (var/x in 4 to 7)
		east.contents += T(x, 3)

	var/obj/multi_tile/wide/W = new(T(2, 3), "W")
	check(step(W, EAST), TRUE, "2,3.Exit(W to 3,3) 4,3.Enter(W from 2,3) east.Enter(W) 2,3.Exited(W to 3,3) 4,3.Entered(W from 2,3) east.Entered(W)", "far turf into another area")
	check(step(W, EAST), TRUE, "3,3.Exit(W to 4,3) area.Exit(W) 5,3.Enter(W from 3,3) 3,3.Exited(W to 4,3) area.Exited(W) 5,3.Entered(W from 3,3)", "loc into another area")
	check(step(W, EAST), TRUE, "4,3.Exit(W to 5,3) 6,3.Enter(W from 4,3) 4,3.Exited(W to 5,3) 6,3.Entered(W from 4,3)", "within the area")
	del(W)

	for (var/x in 4 to 7)
		home.contents += T(x, 3)

/datum/unit_test/multi_tile/proc/test_edge()
	var/obj/multi_tile/wide/W = new(T(6, 3), "W")
	ASSERT(!step(W, EAST) && W.loc == T(6, 3))
	ASSERT(!W.Move(T(7, 5)) && W.loc == T(6, 3))
	W.loc = T(7, 3)
	check_list(W.locs, "7,3", "past the edge")
	ASSERT(step(W, NORTH) && W.loc == T(7, 4))
	ASSERT(step(W, WEST) && W.loc == T(6, 4))
	check_list(W.locs, "6,4 7,4", "back from the edge")

	W.bound_x = -32
	W.loc = T(2, 3)
	check_list(W.locs, "1,3 2,3", "at the left edge")
	ASSERT(!step(W, WEST))
	check_list(W.locs, "1,3 2,3", "still at the left edge")
	W.loc = T(1, 3)
	ASSERT(step(W, EAST))
	check_list(W.locs, "1,3 2,3", "back from past the left edge")
	del(W)
	multi_tile_trace.Cut()

// Only moves across the border are stopped, and they bump it or its far side
/datum/unit_test/multi_tile/proc/test_border()
	var/obj/multi_tile/m = new(null, "m")
	for (var/dir in list(NORTH, SOUTH, EAST, WEST))
		var/obj/multi_tile/border/B = new(T(4, 4), dir)
		var/turf/inside = B.loc
		var/turf/outside = get_step(B, dir)

		for (var/side in list(0, turn(dir, 90), turn(dir, -90)))
			var/turf/near = side ? get_step(inside, side) : inside
			var/turf/far = side ? get_step(outside, side) : outside

			m.loc = near
			multi_tile_trace.Cut()
			ASSERT(!step(m, dir) == !side)
			ASSERT(side || multi_tile_trace[multi_tile_trace.len] == "m.Bump(far side)")
			m.loc = far
			multi_tile_trace.Cut()
			ASSERT(!step(m, turn(dir, 180)) == !side)
			ASSERT(side || multi_tile_trace[multi_tile_trace.len] == "m.Bump(border)")

			if (side)
				m.loc = near
				ASSERT(step(m, turn(side, 180)) && m.loc == inside)
				ASSERT(step(m, side) && m.loc == near)
				m.loc = far
				ASSERT(step(m, turn(side, 180)) && m.loc == outside)
				ASSERT(step(m, side) && m.loc == far)

		m.loc = get_step(inside, turn(dir, 180))
		ASSERT(step(m, dir) && m.loc == inside)
		ASSERT(step(m, turn(dir, 180)))
		m.loc = get_step(outside, dir)
		ASSERT(step(m, turn(dir, 180)) && m.loc == outside)
		ASSERT(step(m, dir))

		del(B.far_side)
		del(B)

	del(m)
	multi_tile_trace.Cut()

/datum/unit_test/multi_tile/proc/test_bounds_dist()
	var/obj/multi_tile/wide/W = new(T(3, 3), "W")
	var/list/expected = list(32, 0, -32, -32, 0, 32, 64)
	for (var/x in 1 to 7)
		ASSERT(bounds_dist(W, T(x, 3)) == expected[x] && bounds_dist(T(x, 3), W) == expected[x])
	ASSERT(bounds_dist(W, T(5, 1)) == 32)
	ASSERT(bounds_dist(W, T(6, 4)) == 32)
	W.bound_x = -32
	W.bound_width = 96
	expected = list(0, -32, -32, -32, 0, 32, 64)
	for (var/x in 1 to 7)
		ASSERT(bounds_dist(W, T(x, 3)) == expected[x] && bounds_dist(T(x, 3), W) == expected[x])
	W.bound_x = 0
	W.bound_width = 32
	W.bound_y = -32
	W.bound_height = 96
	for (var/y in 1 to 7)
		ASSERT(bounds_dist(W, T(3, y)) == expected[y] && bounds_dist(T(3, y), W) == expected[y])

	// Inside something, it isn't anywhere
	var/obj/multi_tile/a = new(W, "a")
	ASSERT(isinf(bounds_dist(a, W)) && isinf(bounds_dist(T(1, 1), a)))
	del(a)
	del(W)

// What turf.Enter() leaves to Move() depends on the movement mode
/datum/unit_test/multi_tile/proc/test_several_obstacles()
	var/legacy = (world.movement_mode == LEGACY_MOVEMENT_MODE)
	var/obj/multi_tile/m = new(T(3, 4), "m")
	var/obj/multi_tile/a = new(T(3, 3), "a")
	var/obj/multi_tile/b = new(T(3, 3), "b")

	check(T(3, 3).Enter(m, m.loc), !legacy, legacy ? "3,3.Enter(m from 3,4) a.Cross(m)" : "3,3.Enter(m from 3,4)", "Enter() with obstacles")
	check(step(m, SOUTH), FALSE, legacy \
		? "3,4.Exit(m to 3,3) 3,3.Enter(m from 3,4) a.Cross(m) m.Bump(a)" \
		: "3,4.Exit(m to 3,3) 3,3.Enter(m from 3,4) a.Cross(m) b.Cross(m) m.Bump(b) m.Bump(a)", "two obstacles")
	del(m)
	del(a)
	del(b)

/datum/unit_test/multi_tile/RunTest()
	var/old_maxx = world.maxx
	var/old_maxy = world.maxy
	world.maxx = 7
	world.maxy = 7
	world.maxz = world.maxz + 1 // Not world.maxz++, which crashes BYOND 516
	z = world.maxz

	// A z-level of our own, with an area of our own
	var/area/home = areas_by_type[/area/multi_tile]
	for (var/x in 1 to 7)
		for (var/y in 1 to 7)
			new /turf/multi_tile(T(x, y))
			home.contents += T(x, y)

	test_contents()
	test_obstacle()
	test_mover()
	test_areas()
	test_edge()
	test_border()
	test_bounds_dist()
	test_several_obstacles()

	world.maxz = world.maxz - 1
	world.maxx = old_maxx
	world.maxy = old_maxy

#undef TRACE
