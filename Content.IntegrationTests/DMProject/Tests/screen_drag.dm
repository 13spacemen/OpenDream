// Used by GameTests.ScreenDrag.cs. Takes a drag from one turf to another the way vgstation13 does to place conveyor belts,
// rods and floor tiles: with an unseen object over the whole screen, which gets out of the way once it's pressed.

/obj/screen_drag_item
	var/obj/screen_drag/active
	var/turf/pressed
	var/turf/dragged_over
	var/turf/dropped
	var/atom/dropped_on
	var/events = ""

/obj/screen_drag_item/proc/start(mob/user)
	pressed = null
	dragged_over = null
	dropped = null
	dropped_on = null
	events = ""
	active = new(src, user)

/obj/screen_drag
	icon = 'icons.dmi'
	icon_state = "blank" // There's no such state, as in the icons of vgstation13's items
	screen_loc = "WEST,SOUTH TO EAST,NORTH"
	mouse_opacity = 2
	var/obj/screen_drag_item/item
	var/mob/user
	var/obj/screen_drag_click/click

/obj/screen_drag/New(loc, mob/M)
	..()
	item = loc
	user = M
	click = new
	click.drag = src
	user.client.screen += src
	user.client.screen += click

/obj/screen_drag/proc/finish()
	if(click)
		click.hide()
		user.client.screen -= click
		click = null
	user.client.screen -= src
	item.active = null
	item = null
	loc = null

/obj/screen_drag/MouseDown(location, control, params)
	mouse_opacity = 0
	click.mouse_opacity = 2

	var/list/tiles = splittext(params2list(params)["screen-loc"], ",")
	var/turf/center = user.loc
	item.pressed = locate(center.x + text2num(splittext(tiles[1], ":")[1]) - user.client.view - 1, center.y + text2num(splittext(tiles[2], ":")[1]) - user.client.view - 1, center.z)
	item.events += "down "
	while(item)
		sleep(world.tick_lag)

/obj/screen_drag/MouseDrag(over_object, src_location, turf/over_location)
	if(istype(over_location))
		item.dragged_over = over_location
	if(click)
		click.hide()
		click = null

/obj/screen_drag/MouseDrop(over_object, src_location, over_location)
	if(item) // Not if that was a single click
		item.events += "drop "
		item.dropped = over_location
		item.dropped_on = over_object
		finish()

// Takes the place of the object that was pressed, until there's a drag. Letting go over it is a single click.
/obj/screen_drag_click
	icon = 'icons.dmi'
	icon_state = "blank"
	screen_loc = "WEST,SOUTH TO EAST,NORTH"
	mouse_opacity = 0
	var/obj/screen_drag/drag

// What qdel() leaves of it. It stays in client.screen.
/obj/screen_drag_click/proc/hide()
	drag = null
	invisibility = 101

/obj/screen_drag_click/MouseUp()
	if(drag)
		drag.item.events += "click "
		drag.finish()

/obj/screen_drag_crate
	icon = 'icons.dmi'
	icon_state = "mob"
	mouse_opacity = 2

// Gives the turfs of the map something to click on
/obj/screen_drag_item/proc/show_turfs()
	set_turfs('icons.dmi', 2)

/obj/screen_drag_item/proc/reset_turfs()
	set_turfs(null, 1)

/obj/screen_drag_item/proc/set_turfs(new_icon, new_mouse_opacity)
	for(var/turf/T in world)
		T.icon = new_icon
		T.mouse_opacity = new_mouse_opacity
