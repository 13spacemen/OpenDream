// COMPILE ERROR OD2306
// A type can't set its verbs ("may not be set at compile-time")
/obj/no_compile_time_set
	verbs = null

/proc/RunTest()
	return
