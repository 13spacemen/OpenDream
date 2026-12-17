// Through an untyped var or a type with x, BYOND allows x: a movable may change it, unlike a turf
/proc/search_write_not_everywhere_readonly()
	var/O
	O:x = 1
	var/obj/M
	M:x = 1

/proc/RunTest()
	return
