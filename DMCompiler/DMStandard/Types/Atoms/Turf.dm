/turf
	parent_type = /atom

	var/tmp/area/loc // BYOND types a turf's loc as /area, so T.loc.some_area_var compiles

	layer = TURF_LAYER

	Enter(atom/movable/O, atom/oldloc)
		if (!..())
			return FALSE
		if (!src.Cross(O))
			return FALSE
		
		for (var/atom/content in src.contents)
			if (!content.Cross(O))
				return FALSE

		return TRUE

	Exit(atom/movable/O, atom/newloc)
		if (!..())
			return FALSE
		return src.Uncross(O)
		// /atom/movable/Move() is responsible for calling Uncross() on contents

	Entered(atom/movable/Obj, atom/OldLoc)
		..()
		Crossed(Obj)
		// /atom/movable/Move() is responsible for calling Crossed() on contents

	Exited(atom/movable/Obj, atom/newloc)
		..()
		Uncrossed(Obj)
		// /atom/movable/Move() is responsible for calling Uncrossed() on contents
