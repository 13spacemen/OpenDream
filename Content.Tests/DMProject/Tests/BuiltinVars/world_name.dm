
/proc/RunTest()
	// Without one, the world has the name of its file. Its text is empty, whatever the name.
	ASSERT(initial(world.name) == null)
	ASSERT(length(world.name) > 0)
	ASSERT("[world]" == "")

	world.name = "Server: Space Station 13"
	ASSERT(world.name == "Server: Space Station 13")
	ASSERT("[world]" == "")

	world.name = ""
	ASSERT(world.name == "")

	world.name = 5
	ASSERT(isnull(world.name))

	world.name = "Space Station 13"
	world.name = null
	ASSERT(isnull(world.name))
