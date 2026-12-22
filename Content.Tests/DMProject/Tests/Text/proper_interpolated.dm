
// \proper and \improper stay in a string that has values in it, but not in a string that it's put into
/proc/RunTest()
	var/name = "bob"
	var/proper = "\proper[name]"
	ASSERT(proper != name)
	ASSERT(length(proper) > length(name))
	ASSERT("[proper]" == name)
	ASSERT("[proper]'s card" == "bob's card")
	ASSERT("\improper[uppertext(name)]" != "BOB")
