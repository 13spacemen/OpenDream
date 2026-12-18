// The filters of an appearance, such as an overlay's, can be read
/obj/appearance_filters

/datum/unit_test/appearance_filters/RunTest()
	var/image/I = image('icons.dmi', "mob")
	I.filters += filter(type="blur", size=2)
	I.filters += filter(type="outline", size=1)

	var/obj/appearance_filters/O = new
	O.overlays += I
	O.overlays += image('icons.dmi', "mob")

	var/image/filtered = O.overlays[1]
	ASSERT(length(filtered.filters) == 2)
	ASSERT(filtered.filters[1]:type == "blur")
	ASSERT(filtered.filters[1]:size == 2)
	ASSERT(filtered.filters[2]:type == "outline")

	// Without any it's an empty list, not null
	var/image/plain = O.overlays[2]
	ASSERT(islist(plain.filters))
	ASSERT(!length(plain.filters))

	var/appearance = I.appearance
	ASSERT(length(appearance:filters) == 2)

	// It's a copy: the overlay keeps its own
	var/blur = filtered.filters[1]
	blur:size = 5
	ASSERT(filtered.filters[1]:size == 2)

	// And another atom can be given them
	O.filters = filtered.filters
	ASSERT(length(O.filters) == 2)
	ASSERT(O.filters[1]:size == 2)
