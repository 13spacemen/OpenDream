// COMPILE ERROR OD2307
// BYOND's compiler doesn't know a filter's threshold, though filters have one at runtime
/dm_filter/override_runtime_only_var
	threshold = 1

/proc/RunTest()
	return
