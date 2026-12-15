// An /image holds no reference to its loc, as in BYOND, so moving it off its loc must not release one
// A /mutable_appearance stands in for the /image: it is one, and OpenDream's test environment can't make a plain /image
#include "_helpers.dm"

// Not name: movables have no appearance in OpenDream's test environment
/obj/image_loc_watched
	var/id
	var/list/deleted

/obj/image_loc_watched/Del()
	deleted += id
	..()

/proc/image_loc_watched(id, list/deleted)
	var/obj/image_loc_watched/O = new
	O.id = id
	O.deleted = deleted
	return O

/proc/RunTest()
	var/list/deleted = list()
	var/image/I = new /mutable_appearance

	var/obj/first = image_loc_watched("first", deleted)
	I.loc = first
	BYOND_POP_CACHE
	ASSERT(I.loc == first)
	ASSERT(refcount(first) == 1)

	// Moving the image off its loc used to release it, deleting it while this proc still held it
	I.loc = null
	BYOND_POP_CACHE
	ASSERT(!("first" in deleted))
	ASSERT(refcount(first) == 1)

	I.loc = first
	I.loc = image_loc_watched("second", deleted)
	BYOND_POP_CACHE
	ASSERT(!("first" in deleted))
	ASSERT(refcount(first) == 1)

	// Nothing else held the second loc, so it is gone, and the image's loc reads null
	ASSERT("second" in deleted)
	ASSERT(isnull(I.loc))

	// Deleting the image leaves its loc alone too
	I.loc = first
	I = null
	BYOND_POP_CACHE
	ASSERT(!("first" in deleted))
	ASSERT(refcount(first) == 1)

	first = null
	ASSERT("first" in deleted)
