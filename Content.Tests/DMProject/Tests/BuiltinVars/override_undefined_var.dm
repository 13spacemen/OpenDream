// COMPILE ERROR OD2307
// A type can't override a var it doesn't have, as in BYOND ("undefined var")
/obj/override_undefined_var
	not_a_var = 1

/proc/RunTest()
	return
