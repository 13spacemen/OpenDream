// The contents of a movable are in the order they went in. Everything here is what BYOND does.

/obj/ordered_item
	var/id

/obj/ordered_item/New(loc, id)
	src.id = id

/proc/make_box(names)
	var/obj/box = new /obj/ordered_item(null, "B")
	for (var/i in 1 to length(names))
		new /obj/ordered_item(box, copytext(names, i, i + 1))
	return box

/proc/item(atom/box, id)
	for (var/obj/ordered_item/O in box)
		if (O.id == id)
			return O

/proc/order(atom/box)
	. = ""
	for (var/obj/ordered_item/O in box)
		. += O.id

/proc/RunTest()
	// Entering, leaving and coming back
	var/obj/box = make_box("abcde")
	var/obj/other = make_box("xyz")
	ASSERT(order(box) == "abcde")

	var/obj/a = item(box, "a")
	var/obj/b = item(box, "b")
	var/obj/c = item(box, "c")
	b.loc = null
	ASSERT(order(box) == "acde")
	new /obj/ordered_item(box, "n")
	ASSERT(order(box) == "acden")
	b.loc = box
	ASSERT(order(box) == "acdenb")
	c.loc = other
	ASSERT(order(box) == "adenb")
	ASSERT(order(other) == "xyzc")
	del(a)
	ASSERT(order(box) == "denb")

	// What's put in what it's already in becomes the last
	box = make_box("abcde")
	a = item(box, "a")
	a.loc = box
	ASSERT(order(box) == "bcdea")
	b = item(box, "b")
	b.loc = box
	ASSERT(order(box) == "cdeab")
	c = item(box, "c")
	box.contents += c
	ASSERT(order(box) == "deabc")
	box.contents |= item(box, "d")
	ASSERT(order(box) == "deabc")

	// Everything that reads them agrees
	ASSERT(box.contents[1] == item(box, "d"))
	ASSERT(box.contents[5] == c)
	ASSERT(box.contents.len == 5)
	ASSERT(box.contents.Find(c) == 5)
	ASSERT(box.contents.Find(c, 1, 5) == 0)
	ASSERT(box.contents.Find(a, 3) == 3)
	ASSERT(box.contents.Find(a, 4) == 0)
	ASSERT(box.contents.Find(other) == 0)
	ASSERT(box.contents.Find(null) == 0)
	var/list/copy = box.contents.Copy(2, 4)
	ASSERT(copy.len == 2)
	ASSERT(copy[1] == item(box, "e"))
	ASSERT(copy[2] == a)
	ASSERT((locate(/obj/ordered_item) in box) == box.contents[1])

	// A loop goes over what was in there when it started
	box = make_box("abcde")
	var/looped = ""
	for (var/obj/ordered_item/O in box)
		looped += O.id
		O.loc = null
		if (O.id != "c")
			O.loc = box
	ASSERT(looped == "abcde")
	ASSERT(order(box) == "abde")

	// In others that are in others
	box = make_box("abc")
	other = make_box("xy")
	b = item(box, "b")
	box.loc = other
	other.contents += b
	b.contents += item(other, "x")
	ASSERT(order(box) == "ac")
	ASSERT(order(other) == "yBb")
	ASSERT(order(b) == "x")

	// Nothing can be in itself
	var/obj/inner = item(box, "a")
	box.loc = box
	ASSERT(box.loc == other)
	box.loc = inner
	ASSERT(box.loc == other)
	inner.contents += other
	ASSERT(isnull(other.loc))
	ASSERT(order(inner) == "")
	ASSERT(order(box) == "ac")
	box.loc = null
	ASSERT(order(other) == "yb")
