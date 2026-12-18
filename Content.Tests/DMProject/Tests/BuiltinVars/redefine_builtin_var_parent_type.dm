// COMPILE ERROR OD2310
// The check knows a type's parent from parent_type, even when the var comes first
/redefine_builtin_var_parent_type
	var/loc
	parent_type = /obj

/proc/RunTest()
	return
