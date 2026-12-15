// A list releases what it takes out only once the change is done, so an element's Del() that changes the list doesn't break it

var/global/list/deleted_ids = list()
var/global/seen_assoc // What L["key"] held when an item was deleted

/datum/list_owner
	var/list/L
	var/alist/A

/datum/list_item
	var/id
	var/datum/list_owner/owner

/datum/list_item/New(id, datum/list_owner/owner)
	src.id = id
	src.owner = owner

/datum/list_item/Del()
	deleted_ids += id
	if (islist(owner.L))
		if ("key" in owner.L)
			seen_assoc = owner.L["key"]
		owner.L -= src
	if (islist(owner.A))
		owner.A -= src
	..()

/proc/make_items(datum/list_owner/owner, count)
	. = list()
	for (var/i in 1 to count)
		. += new /datum/list_item("[i]", owner)

/proc/RunTest()
	var/datum/list_owner/O = new

	// Cut()
	O.L = make_items(O, 3)
	O.L.Cut()
	ASSERT(deleted_ids.len == 3)
	ASSERT(O.L.len == 0)

	// Cut() of part of the list
	deleted_ids.Cut()
	O.L = make_items(O, 3)
	O.L.Cut(2, 3)
	ASSERT(jointext(deleted_ids, ",") == "2")
	ASSERT(O.L.len == 2)
	var/datum/list_item/first = O.L[1]
	var/datum/list_item/third = O.L[2]
	ASSERT(first.id == "1" && third.id == "3")
	first = null
	third = null

	// len
	deleted_ids.Cut()
	O.L.len = 0
	ASSERT(deleted_ids.len == 2)

	// Overwriting an element
	deleted_ids.Cut()
	O.L = make_items(O, 3)
	O.L[2] = "x"
	ASSERT(jointext(deleted_ids, ",") == "2")
	ASSERT(O.L.len == 3)
	ASSERT(O.L[2] == "x")
	var/datum/list_item/last = O.L[3]
	ASSERT(last.id == "3")
	last = null

	// Overwriting an associated value
	O.L = null
	deleted_ids.Cut()
	O.L = list("key" = new /datum/list_item("assoc", O))
	O.L["key"] = "new value"
	ASSERT(jointext(deleted_ids, ",") == "assoc")
	ASSERT(seen_assoc == "new value")
	ASSERT(O.L["key"] == "new value")

	// Deleting the list outright
	deleted_ids.Cut()
	O.L = make_items(O, 3)
	del(O.L)
	ASSERT(deleted_ids.len == 3)

	// alist
	deleted_ids.Cut()
	O.L = null
	var/datum/list_item/key1 = new("1", O)
	var/datum/list_item/key2 = new("2", O)
	O.A = alist((key1) = 1, (key2) = 2)
	key1 = null
	key2 = null
	O.A.Cut()
	ASSERT(deleted_ids.len == 2)
	ASSERT(O.A.len == 0)
