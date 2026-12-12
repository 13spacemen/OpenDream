/datum/thing

/proc/RunTest()
	// Setting the key that was just appended must not add it a second time
	var/list/L = list()
	var/datum/thing/first = new
	var/datum/thing/second = new

	L += first
	L[first] = 1
	ASSERT(L.len == 1)
	ASSERT(L[first] == 1)

	L += second
	L[second] = 2
	ASSERT(L.len == 2)
	ASSERT(L[1] == first)
	ASSERT(L[2] == second)
	ASSERT(L[second] == 2)

	// A key that is not the last element is still found
	L[first] = 3
	ASSERT(L.len == 2)
	ASSERT(L[first] == 3)

	// A key that is not in the list at all is still added
	L["new"] = 4
	ASSERT(L.len == 3)
	ASSERT(L[3] == "new")
	ASSERT(L["new"] == 4)

	L += "text"
	L["text"] = 5
	ASSERT(L.len == 4)
	ASSERT(L["text"] == 5)
