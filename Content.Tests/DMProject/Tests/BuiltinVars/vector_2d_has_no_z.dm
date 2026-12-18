// RUNTIME ERROR
// vector(x, y) is 2D: its z can't be set ("cannot write to vector/var/z")
/proc/RunTest()
	var/vector/V = vector(1, 2)
	ASSERT(V.len == 2)
	V.z = 1
