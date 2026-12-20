// Text given for an icon is an icon state, even if it's the path of an icon
/obj/text_icon_holder
	icon = 'icons.dmi'
	icon_state = "holder"

/datum/unit_test/text_icon/proc/assert_icon_state(expected, mutable_appearance/A)
	if (!isnull(A.icon) || A.icon_state != expected)
		CRASH("Expected no icon and the icon state [expected], got '[A.icon]' and [A.icon_state]")

/datum/unit_test/text_icon/RunTest()
	for (var/text in list("icons.dmi", "missing.dmi", "mob"))
		assert_icon_state(text, image(text))
		assert_icon_state("tag", image(text, icon_state = "tag"))
		assert_icon_state("tag", new /image(text, null, "tag"))
		assert_icon_state(text, new /mutable_appearance(text))

		var/obj/text_icon_holder/O = new
		O.icon = text
		ASSERT(isnull(O.icon))
		var/image/I = image('icons.dmi')
		I.icon = text
		ASSERT(isnull(I.icon))

	// An overlay with a state but no icon gets the icon of what it's on
	var/obj/text_icon_holder/holder = new
	holder.overlays += "tag"
	holder.overlays += image("missing.dmi", icon_state = "tag")
	holder.overlays += image(null, icon_state = "tag")
	holder.overlays += image(null)
	ASSERT(holder.overlays.len == 4)
	ASSERT(holder.overlays[2] == holder.overlays[1])
	for (var/i in 1 to 3)
		var/image/overlay = holder.overlays[i]
		ASSERT(overlay.icon == 'icons.dmi')
		ASSERT(overlay.icon_state == "tag")
	var/image/no_state = holder.overlays[4]
	ASSERT(isnull(no_state.icon))
