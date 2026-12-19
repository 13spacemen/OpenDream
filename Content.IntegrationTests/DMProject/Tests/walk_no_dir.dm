// walk() with a Dir that isn't a direction stops a walk, and never starts one.
// vgstation13 grenades call walk(src, null, null) when picked up. The walk that started went nowhere, but each step put them
// back on the turf under whatever held them.
// Everything here passes in BYOND 516 too.

/obj/walk_no_dir
	var/moves = 0

/obj/walk_no_dir/Move(NewLoc, Dir)
	moves++
	return ..()

/datum/unit_test/walk_no_dir/RunTest()
	for (var/dir_value in list(0, null, "north", locate(1, 1, 1)))
		var/turf/T = locate(1, 1, 1)
		var/mob/holder = new(T)
		var/obj/bag = new(holder)
		var/obj/walk_no_dir/item = new(T)

		walk(item, dir_value, null)
		item.loc = holder
		sleep(3)
		if (item.loc != holder || (item in T))
			CRASH("walk(item, [json_encode(dir_value)]) took the item out of the mob holding it")

		item.loc = bag
		sleep(3)
		if (item.loc != bag || (item in T))
			CRASH("walk(item, [json_encode(dir_value)]) took the item out of the bag it was put in")

		// It ends a walk that's going
		item.loc = T
		walk(item, EAST, 1)
		walk(item, dir_value, 1)
		item.moves = 0
		sleep(3)
		if (item.moves || item.loc != T)
			CRASH("walk(item, [json_encode(dir_value)]) didn't stop the item's walk")

		del(item)
		del(bag)
		del(holder)
