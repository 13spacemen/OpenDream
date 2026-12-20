// break, continue and goto out of a try end it: its catch doesn't get an error from after it
/proc/LeftByBreak()
	for (var/i in 1 to 3)
		try
			break
		catch
			return "old catch"
	throw "later"

/proc/LeftByContinue()
	for (var/i in 1 to 3)
		try
			continue
		catch
			return "old catch"
	throw "later"

/proc/LeftByGoto()
	try
		goto after
	catch
		return "old catch"
	after:
	throw "later"

/proc/LeftInsideAnother()
	try
		for (var/i in 1 to 3)
			try
				break
			catch
				return "old catch"
		throw "later"
	catch (var/error)
		return error

/proc/LeftInsideAnotherThatEnded()
	try
		for (var/i in 1 to 3)
			try
				break
			catch
				return "old catch"
	catch
		return "old outer catch"
	throw "later"

/proc/ErrorFrom(proc_path)
	try
		return call(proc_path)()
	catch (var/error)
		return error

/proc/RunTest()
	for (var/proc_path in list(/proc/LeftByBreak, /proc/LeftByContinue, /proc/LeftByGoto, /proc/LeftInsideAnother, /proc/LeftInsideAnotherThatEnded))
		var/error = ErrorFrom(proc_path)
		if (error != "later")
			CRASH("[proc_path]: [error]")
