// An atom's icon is a file, so operators on it give the atom a new one. Content.Tests has the rest, see IconOperators.dm.
/datum/unit_test/icon_operators_on_atoms/proc/pixel(icon)
	var/icon/I = icon(icon, "mob")
	return I.GetPixel(17, 16)

/datum/unit_test/icon_operators_on_atoms/RunTest()
	var/obj/O = new()
	O.icon = 'icons.dmi'
	O.icon -= rgb(0, 0, 0, 128)
	ASSERT(pixel(O.icon) == "#99009980")
	O.icon += "#102030"
	ASSERT(pixel(O.icon) == "#a920c980")
	O.icon *= 0.5
	ASSERT(pixel(O.icon) == "#55106580")
	O.icon = O.icon - "#100000"
	ASSERT(pixel(O.icon) == "#45106580")
	ASSERT(pixel('icons.dmi') == "#990099")

	// Changing an /icon doesn't change what got it before
	var/icon/I = new('icons.dmi')
	O.icon = I
	var/mutable_appearance/MA = new()
	MA.icon = I
	I -= rgb(0, 0, 0, 1)
	ASSERT(pixel(I) == "#99009901")
	ASSERT(pixel(O.icon) == "#990099")
	ASSERT(pixel(MA.icon) == "#990099")

	// No color, as from a container without reagents
	var/errors = 0
	try
		O.icon += null
	catch
		errors++
	ASSERT(errors == 1)
	ASSERT(pixel(O.icon) == "#990099")
	del(O)
