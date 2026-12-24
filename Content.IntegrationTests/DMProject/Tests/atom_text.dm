// Changing the letter that something has in the map's text mode
/datum/unit_test/atom_text/RunTest()
	var/obj/O = new()
	O.text = "new"
	ASSERT(O.text == "new")

	var/mutable_appearance/copy = new(O)
	ASSERT(copy.text == "new")

	var/obj/other = new()
	other.appearance = O.appearance
	ASSERT(other.text == "new")

	O.text = null
	ASSERT(O.text == null)
	ASSERT(other.text == "new")

	var/image/I = image(null)
	ASSERT(I.text == null)
	I.text = "+"
	ASSERT(I.text == "+")
