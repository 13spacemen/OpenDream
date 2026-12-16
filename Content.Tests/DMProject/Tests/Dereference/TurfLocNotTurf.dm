// COMPILE ERROR OD0404
// A turf's loc is an /area, so a turf var isn't found on it
/turf
	var/turf_loc_test_var

/proc/RunTest()
	var/turf/T = locate(1, 1, 1)
	return T.loc.turf_loc_test_var
