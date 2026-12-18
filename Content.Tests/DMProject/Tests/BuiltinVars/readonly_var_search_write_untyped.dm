// COMPILE ERROR OD2306
// Through an untyped var, BYOND checks every type with the var: locs is constant on all of them
/proc/RunTest()
	var/O = new /obj
	O:locs = null
