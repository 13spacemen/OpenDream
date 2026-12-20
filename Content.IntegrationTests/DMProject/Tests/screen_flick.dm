// Used by GameTests.ScreenFlick.cs. Shows an animation over the screen the way vgstation13 flashes someone: a flick() on an
// object that has nothing to draw by itself, before it's added to client.screen.

/obj/screen_flick
	icon = 'screen_flick.dmi'
	icon_state = "blank" // There's no such state
	screen_loc = "1,1 to 2,2"
	mouse_opacity = 2
	plane = 50

/obj/screen_flick/proc/show(mob/M)
	flick("flash", src)
	M.client.screen += src

/obj/screen_flick/proc/again()
	flick("flash", src)

// A button with a click animation that plays once
/obj/screen_flick/button
	icon_state = "still"

/obj/screen_flick/button/proc/click()
	flick("spin", src)
