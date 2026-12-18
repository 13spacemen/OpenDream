// The default world.IsBanned() checks the bans made with world.SetConfig("ban", ...)

#ifndef OPENDREAM
// BYOND keeps each game's bans apart, by its hub entry
/world
	hub = "Anonymous.IsBannedTest"
	visibility = 0
#endif

/proc/check(key, address, computer_id)
	return world.IsBanned(key, address, computer_id, "seeker")

/proc/wait()
#ifndef OPENDREAM
	sleep(world.tick_lag) // BYOND reads a new ban as empty until the next tick
#endif

/proc/RunTest()
	for(var/name in world.GetConfig("ban"))
		world.SetConfig("ban", name, null)
	wait()

	ASSERT(isnull(check("KeyOne", "10.0.0.1", "1")))

	world.SetConfig("ban", "keyone", "reason=R&message=Go+away")
	world.SetConfig("ban", "10.0.0.2", "message=M")
	world.SetConfig("ban", "1337", "message=M") // A key, though it could be read as an address too
	world.SetConfig("keyban", "keythree", "message=M") // An older name for the same bans
	world.SetConfig("SYSTEM/keyban", "sticky", "type=sticky&message=M&keys=KeyNine,KeyFour&IP=10.0.0.5,10.0.0.6&computer_id=40,41&whitelist=keyfive,keysix")
	world.SetConfig("ban", "keysix", "message=Own")
	world.SetConfig("ban", "keyseven", "type=time&time=1000&message=M")
	world.SetConfig("ban", "keyeight", "type=time&time=0&message=M")
	wait()

	// Bans on a key, in any spelling that has the same ckey, and on an address
	var/list/result = check("Key One", "10.0.0.1", "1")
	ASSERT(istype(result) && result.len == 2)
	ASSERT(result["reason"] == "R" && result["message"] == "Go away")
	ASSERT(istype(check("KeyTwo", "10.0.0.2", "2"), /list))
	ASSERT(isnull(check("KeyTwo", "10.0.0.1", "1")))
	ASSERT(istype(check("1337", "10.0.0.1", "1"), /list))
	ASSERT(istype(check("KeyThree", "10.0.0.3", "3"), /list))

	// A sticky ban catches others by their key, address or computer
	ASSERT(isnull(check("KeyTwo", "10.0.0.4", "4")))
	ASSERT(istype(check("KeyFour", "10.0.0.4", "4"), /list))
	ASSERT(istype(check("KeyTen", "10.0.0.6", "10"), /list))
	ASSERT(istype(check("KeyEleven", "10.0.0.11", "41"), /list))

	// and then by the other details of those it caught
	result = check("KeyTwo", "10.0.0.4", "2")
	ASSERT(result["keys"] == "KeyNine,KeyFour,KeyTen,KeyEleven,KeyTwo")
	ASSERT(result["IP"] == "10.0.0.5,10.0.0.6,10.0.0.4,10.0.0.11")
	ASSERT(result["computer_id"] == "40,41,4,10,2")

	// The details of the player it's for are only added when they connect
	result = check("Sticky", "10.0.0.12", "12")
	ASSERT(result["IP"] == "10.0.0.5,10.0.0.6,10.0.0.4,10.0.0.11")
	ASSERT(isnull(check("KeyTwelve", "10.0.0.12", "12")))

	// Those on its whitelist aren't caught, but can still have a ban of their own
	ASSERT(isnull(check("KeyFive", "10.0.0.5", "40")))
	result = check("KeySix", "10.0.0.5", "40")
	ASSERT(result["message"] == "Own")

	// Timed bans
	result = check("KeySeven", "10.0.0.7", "7")
	ASSERT(text2num(result["time"]) > 900 && text2num(result["time"]) <= 1000)
#ifdef OPENDREAM
	ASSERT(isnull(check("KeyEight", "10.0.0.8", "8"))) // BYOND only removes the bans that are over when a player connects
#endif

	for(var/name in world.GetConfig("ban"))
		world.SetConfig("ban", name, null)
	wait()
	ASSERT(isnull(check("KeyOne", "10.0.0.1", "1")))
	ASSERT(isnull(check("Sticky", "10.0.0.4", "40")))
