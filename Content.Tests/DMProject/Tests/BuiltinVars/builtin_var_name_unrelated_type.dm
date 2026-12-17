// A type that doesn't inherit a built-in var may have a var of that name, as in BYOND
/datum/builtin_var_name_unrelated_type
	var/loc = 1
	var/contents = 2
	var/static/dir = 3

/proc/RunTest()
	var/datum/builtin_var_name_unrelated_type/D = new
	ASSERT(D.loc == 1)
	ASSERT(D.contents == 2)
	ASSERT(D.dir == 3)
