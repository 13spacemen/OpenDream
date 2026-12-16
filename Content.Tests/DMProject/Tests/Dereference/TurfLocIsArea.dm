// BYOND types a turf's loc as /area: its vars and procs can be used through it without a cast
/area
	var/turf_loc_test_var = 5

	proc/turf_loc_test_proc()
		return 6

/turf/proc/turf_loc_test_implicit()
	return loc.turf_loc_test_var

/proc/turf_loc_test(turf/T)
	return T.loc.turf_loc_test_var + T.loc.turf_loc_test_proc()

/proc/RunTest()
	// Only whether the procs above compile is tested: the test world has no turfs to call them on
	return
