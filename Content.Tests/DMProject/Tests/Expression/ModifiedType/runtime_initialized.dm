// A modified type's values replace those that the type sets when it's created, such as lists, before New() runs

/datum/thing
	var/list/access = list("type")
	var/list/unedited = list("type")
	var/list/seen_by_new

/datum/thing/New()
	seen_by_new = access

/datum/thing/child
	access = list("child")

/proc/RunTest()
	var/datum/thing/D = new /datum/thing{access = "edit"}()
	ASSERT(D.access == "edit")
	ASSERT(D.seen_by_new == "edit")
	ASSERT(D.unedited.len == 1 && D.unedited[1] == "type")

	D = new /datum/thing/child{access = 5}()
	ASSERT(D.access == 5)
	ASSERT(D.seen_by_new == 5)

	var/list/types = list(/datum/thing/child{access = "in list"})
	var/modified = types[1]
	D = new modified()
	ASSERT(D.access == "in list")
	ASSERT(D.seen_by_new == "in list")

	D = new /datum/thing/child()
	ASSERT(D.access.len == 1 && D.access[1] == "child")
