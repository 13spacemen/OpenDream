// browse_rsc() given anything but a file or an /icon is a runtime error, whoever it's sent to. Text isn't a file.
/mob/viewer

/proc/ErrorFor(target, file, name)
	try
		target << browse_rsc(file, name)
	catch (var/exception/E)
		return E.name

/proc/RunTest()
	var/mob/viewer/M = new
	var/list/empty = list()

	for (var/target in list(M, world, null))
		for (var/not_a_file in list(empty["missing"], "", "text", "turf.dmi", 5, new /datum, M, /mob, list(1)))
			var/error = ErrorFor(target, not_a_file, "file.png")
			if (error != "bad resource file")
				CRASH("[not_a_file] to [target]: [error]")

		for (var/file in list('turf.dmi', new /icon('turf.dmi'), file("missing.txt")))
			for (var/name in list("file.png", null, 5))
				var/error = ErrorFor(target, file, name)
				if (error)
					CRASH("[file] to [target] as [name]: [error]")

	ASSERT(isnull(ErrorFor(new /datum, 'turf.dmi', "file.png")))
