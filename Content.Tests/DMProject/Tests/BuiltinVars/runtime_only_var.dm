// COMPILE ERROR OD0404
// BYOND's compiler doesn't know a mutable appearance's loc, though it's an image
/proc/RunTest()
	var/mutable_appearance/M = new
	return M.loc
