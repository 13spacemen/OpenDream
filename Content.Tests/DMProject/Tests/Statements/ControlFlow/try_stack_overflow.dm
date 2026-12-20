// RUNTIME ERROR, NO RETURN
// NOBYOND: there, the catch gets the error
// The stack depth limit ends everything that was running in OpenDream. A try doesn't keep the error from being reported.

/proc/Recurse()
	return Recurse() + 1

/proc/RunTest()
	try
		Recurse()
	catch
		return
