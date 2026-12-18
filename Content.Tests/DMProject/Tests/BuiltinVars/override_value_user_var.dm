// A user var of a built-in var's name, on a type without that var, isn't checked
/datum/override_value_user_var
	var/alpha

/datum/override_value_user_var/sub
	alpha = 1000

/proc/RunTest()
	var/datum/override_value_user_var/sub/D = new
	ASSERT(D.alpha == 1000)
