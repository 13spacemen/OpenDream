// Deleting an object releases its vars one at a time, so a released value's Del() can still set the object's vars

var/global/list/deleted_ids = list()

/datum/var_owner
	var/datum/var_child/child
	var/flag // Never set until the child's Del() sets it
	var/datum/var_child/leftover

/datum/var_child
	var/id
	var/datum/var_owner/owner

/datum/var_child/New(id, datum/var_owner/owner)
	src.id = id
	src.owner = owner

/datum/var_child/Del()
	deleted_ids += id
	if (owner)
		owner.flag = 1
#ifdef OPENDREAM
		// BYOND still holds this child in owner.child while releasing it, so nulling it releases the child again.
		// Linux BYOND 516.1689 logs that as "BUG: Bad ref"; Windows BYOND logs nothing.
		owner.child = null
#endif
		owner.leftover = new /datum/var_child("leftover")
	..()

/proc/RunTest()
	var/datum/var_owner/O = new
	O.child = new /datum/var_child("child", O)
	del(O)

	ASSERT("child" in deleted_ids)
#ifdef OPENDREAM
	// What the child's Del() set on the owner is released along with the owner's other vars. BYOND 516.1675 never deletes it.
	ASSERT("leftover" in deleted_ids)
#endif
