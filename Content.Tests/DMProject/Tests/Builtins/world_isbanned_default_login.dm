// IGNORE: DM tests have no players, so DMTests.IsBanned.cs logs some in to this world
// A world that doesn't have its own IsBanned() refuses the players banned with world.SetConfig("ban", ...)

/proc/IsBannedSetBans()
	world.SetConfig("ban", "banned", "message=a+message")
	world.SetConfig("ban", "10.0.0.2", "message=an+address")
	return TRUE

/proc/IsBannedClearBans()
	for(var/name in world.GetConfig("ban"))
		world.SetConfig("ban", name, null)
	return TRUE
