// Scale() resizes what was drawn on the icon before it, not only the icon it started from.
// How the edge between the colors is smoothed isn't tested, only pixels well inside each color.

/proc/channel(icon/I, x, y, start)
	var/pixel = I.GetPixel(x, y)
	if(!pixel)
		return 0
	return text2num(copytext(pixel, start, start + 2), 16)

/proc/assert_red_top_right(icon/I, size, what)
	ASSERT(I.Width() == size && I.Height() == size)
	// Green is 255 in the white part and 0 in the red part
	if(channel(I, 1, 1, 4) < 200 || channel(I, size, 1, 4) < 200 || channel(I, 1, size, 4) < 200)
		CRASH("[what]: the red part is too big: [I.GetPixel(1, 1)], [I.GetPixel(size, 1)], [I.GetPixel(1, size)]")
	if(channel(I, size, size, 2) < 200 || channel(I, size, size, 4) > 50)
		CRASH("[what]: the top right is [I.GetPixel(size, size)], expected red")

/proc/RunTest()
	var/icon/blank = icon('expected_results/DrawBox.dmi', "")
	blank.Scale(64, 64)
	blank.DrawBox("#ffffff", 1, 1, 64, 64)

	var/icon/red = icon('expected_results/DrawBox.dmi', "")
	red.Scale(32, 32)
	red.DrawBox("#ff0000", 1, 1, 32, 32)

	var/icon/I = icon(blank)
	I.Blend(red, ICON_OVERLAY, 33, 33)
	assert_red_top_right(I, 64, "before scaling")
	I.Scale(8, 8)
	assert_red_top_right(I, 8, "smaller after Blend()")

	I = icon(blank)
	I.DrawBox("#ff0000", 33, 33, 64, 64)
	I.Scale(128, 128)
	assert_red_top_right(I, 128, "bigger after DrawBox()")

	// Drawing on it after Scale() uses the new size
	I.DrawBox("#ffffff", 65, 65, 128, 128)
	I.DrawBox("#ff0000", 97, 97, 128, 128)
	I.Scale(16, 16)
	assert_red_top_right(I, 16, "scaled twice")
