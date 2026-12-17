// A movable can change its coordinates and loc, unlike a turf
/proc/movable_coordinates_writable(obj/O)
	O.loc = null
	O.x = 0
	O.verbs += /proc/RunTest

/proc/RunTest()
	return
