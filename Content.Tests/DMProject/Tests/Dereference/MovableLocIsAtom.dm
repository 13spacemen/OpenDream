// COMPILE ERROR OD0404
// Only a turf's loc is an /area: a movable's is any /atom, as in BYOND
/area
	var/movable_loc_test_var

/proc/RunTest()
	var/obj/O = new(locate(1, 1, 1))
	return O.loc.movable_loc_test_var
