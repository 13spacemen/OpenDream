// IGNORE: DM tests have no players, so DMTests.IsBanned.cs logs some in to this world
// What each return value of world.IsBanned() does to the player who is joining

var/global/list/isbanned_calls = list()

/world/IsBanned(key, address, computer_id, type)
	isbanned_calls += "[key]|[address]|[computer_id]|[type]"

	switch(key)
		if("Null") return null
		if("Zero") return 0
		if("EmptyText") return ""
		if("One") return 1
		if("Text") return "not shown"
		if("EmptyList") return list()
		if("ReasonOnly") return list("reason" = "not shown")
		if("Message") return list("reason" = "not shown", "message" = "a message", "desc" = "not shown")
		if("Desc") return list("reason" = "ckey", "desc" = "\nReason: <B>Griefing</B> &amp; more\nAppeal at <a href='https://example.com'>https://example.com</a>")
		if("EmptyMessage") return list("message" = "", "desc" = "a desc")
		if("LongMessage")
			. = "start"
			for(var/i in 1 to 10)
				. += . // 5120 characters
			return list("message" = .)
		if("Login") return list("Login" = 1, "message" = "not shown")
		if("LoginZero") return list("Login" = 0, "message" = "a message")
		if("Sleeps")
			sleep(1)
			return null
		if("SleepsBanned")
			sleep(1)
			return list("message" = "a message")
		if("Crashes") CRASH("before . is set")
		if("CrashesBanned")
			. = list("message" = "a message")
			CRASH("after . is set")
		if("Recurses") return isbanned_recurse()

	// vgstation13 refuses anyone with one of these blank
	if(!key || !address || !computer_id || computer_id == 2147483647 || computer_id == "2147483647")
		return list("message" = "invalid login data")

	return ..()

/proc/isbanned_recurse()
	return isbanned_recurse() + 1

// computer_id must be the one the player's client gets too
/proc/IsBannedClientTest(client/C)
	ASSERT(isbanned_calls[isbanned_calls.len] == "[C.key]|10.0.0.1|[C.computer_id]|[C.connection]")
	return TRUE

/proc/IsBannedCalls()
	return isbanned_calls.len

/proc/IsBannedSticky()
	world.SetConfig("SYSTEM/keyban", "stuck", "type=sticky&reason=R&message=stuck+message&admin=A")
	return TRUE

/proc/IsBannedUnstick()
	world.SetConfig("SYSTEM/keyban", "stuck", null)
	return TRUE
