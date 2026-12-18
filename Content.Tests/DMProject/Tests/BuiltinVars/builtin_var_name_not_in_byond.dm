// These types don't have these built-in vars in BYOND, though related types do, so user code may define them
/area/builtin_var_name_not_in_byond
	var/step_x
	var/step_y
	var/vis_contents
	var/vis_flags
	var/vis_locs

/turf/builtin_var_name_not_in_byond
	var/step_x
	var/step_y

/image/builtin_var_name_not_in_byond
	var/bound_width
	var/bound_height
	var/visibility
	var/vis_flags

/mutable_appearance/builtin_var_name_not_in_byond
	var/loc
	var/x
	var/y
	var/z
	var/contents

/dm_filter/builtin_var_name_not_in_byond
	var/blend_mode
	var/density
	var/factor
	var/threshold
	var/transform

/proc/RunTest()
	return
