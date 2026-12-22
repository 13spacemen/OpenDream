/obj/kept
	var/ran = 0

/obj/kept/Del()
	ran++
	del(src)

/obj/kept/child/Del()
	..()

/obj/gone/Del()
	..()

// Only the built-in Del() deletes. An object whose own never calls it stays.
/proc/RunTest()
	var/obj/kept/K = new
	del(K)
	ASSERT(!isnull(K))
	ASSERT(K.ran == 1)

	var/obj/kept/child/C = new
	del(C)
	ASSERT(!isnull(C))
	ASSERT(C.ran == 1)

	var/obj/gone/G = new
	del(G)
	ASSERT(isnull(G))
