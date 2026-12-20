// An error in an operator overload only ends the overload. It doesn't reach the try of the proc that used the operator.
/datum/throws/proc/Throw()
	throw "called"

/datum/throws/proc/operator+=(value)
	throw "append"

/datum/throws/proc/operator+(value)
	. = 7
	throw "add"

/datum/throws/proc/operator-(value)
	. = 7
	Throw()
	. = 8

/datum/throws/proc/operator*(value)
	try
		Throw()
	catch (var/error)
		return error

/var/steps = ""

/proc/UseOperators()
	var/datum/throws/T = new
	var/datum/throws/original = T
	T += 1
	ASSERT(T == original)
	steps += "a"
	ASSERT(T + 1 == 7)
	steps += "b"
	ASSERT(T - 1 == 8)
	steps += "c"
	ASSERT(T * 1 == "called")
	return "done"

/proc/RunTest()
	for (var/i in 1 to 3)
		try
			ASSERT(UseOperators() == "done")
			steps += "d"
		catch
			steps += "!"
		steps += "e"
	ASSERT(steps == "abcdeabcdeabcde")
