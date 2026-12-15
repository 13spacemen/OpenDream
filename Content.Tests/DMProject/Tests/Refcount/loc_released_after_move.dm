// A movable releases its old loc only once it has moved, so the old loc's Del() sees it gone and can move it again

var/global/list/seen = list()

/obj/loc_box
	var/obj/watched
	var/obj/new_home

/obj/loc_box/Del()
	seen += "deleted"
	if (watched.loc == src)
		seen += "still in loc"
	if (watched in src)
		seen += "still in contents"
	watched.loc = new_home
	..()

/proc/RunTest()
	var/obj/home = new
	var/obj/loc_box/box = new
	var/obj/item = new(box)
	box.watched = item
	box.new_home = home
	box = null // Only item.loc holds the box now

	item.loc = null
	ASSERT(jointext(seen, ",") == "deleted")
	ASSERT(item.loc == home)
	ASSERT(item in home)
