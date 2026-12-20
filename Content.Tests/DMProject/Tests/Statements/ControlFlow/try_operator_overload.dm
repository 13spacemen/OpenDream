// An error in an operator overload goes to the catch around the operator, in the same proc or in one that called it.
// BYOND 516.1689 and older only ended the overload instead.
/var/error_line

/datum/throws/proc/Error()
	var/datum/throws/nothing
	error_line = __LINE__ + 1
	nothing.Error()

/datum/throws/proc/operator+=(value)
	throw "append"

/datum/throws/proc/operator+(value)
	. = 7
	throw "add"

/datum/throws/proc/operator-(value)
	Error()

/datum/throws/proc/operator*(value)
	try
		throw "multiply"
	catch (var/error)
		return error

/var/steps = ""

/proc/Append()
	var/datum/throws/T = new
	var/datum/throws/original = T
	try
		T += 1
		steps += "not reached"
	catch (var/error)
		steps += error
	ASSERT(T == original)
	steps += ";"

/proc/AddWithoutTry()
	var/datum/throws/T = new
	. = T + 1
	steps += "not reached"

/proc/Add()
	try
		AddWithoutTry()
		steps += "not reached"
	catch (var/error)
		steps += error
	steps += ";"

/proc/RunTest()
	for (var/i in 1 to 3)
		steps = ""
		Append()
		Add()
		if (steps != "append;add;")
			CRASH(steps)

	var/datum/throws/T = new
	ASSERT(T * 1 == "multiply")
	try
		T - 1
		CRASH("not reached")
	catch (var/exception/E)
		ASSERT(E.line == error_line)
