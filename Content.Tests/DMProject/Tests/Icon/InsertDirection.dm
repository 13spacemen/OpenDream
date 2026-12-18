// MultiFrameOperations.dmi has one 4x4 state with four directions of two frames each. Every frame is transparent
// except for its top left pixel, a marker in a colour of its own.

#define SOUTHS list("#ff0000", "#ff00ff")
#define NORTHS list("#00ff00", "#00ffff")
#define EASTS  list("#0000ff", "#ff8000")
#define WESTS  list("#ffff00", "#8000ff")

/proc/LoadIcon()
	return icon('MultiFrameOperations.dmi')

// One direction, whose frames are those of EASTS
/proc/OneDirection()
	return icon('MultiFrameOperations.dmi', dir = EAST)

/proc/CheckDirection(what, icon/I, state, dir, list/expected)
	for(var/frame in 1 to length(expected))
		var/actual = I.GetPixel(1, 4, state, dir, frame)
		if(actual != expected[frame])
			CRASH("[what]: dir [dir] frame [frame] is [actual || "transparent"], expected [expected[frame] || "transparent"]")

/proc/CheckDirections(what, icon/I, state, list/south, list/north, list/east, list/west)
	CheckDirection(what, I, state, SOUTH, south)
	CheckDirection(what, I, state, NORTH, north)
	CheckDirection(what, I, state, EAST, east)
	CheckDirection(what, I, state, WEST, west)

/proc/RunTest()
	var/list/empty = list(null, null)

	// The inserted icon only has a south, so that goes into the given direction
	var/icon/I = LoadIcon()
	I.Insert(OneDirection(), "", NORTH)
	CheckDirections("one direction into north", I, "", SOUTHS, EASTS, EASTS, WESTS)

	I = new /icon()
	I.Insert(OneDirection(), "new", WEST)
	CheckDirections("one direction into the west of a new state", I, "new", empty, empty, empty, EASTS)

	// An icon with the direction gives its own. One with four gives its south to a diagonal.
	I = new /icon(OneDirection())
	I.Insert(LoadIcon(), "", NORTH)
	CheckDirections("four directions into north", I, "", EASTS, NORTHS, empty, empty)

	I = LoadIcon()
	I.Insert(LoadIcon(), "", NORTHEAST)
	CheckDirections("four directions into northeast", I, "", SOUTHS, NORTHS, EASTS, WESTS)
	CheckDirection("four directions into northeast", I, "", NORTHEAST, SOUTHS)
	CheckDirection("four directions into northeast", I, "", SOUTHWEST, empty)

	// Without a direction, every one of them gets it
	I = LoadIcon()
	I.Insert(OneDirection())
	CheckDirections("one direction into all", I, "", EASTS, EASTS, EASTS, EASTS)

	// A single frame leaves the others
	I = LoadIcon()
	I.Insert(OneDirection(), "", SOUTH, 2)
	CheckDirections("the second frame of south", I, "", list("#ff0000", "#ff8000"), NORTHS, EASTS, WESTS)

	I = LoadIcon()
	I.Insert(icon('MultiFrameOperations.dmi', dir = EAST, frame = 2))
	var/list/orange = list("#ff8000", "#ff8000")
	CheckDirections("a single frame into all", I, "", orange, orange, orange, orange)

	// Four directions don't go into the diagonals
	I = LoadIcon()
	I.Insert(OneDirection(), "", NORTHEAST)
	I.Insert(OneDirection(), "", NORTH)
	I.Insert(LoadIcon(), "", null, 1)
	CheckDirections("a frame of four directions into all", I, "", SOUTHS, list("#00ff00", "#ff8000"), EASTS, WESTS)
	CheckDirection("a frame of four directions into all", I, "", NORTHEAST, EASTS)
	I.Insert(icon('MultiFrameOperations.dmi', dir = SOUTH), "", null, 1)
	CheckDirection("a frame of one direction into all", I, "", NORTHEAST, list("#ff0000", "#ff8000"))

	// Too few frames repeat
	I = new /icon()
	I.Insert(OneDirection(), "", SOUTH, 4)
	CheckDirection("the fourth frame of a new state", I, "", SOUTH, list(null, null, null, "#0000ff"))
	I.Insert(OneDirection(), "", SOUTH)
	CheckDirection("two frames into four", I, "", SOUTH, EASTS + EASTS)

	// A frame too far past the last one isn't inserted
	I = LoadIcon()
	I.Insert(OneDirection(), "", SOUTH, 19)
	CheckDirections("the 19th frame", I, "", SOUTHS, NORTHS, EASTS, WESTS)
	I.Insert(OneDirection(), "", SOUTH, 18)
	ASSERT(I.GetPixel(1, 4, "", SOUTH, 18) == "#0000ff")

	// Only the first state is inserted, whatever its name
	var/icon/two_states = new /icon()
	two_states.Insert(LoadIcon(), "first")
	two_states.Insert(OneDirection(), "")
	I = new /icon()
	I.Insert(two_states, "new")
	ASSERT(length(icon_states(I)) == 1)
	CheckDirections("the first state", I, "new", SOUTHS, NORTHS, EASTS, WESTS)

	// What was done to the icon before doesn't happen to what is inserted after
	I = LoadIcon()
	I.Blend("#000000", ICON_MULTIPLY)
	I.Insert(OneDirection(), "", NORTH)
	var/list/black = list("#000000", "#000000")
	CheckDirections("insert after a blend", I, "", black, EASTS, black, black)

	var/icon/blended = new /icon(I)

	// What is done to the icon after does happen to it, in a new state too
	I = LoadIcon()
	I.Blend("#000000", ICON_MULTIPLY)
	I.Insert(OneDirection(), "new")
	I.Blend("#808080", ICON_SUBTRACT)
	CheckDirections("blend, insert a new state and blend", I, "", black, black, black, black)
	CheckDirection("blend, insert a new state and blend", I, "new", SOUTH, list("#00007f", "#7f0000"))

	// The icon takes the size of what is inserted
	var/icon/big = LoadIcon()
	big.Scale(8, 8)
	big.Insert(LoadIcon(), "new")
	ASSERT(big.Width() == 4 && big.Height() == 4)
	CheckDirections("into a bigger icon", big, "new", SOUTHS, NORTHS, EASTS, WESTS)

	// An empty icon changes nothing
	I = LoadIcon()
	I.Insert(new /icon(), "new")
	ASSERT(I.Width() == 4 && I.Height() == 4 && length(icon_states(I)) == 1)

	// The frames are in the order of a .dmi file, which the client reads
	I = blended
	fcopy(I, "insert_direction.dmi")
	I = icon(file("insert_direction.dmi"))
	CheckDirections("after a blend, from its file", I, "", black, EASTS, black, black)
	fcopy(two_states, "insert_direction2.dmi")
	I = icon(file("insert_direction2.dmi"), "first")
	CheckDirections("from its file", I, "", SOUTHS, NORTHS, EASTS, WESTS)
	I = null
	fdel("insert_direction.dmi")
	fdel("insert_direction2.dmi")
