// RUNTIME ERROR, RETURN TRUE
// NOBYOND: it doesn't report the error at all
// Unlike those in other operator overloads, an error in operator"" doesn't go to the catch of the proc that uses it

/datum/throws/proc/operator""()
	throw "text"

/proc/Text()
	var/datum/throws/T = new
	return "[T]"

/proc/RunTest()
	var/text = Text()
	try
		return text == Text()
	catch
		return FALSE
