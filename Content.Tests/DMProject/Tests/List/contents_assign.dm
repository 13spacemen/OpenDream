// Changing the contents of a movable as a list. Everything here is what BYOND does.

var/global/list/deletions = list()
var/global/procs_called = 0

/obj/listed_item
	var/id

/obj/listed_item/New(loc, id)
	src.id = id

/obj/listed_item/Del()
	deletions += id
	if (!isnull(loc) || length(watched_box?.contents) > kept)
		deleted_early++
	..()

/obj/listed_box/Entered()
	procs_called++

/obj/listed_box/Exited()
	procs_called++

var/global/obj/watched_box
var/global/kept = 0
var/global/deleted_early = 0

/proc/make_box(names)
	var/obj/box = new /obj/listed_box
	for (var/i in 1 to length(names))
		new /obj/listed_item(box, copytext(names, i, i + 1))
	return box

/proc/item(atom/box, id)
	for (var/obj/listed_item/O in box)
		if (O.id == id)
			return O

/proc/order(atom/box)
	. = ""
	for (var/obj/listed_item/O in box)
		. += O.id

/proc/set_contents(obj/box, value)
	try
		box.contents = value
	catch
		return "error"
	return order(box)

// A new box of abcde with its contents set to the items with these ids. Those not in the box are in another.
/proc/set_to(names)
	var/obj/box = make_box("abcde")
	var/obj/other = make_box("xyz")
	var/list/L = list()
	for (var/i in 1 to length(names))
		var/id = copytext(names, i, i + 1)
		L += item(box, id) || item(other, id)
	return "[set_contents(box, L)] [order(other)]"

/proc/RunTest()
	// contents = list()
	ASSERT(set_to("caebd") == "caebd xyz")
	ASSERT(set_to("abcde") == "abcde xyz")
	ASSERT(set_to("ca") == "ca xyz") // The others are out
	ASSERT(set_to("cxabde") == "cxabde yz")
	ASSERT(set_to("ycx") == "ycx z")
	ASSERT(set_to("cacbade") == "cbade xyz") // The last time counts

	var/obj/box = make_box("abcde")
	ASSERT(set_contents(box, box.contents) == "abcde")
	var/obj/other = make_box("xyz")
	ASSERT(set_contents(box, other.contents) == "xyz")
	ASSERT(order(other) == "")
	for (var/value in list(null, 0, 5, "text", other))
		ASSERT(set_contents(make_box("abc"), value) == "")
	ASSERT(set_contents(make_box("abc"), list()) == "")

	box = make_box("abcde")
	box.contents = list(item(box, "c"), box, item(box, "a")) // It can't be in itself
	ASSERT(order(box) == "ca")

	// It stops at what can't be in there
	box = make_box("abcde")
	ASSERT(set_contents(box, list(item(box, "c"), "text", item(box, "a"))) == "error")
	ASSERT(order(box) == "c")
	box = make_box("abcde")
	ASSERT(set_contents(box, list(item(box, "c"), null)) == "error")
	ASSERT(order(box) == "c")

	// Dragging e in front of b, the way vgstation13 does it
	box = make_box("abcde")
	var/obj/e = item(box, "e")
	var/list/reordered = box.contents.Copy()
	var/index = reordered.Find(item(box, "b"))
	reordered -= e
	reordered.Insert(index, e)
	box.contents = reordered
	ASSERT(order(box) == "aebcd")
	// And to the end
	box.contents -= e
	box.contents += e
	ASSERT(order(box) == "abcde")

	// Operators and procs
	box = make_box("abcde")
	other = make_box("xyz")
	box.contents += list(item(other, "y"), item(box, "b"), item(other, "x"))
	ASSERT(order(box) == "acdeybx")
	box.contents -= list(item(box, "c"), item(box, "e"), item(other, "z"), null)
	ASSERT(order(box) == "adybx")
	ASSERT(order(other) == "z")
	box.contents |= other.contents
	ASSERT(order(box) == "adybxz")
	box.contents &= list(item(box, "z"), item(box, "d"), item(box, "a"))
	ASSERT(order(box) == "adz")
	other = make_box("x")
	box.contents ^= list(item(box, "d"), item(other, "x"))
	ASSERT(order(box) == "azx")

	box = make_box("abcde")
	box.contents.Cut(2, 4)
	ASSERT(order(box) == "ade")
	box.contents.len = 2
	ASSERT(order(box) == "ad")
	box.contents.len--
	ASSERT(order(box) == "a")
	box.contents.Cut()
	ASSERT(order(box) == "")

	box = make_box("abcde")
	other = make_box("xy")
	box.contents.Insert(2, item(other, "x")) // Last, whatever the index
	ASSERT(order(box) == "abcdex")
	box.contents.Insert(5, item(box, "a"))
	ASSERT(order(box) == "bcdexa")
	box.contents.Remove(item(box, "c"), item(other, "y"))
	ASSERT(order(box) == "bdexa")

	// What isn't allowed leaves them as they were
	var/errors = 0
	try
		box.contents.Swap(1, 2)
	catch
		errors++
	try
		box.contents[1] = item(box, "a")
	catch
		errors++
	try
		box.contents.len = 10
	catch
		errors++
	try
		box.contents += "text"
	catch
		errors++
	try
		box.contents += null
	catch
		errors++
	ASSERT(errors == 5)
	ASSERT(order(box) == "bdexa")

	// None of it calls Entered() or Exited(), which only Move() does
	ASSERT(procs_called == 0)

	// Those that only their loc kept are deleted, once all of them are out
	e = null
	reordered = null
	other = null
	watched_box = make_box("abcde")
	deletions.Cut()
	watched_box.contents = watched_box.contents
	ASSERT(deletions.len == 0)
	kept = 2
	watched_box.contents = list(item(watched_box, "d"), item(watched_box, "a"))
	ASSERT(order(watched_box) == "da")
	ASSERT(deletions.len == 3)
	ASSERT(!("a" in deletions) && !("d" in deletions))
	ASSERT(deleted_early == 0)

	watched_box = make_box("abcde")
	deletions.Cut()
	deleted_early = 0
	kept = 2
	watched_box.contents.Cut(2, 5)
	ASSERT(order(watched_box) == "ae")
	ASSERT(deletions.len == 3)
	kept = 0
	watched_box.contents = null
	ASSERT(deletions.len == 5)
	ASSERT(deleted_early == 0)
