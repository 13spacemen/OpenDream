// Setting the appearance var keeps the dir, unless it's set to a /mutable_appearance or is one's own var
/obj/appearance_dir_north
	dir = NORTH

/datum/unit_test/appearance_dir/RunTest()
	var/turf/T = locate(1, 1, 1)
	var/obj/east = new(T)
	east.dir = EAST
	var/image/east_image = image('icons.dmi', T, "mob", dir = EAST)
	var/mutable_appearance/north = new
	north.dir = NORTH

	for(var/atom/A in list(new /obj(T), new /mob(T), T, T.loc))
		A.dir = WEST
		A.appearance = east
		ASSERT(A.dir == WEST)
		A.appearance = east.appearance
		ASSERT(A.dir == WEST)
		A.appearance = north.appearance
		ASSERT(A.dir == WEST)
		A.appearance = east_image
		ASSERT(A.dir == WEST)
		A.appearance = /obj/appearance_dir_north
		ASSERT(A.dir == WEST)

		A.appearance = north
		ASSERT(A.dir == NORTH)
		A.dir = WEST
		ASSERT(A.dir == WEST)
		A.dir = initial(A.dir)

	var/image/I = image('icons.dmi', T, "mob", dir = WEST)
	I.appearance = east
	ASSERT(I.dir == WEST)
	I.appearance = north
	ASSERT(I.dir == NORTH)

	var/mutable_appearance/MA = new
	MA.dir = WEST
	MA.appearance = east
	ASSERT(MA.dir == EAST)
	MA.dir = WEST
	MA.appearance = east.appearance
	ASSERT(MA.dir == EAST)
	MA.dir = WEST
	MA.appearance = north
	ASSERT(MA.dir == NORTH)
