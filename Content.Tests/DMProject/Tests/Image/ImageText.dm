// The letter that something has in the map's text mode

/obj/letters
/obj/letters/named
	name = "Quite"
/obj/letters/given
	text = "<b>x</b>"

/proc/RunTest()
	var/obj/letters/O = new
	ASSERT(O.text == "l")
	ASSERT(new /obj/letters/named().text == "Q")
	ASSERT(new /obj/letters/given().text == "<b>x</b>")
