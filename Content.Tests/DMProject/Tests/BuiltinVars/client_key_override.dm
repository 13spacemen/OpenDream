// COMPILE ERROR OD2306
// /client can't set its own key, though its subtypes can
/client
	key = "a"

/client/client_key_override
	key = "a"

/proc/RunTest()
	return
