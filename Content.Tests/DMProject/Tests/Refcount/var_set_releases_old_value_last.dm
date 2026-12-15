// Setting a var releases its old value only once the new value is stored, so the old value's Del() sees the new one.
// /datum/hud/Destroy() in SS13 nulls vars holding lists of screen objects that take themselves out of those lists when deleted.

var/global/list/global_items
var/global/list/deleted_ids = list()
var/global/saw_old_list = 0 // Times a Del() found its datum still in the list it was released from

/datum/items_holder
	var/list/items
	var/static/list/static_items

/datum/items_holder/proc/RemoveFromStatic(datum/self_removing/item)
	if (item in static_items)
		saw_old_list++
	if (islist(static_items))
		static_items -= item

/datum/self_removing
	var/id
	var/datum/items_holder/holder
	var/pointer_to_list

/datum/self_removing/New(id, datum/items_holder/holder, pointer_to_list)
	src.id = id
	src.holder = holder
	src.pointer_to_list = pointer_to_list

/datum/self_removing/Del()
	deleted_ids += id
	if (holder)
		if (src in holder.items)
			saw_old_list++
		if (islist(holder.items))
			holder.items -= src
	..()

// Like SS13's screen objects, which take themselves out of a list they only know through a pointer to the var holding it
/datum/self_removing/via_pointer/Del()
	var/list/L = *pointer_to_list
	if (src in L)
		saw_old_list++
	if (islist(L))
		L -= src
	..()

/datum/self_removing/in_global/Del()
	if (src in global_items)
		saw_old_list++
	if (islist(global_items))
		global_items -= src
	..()

/datum/self_removing/in_static/Del()
	holder.RemoveFromStatic(src)
	..()

/proc/RunTest()
	// A datum's var
	var/datum/items_holder/H = new
	H.items = list(new /datum/self_removing("a", H), new /datum/self_removing("b", H), new /datum/self_removing("c", H))
	H.items = null
	ASSERT(deleted_ids.len == 3)
	ASSERT(("a" in deleted_ids) && ("b" in deleted_ids) && ("c" in deleted_ids))
	ASSERT(saw_old_list == 0)
	ASSERT(isnull(H.items))

	// The var set to another list
	deleted_ids.Cut()
	H.items = list(new /datum/self_removing("a", H), new /datum/self_removing("b", H))
	H.items = list("new")
	ASSERT(deleted_ids.len == 2)
	ASSERT(saw_old_list == 0)
	ASSERT(H.items.len == 1 && H.items[1] == "new")

	// Through a pointer to the var
	deleted_ids.Cut()
	var/p = &H.items
	H.items = list(new /datum/self_removing/via_pointer("a", null, p), new /datum/self_removing/via_pointer("b", null, p))
	H.items = null
	ASSERT(deleted_ids.len == 2)
	ASSERT(saw_old_list == 0)

	// A global var
	deleted_ids.Cut()
	global_items = list(new /datum/self_removing/in_global("a"), new /datum/self_removing/in_global("b"))
	global_items = null
	ASSERT(deleted_ids.len == 2)
	ASSERT(saw_old_list == 0)

	// A static var
	deleted_ids.Cut()
	H.static_items = list(new /datum/self_removing/in_static("a", H), new /datum/self_removing/in_static("b", H))
	H.static_items = null
	ASSERT(deleted_ids.len == 2)
	ASSERT(saw_old_list == 0)
