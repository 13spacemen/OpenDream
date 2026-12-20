// What sound() given something that isn't a sound does when it's output. DMTests.Sounds.cs has a client to output it to.

/proc/OutputSound(client/target, file, channel)
	target << sound(file, channel = channel)
	return TRUE // Not reached if the output is a runtime error

/proc/RunTest()
	// Not with "": BYOND logs an error about its cache
	for (var/file in list("missing.ogg", 5))
		world << sound(file)
