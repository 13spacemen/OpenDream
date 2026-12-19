// What's on the overlays and underlays lists of a /mutable_appearance is on everything it's used for
/obj/overlay_holder
	icon_state = "holder"

/datum/unit_test/mutable_appearance_overlays/proc/overlay_image(icon_state, color)
	var/image/I = image('icons.dmi', icon_state)
	I.color = color
	return I

/datum/unit_test/mutable_appearance_overlays/proc/mutable_overlay_image(icon_state)
	var/mutable_appearance/A = new('icons.dmi')
	A.icon_state = icon_state
	return A

// The icon states of an appearance's overlays and underlays, and of theirs: "state(overlays)<underlays>"
/datum/unit_test/mutable_appearance_overlays/proc/overlay_states(mutable_appearance/A)
	var/list/overlays = list()
	for(var/overlay in A.overlays)
		overlays += overlay_states(overlay)

	var/list/underlays = list()
	for(var/underlay in A.underlays)
		underlays += overlay_states(underlay)

	. = A.icon_state
	if(overlays.len)
		. += "([jointext(overlays, ",")])"
	if(underlays.len)
		. += "<[jointext(underlays, ",")]>"

/datum/unit_test/mutable_appearance_overlays/proc/assert_states(expected, value)
	var/states = overlay_states(value)
	if(states != expected)
		CRASH("Expected [expected], got [states]")

/datum/unit_test/mutable_appearance_overlays/proc/assert_on_object(expected, mutable_appearance/A)
	var/obj/overlay_holder/O = new
	O.overlays += A
	assert_states("holder([expected])", O)
	O.overlays -= A
	assert_states("holder", O)

/datum/unit_test/mutable_appearance_overlays/proc/test_uses()
	// Worn dyed clothes in vgstation13: an image with the dyes as overlays, on the clothes
	var/image/dyes = overlay_image("blank")
	dyes.overlays += overlay_image("dye", "#ff0000")
	var/mutable_appearance/worn = mutable_overlay_image("worn")
	worn.overlays += dyes
	worn.underlays += "under"
	assert_on_object("worn(blank(dye))<under>", worn)

	var/obj/overlay_holder/O = new
	O.overlays += worn
	var/mutable_appearance/A = O.overlays[1]
	A = A.overlays[1]
	A = A.overlays[1]
	ASSERT(A.color == "#ff0000")

	O.appearance = worn
	assert_states("worn(blank(dye))<under>", O)
	var/image/I = new(worn)
	assert_states("worn(blank(dye))<under>", I)
	I = overlay_image("other")
	I.appearance = worn.appearance
	assert_states("worn(blank(dye))<under>", I)
	I = overlay_image("other")
	I.overlays += worn
	assert_states("other(worn(blank(dye))<under>)", I)
	var/mutable_appearance/outer = mutable_overlay_image("outer")
	outer.overlays += worn
	assert_on_object("outer(worn(blank(dye))<under>)", outer)

	// A copy has its own lists
	var/mutable_appearance/copy = new(worn)
	copy.overlays += overlay_image("copy")
	assert_on_object("worn(blank(dye),copy)<under>", copy)
	assert_on_object("worn(blank(dye))<under>", worn)

	// Anything's overlays come along with its appearance
	O.overlays.Cut()
	O.overlays += overlay_image("thing")
	copy = new(O)
	copy.overlays += overlay_image("more")
	assert_on_object("worn(thing,more)<under>", copy)
	copy.appearance = overlay_image("plain")
	ASSERT(length(copy.overlays) == 0)
	assert_on_object("plain", copy)

/datum/unit_test/mutable_appearance_overlays/proc/test_assignment()
	var/mutable_appearance/A = mutable_overlay_image("a")
	var/list/given = list(overlay_image("x"), overlay_image("y"))
	A.overlays = given
	given += overlay_image("z")
	assert_on_object("a(x,y)", A)

	A.overlays = overlay_image("image")
	assert_on_object("a(image)", A)
	A.overlays = "text"
	assert_on_object("a(text)", A)
	A.overlays = null
	ASSERT(length(A.overlays) == 0)
	assert_on_object("a", A)
	A.overlays = A
	assert_on_object("a", A)
	A.overlays.len = 0
	assert_on_object("a", A)

	A.underlays = overlay_image("image")
	assert_on_object("a<image>", A)
	A.underlays = null
	assert_on_object("a", A)

// Until it's used, the lists hold what was put on them, and after that the appearances they had then
/datum/unit_test/mutable_appearance_overlays/proc/test_changes()
	var/image/I = overlay_image("one")
	var/mutable_appearance/A = mutable_overlay_image("a")
	A.overlays += I
	A.overlays += I
	ASSERT(A.overlays[1] == I)
	I.icon_state = "two"
	assert_on_object("a(two,two)", A)
	I.icon_state = "three"
	assert_on_object("a(two,two)", A)
	A.overlays += I
	A.overlays -= I
	assert_on_object("a(two,two)", A)

	// Code with an old list of it doesn't change it any more
	var/list/old = A.overlays
	assert_on_object("a(two,two)", A)
	old += I
	assert_on_object("a(two,two)", A)

/datum/unit_test/mutable_appearance_overlays/proc/test_not_overlays()
	var/mutable_appearance/A = mutable_overlay_image("a")
	A.overlays += null
	A.overlays += 5
	A.overlays += overlay_image("x")
	A.overlays += list(list(overlay_image("in a list")), overlay_image("y"))
	A.overlays += A
	var/obj/O = new /obj/overlay_holder
	A.overlays += O
	del(O)
	assert_on_object("a(x,y)", A)

	var/mutable_appearance/B = mutable_overlay_image("b")
	A.overlays += B
	B.overlays += A
	assert_on_object("a(x,y,b)", A)

/datum/unit_test/mutable_appearance_overlays/RunTest()
	test_uses()
	test_assignment()
	test_changes()
	test_not_overlays()
