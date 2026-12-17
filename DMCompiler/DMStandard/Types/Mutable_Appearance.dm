/mutable_appearance
	parent_type = /image

	// These are an image's, but BYOND's compiler doesn't know a mutable appearance has them
	var/tmp/loc as opendream_runtimeonly
	var/tmp/x as opendream_runtimeonly
	var/tmp/y as opendream_runtimeonly
	var/tmp/z as opendream_runtimeonly
	var/contents as opendream_runtimeonly

	// And these exist at compile time only
	var/vis_flags = 0
	var/tmp/list/vis_locs = null as opendream_unimplemented|opendream_nocompiletimeset
	var/pixloc/pixloc as opendream_unimplemented|opendream_nocompiletimeset