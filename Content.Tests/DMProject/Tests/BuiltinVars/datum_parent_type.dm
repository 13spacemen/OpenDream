// A datum's parent_type is null at runtime, as in BYOND
/proc/RunTest()
	var/datum/D = new
	ASSERT(isnull(D:parent_type))
	var/obj/O = new
	ASSERT(O:parent_type == /atom/movable)
