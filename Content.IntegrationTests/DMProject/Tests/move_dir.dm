// Without a Dir, Move() turns what it moves towards where it goes. vgstation13's animals wander with Move(turf).
// Everything here passes in BYOND 516 too.

/turf/move_dir
	var/refuses = FALSE
	var/seen_dir // Which way what asked to enter was facing

/turf/move_dir/Enter(atom/movable/O)
	seen_dir = O.dir
	return refuses ? FALSE : ..()

// How vgstation13 overrides it, and other ways to pass no Dir on
/mob/move_dir/with_default/Move(NewLoc, Dir = 0, step_x = 0, step_y = 0)
	return ..()

/mob/move_dir/without_default/Move(NewLoc, Dir)
	return ..()

/datum/unit_test/move_dir/proc/check(mob/M, expected, what)
	if (M.dir != expected)
		CRASH("[M.type] [what]: dir is [M.dir], not [expected]")

/datum/unit_test/move_dir/RunTest()
	var/old_maxx = world.maxx
	var/old_maxy = world.maxy
	world.maxx = 5
	world.maxy = 5
	world.maxz = world.maxz + 1 // Not world.maxz++, which crashes BYOND 516
	var/z = world.maxz
	for (var/turf/T in block(locate(1, 1, z), locate(5, 5, z)))
		new /turf/move_dir(T)
	var/turf/center = locate(3, 3, z)

	for (var/mob_type in typesof(/mob/move_dir))
		var/mob/M = new mob_type(center)
		for (var/way in list(NORTH, SOUTH, EAST, WEST, NORTHEAST, NORTHWEST, SOUTHEAST, SOUTHWEST))
			var/turf/move_dir/T = get_step(center, way)
			for (var/how in list("no Dir", "Dir 0", "a null Dir"))
				M.loc = center
				M.dir = turn(way, 180)
				switch (how)
					if ("no Dir")
						M.Move(T)
					if ("Dir 0")
						M.Move(T, 0)
					if ("a null Dir")
						M.Move(T, null)
				ASSERT(M.loc == T)
				check(M, way, "moved [way] with [how]")

			// It turns before it moves, so also when it can't move
			M.loc = center
			M.dir = turn(way, 180)
			T.refuses = TRUE
			T.seen_dir = null
			M.Move(T)
			T.refuses = FALSE
			ASSERT(M.loc == center)
			ASSERT(T.seen_dir == way)
			check(M, way, "kept from moving [way]")

		// A Dir that's given wins
		M.Move(locate(4, 3, z), WEST)
		check(M, WEST, "moved east with Dir WEST")

		// Further than a step
		M.loc = locate(2, 2, z)
		M.Move(locate(3, 4, z))
		check(M, NORTHEAST, "moved 1 east and 2 north")

		// Where it already is, only a Dir turns it
		M.Move(M.loc)
		check(M, NORTHEAST, "moved where it is")
		M.Move(M.loc, EAST)
		check(M, EAST, "moved where it is with Dir EAST")
		M.Move(null)
		check(M, EAST, "moved to null")

		// South when it isn't from turf to turf
		M.loc = null
		M.Move(center)
		ASSERT(M.loc == center)
		check(M, SOUTH, "moved out of nowhere")
		var/obj/box = new(locate(4, 3, z))
		M.dir = NORTH
		M.Move(box)
		ASSERT(M.loc == box)
		check(M, SOUTH, "moved into an obj")
		M.dir = NORTH
		M.Move(center)
		ASSERT(M.loc == center)
		check(M, SOUTH, "moved out of an obj")

		step(M, EAST)
		check(M, EAST, "stepped east")
		step_to(M, center)
		check(M, WEST, "stepped back to the west")

		del(box)
		del(M)

	world.maxz = world.maxz - 1
	world.maxx = old_maxx
	world.maxy = old_maxy
