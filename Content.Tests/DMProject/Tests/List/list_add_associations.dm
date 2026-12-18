// Add() keeps the associations of a list that's added, as += does

/datum/key

/obj/key

/proc/RunTest()
	var/list/L = list()
	ASSERT(isnull(L.Add(list("name" = "Crate", "cost" = 10, "plain"))))
	ASSERT(L.len == 3)
	ASSERT(L["name"] == "Crate")
	ASSERT(L["cost"] == 10)
	ASSERT(isnull(L["plain"]))

	// A key that's there already is added again and takes the new value
	L = list("a" = 1, "b" = 2)
	L.Add(list("a" = 3))
	ASSERT(L.len == 3)
	ASSERT(L[3] == "a")
	ASSERT(L["a"] == 3)
	ASSERT(L["b"] == 2)

	// A single value leaves the associations alone
	L = list("a" = 1)
	L.Add("a")
	ASSERT(L.len == 2)
	ASSERT(L["a"] == 1)

	// Several arguments
	L = list()
	L.Add(list("a" = 1), "b", list("a" = 2, "c" = list("d" = 4)))
	ASSERT(L.len == 4)
	ASSERT(L["a"] == 2)
	ASSERT(L["c"]["d"] == 4)

	// The list itself
	L = list("a" = 1, "b" = 2)
	L.Add(L)
	ASSERT(L.len == 4)
	ASSERT(L["a"] == 1)
	ASSERT(L["b"] == 2)

	// The associated values live as long as the list does
	var/datum/key/key = new
	L = list()
	L.Add(list((key) = new /datum/key))
	ASSERT(istype(L[key], /datum/key))

	var/alist/AL = alist("a" = 1)
	AL.Add(alist("b" = 2), list("c" = 3, "d"))
	ASSERT(AL.len == 4)
	ASSERT(AL["a"] == 1)
	ASSERT(AL["b"] == 2)
	ASSERT(AL["c"] == 3)
	ASSERT(isnull(AL["d"]))

	// A key that's in an alist already takes a list's value, but not another alist's
	AL = alist("a" = 1, "b" = 2, "c" = 3)
	AL.Add(list("a" = 4, "b"), alist("c" = 5))
	ASSERT(AL.len == 3)
	ASSERT(AL["a"] == 4)
	ASSERT(AL["b"] == 2)
	ASSERT(AL["c"] == 3)
	AL |= list("a" = 6)
	ASSERT(AL["a"] == 4)

	// What's in an atom goes into an alist too
	var/obj/key/bag = new
	var/obj/key/thing = new(bag)
	AL = alist()
	AL.Add(bag.contents)
	ASSERT(AL.len == 1)
	ASSERT(thing in AL)

	// An atom's contents hold no associations, so they're written as a plain list
	var/obj/key/box = new
	var/obj/key/item = new
	box.contents.Add(list((item) = 3))
	ASSERT(item.loc == box)
	ASSERT(box.contents.len == 1)
	ASSERT(findtext(json_encode(box.contents), "\[") == 1)
	item.loc = null
	box.contents += list((item) = 3)
	ASSERT(findtext(json_encode(box.contents), "\[") == 1)
