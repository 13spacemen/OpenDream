//RUNTIME ERROR, RETURN TRUE
// NOBYOND -- this test won't work in the byond testing framework because it writes out runtimes
// world.Error() has the usr of the proc that had the error
var/datum/error_usr

/world/Error()
	error_usr = usr

/datum/usr_test/proc/Fail()
	usr = src
	CRASH("we're doing an error!")

/proc/RunTest()
	var/datum/usr_test/D = new
	D.Fail()
	return error_usr == D
