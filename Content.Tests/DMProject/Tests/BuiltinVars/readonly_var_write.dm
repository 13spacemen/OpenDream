// COMPILE ERROR OD2306
// A turf can't change its coordinates ("cannot change constant value")
/proc/RunTest()
	var/turf/T = locate(1, 1, 1)
	T.x = 2
