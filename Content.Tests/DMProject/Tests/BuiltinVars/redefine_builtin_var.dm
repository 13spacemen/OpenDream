// COMPILE ERROR OD2310
// A subtype can't redefine a built-in var it inherits, as in BYOND ("conflicts with built-in variable")
/obj/redefine_builtin_var
	var/turf/loc

/proc/RunTest()
	return
