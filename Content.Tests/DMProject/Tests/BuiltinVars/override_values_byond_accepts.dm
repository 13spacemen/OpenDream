// Values BYOND accepts for built-in vars
/obj/override_values_byond_accepts
	alpha = 255
	layer = -1
	appearance_flags = 65535
	color = "#ff000080"
	invisibility = 101
	mouse_over_pointer = /obj
	transform = null
	filters = list(1)
	particles = new /particles
	overlays = null
	contents = list()
	name = 0
	density = TRUE
	gender = "plural"
	dir = 100000
	bound_x = -3

/obj/override_values_byond_accepts/color_matrix
	color = list(1, 0, 0, 0, 1, 0, 0, 0, 1)

/image/override_values_byond_accepts
	plane = -100000

/world
	view = "15x15"
	fps = 100

/proc/RunTest()
	return
