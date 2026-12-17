// The : operator finds a var BYOND's compiler doesn't know
/proc/RunTest()
	var/mutable_appearance/M = new
	ASSERT(isnull(M:loc))
	var/obj/O = new
	ASSERT(O:visibility == 1)
