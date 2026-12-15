// Setting filters to a list of filter() objects releases only the filters it makes itself, not the ones it is given
// A /mutable_appearance keeps the given filter in its filters list, as in BYOND. OpenDream's test environment can't make
// an /image, nor give an atom the appearance its filters live in, but their filters vars are set by the same code.
#include "_helpers.dm"

/proc/RunTest()
	var/mutable_appearance/MA = new

	var/blur = filter(type="blur", size=1)
	MA.filters = list(blur)
	BYOND_POP_CACHE
	ASSERT(refcount(blur) == 2) // This proc and the filters list. The list's reference used to be released at once.
	ASSERT(MA.filters.len == 1)

	MA.filters = list()
	BYOND_POP_CACHE
	ASSERT(refcount(blur) == 1)
	ASSERT(blur) // It used to be deleted here, while this proc still held it
	ASSERT(blur:size == 1)

