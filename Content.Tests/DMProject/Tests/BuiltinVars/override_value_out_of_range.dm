// COMPILE ERROR OD2308
// BYOND checks the values a type gives its built-in vars ("out of bounds")
/obj/override_value_out_of_range
	alpha = 256

/proc/RunTest()
	return
