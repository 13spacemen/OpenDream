//Setup code - put whatever you need for testing here.
/turf
/turf/border
/mob/test

var/global/list/areas_by_type = list()
/area/New()
	areas_by_type[type] = src
	

//The actual tests
//NOTE: Tests placed in the IntegrationTests suite
// should actually require a normal server in order to work.
// Tests that only check generic DM behaviour that is not icon nor map-facing
// should be done within Content.Tests.
// ALSO NOTE: If you're getting strange results, try rebuilding to make sure this DM file is copied correctly.

//Basic sanity check that the map actually loads correctly.
/proc/test_world_init()
	var/a = 0
	var/b = 0
	for(var/turf/t in world)
		if(istype(t,/turf/border))
			b += 1
		else
			a += 1
	if(a + b != 75)
		CRASH("Map probably failed to load; expected 75 tiles in the map, instead found [a + b].")

//Called by GameTests.Input.cs
/proc/ask_without_as(client/C, default_value)
	return input(C, "Message", "Title", default_value)

/proc/ask_as_text(client/C, default_value)
	return input(C, "Message", "Title", default_value) as text

//Used by GameTests.Verbs.cs. Each marks what it ran on.
/mob/with_verb/verb/own_verb()
	src.name = "used"

/mob/with_verb/verb/say_verb(message as text)
	set name = "Say"
	usr.desc = message

/obj/carried/verb/carried_verb()
	set src in usr
	src.name = "used"

/obj/holder/verb/holder_verb()
	set src = usr.loc
	src.name = "used"

//Those that start with "menu" are in the right click menu
/obj/in_menu/verb/menu_default()
/obj/in_menu/verb/menu_in_usr()
	set src in usr
	src.name = "used"
/obj/in_menu/verb/menu_text(T as text)
	set src in usr
	src.desc = T
/obj/in_menu/verb/menu_no_category()
	set src in usr
	set category = null
/obj/in_menu/verb/menu_in_view()
	set src in view(1)
/obj/in_menu/verb/menu_in_world()
	set src in world
/obj/in_menu/verb/not_in_popup()
	set src in usr
	set popup_menu = 0
/obj/in_menu/verb/not_hidden()
	set src in usr
	set hidden = 1
/obj/in_menu/verb/not_invisible()
	set src in usr
	set invisibility = 100
/obj/in_menu/verb/not_implicit()
	set src = view(1)
/obj/in_menu/verb/not_usr_loc()
	set src = usr.loc
/mob/in_menu/verb/not_usr()
/mob/in_menu/verb/menu_obj(obj/O as obj in view())

/datum/unit_test/proc/RunTest()
	throw EXCEPTION("You must override RunTest()")

// CI runs these tests in both movement modes: Move() and Enter() share the work differently in this one
#ifdef TILE_MOVEMENT
/world
	movement_mode = TILE_MOVEMENT_MODE
#endif

/world/New()
	// prepare areas
	for(var/area_subtype in typesof(/area) - /area)
		new area_subtype()
	for(var/subtype in typesof(/datum/unit_test))
		if(subtype == /datum/unit_test) //skip the base class
			continue
		var/datum/unit_test/TEST = new subtype()
		TEST.RunTest()
		del(TEST) //and clean up
	world.log << "IntegrationTests successful, /world/New() exiting..."