/obj/article
	name = "thing"
	var/bare_name = "thing"
	var/proper = FALSE

/obj/article/accented
	name = "é"
	bare_name = "é"

/obj/article/improper
	name = "\improper 12:01"
	bare_name = "12:01"

/obj/article/proper
	name = "\proper name"
	bare_name = "name"
	proper = TRUE

/obj/article/proper/uppercase
	name = "Name"
	bare_name = "Name"

/obj/article/proper/sharp_s // Has no uppercase form
	name = "ß"
	bare_name = "ß"

/obj/article/proper/number
	name = "0ms|0%|0"
	bare_name = "0ms|0%|0"

/obj/article/proper/time
	name = "12:01"
	bare_name = "12:01"

/obj/article/proper/bracket
	name = "(tick)"
	bare_name = "(tick)"

/obj/article/proper/tag
	name = "<b>x</b>"
	bare_name = "<b>x</b>"

/obj/article/proper/underscore
	name = "_x"
	bare_name = "_x"

/datum/article
	var/name = "datum"
	var/gender = "plural"

/proc/RunTest()
	// Only a lowercase letter at the start makes a name improper
	for(var/type in typesof(/obj/article))
		var/obj/article/O = new type
		var/the = O.proper ? "" : "the "
		var/a = O.proper ? "" : "a "
		if("- [O]" != "- [the][O.bare_name]")
			CRASH("[type] was written as \"- [O]\"")
		if("- \a [O]" != "- [a][O.bare_name]")
			CRASH("\\a wrote [type] as \"- \a [O]\"")

	// Only atoms get an article without asking for one
	var/obj/article/O = new
	var/datum/article/D = new
	ASSERT("- [D]" == "- datum")
	ASSERT("- \the [D]" == "- the datum")
	ASSERT("- \a [D]" == "- some datum")

	// An assoc list's keys are bare names
	ASSERT(json_encode(list(O)) == "\[\"the thing\"]")
	ASSERT(json_encode(list((O) = 1)) == "{\"thing\":1}")
	ASSERT(json_encode(list((D) = O)) == "{\"datum\":\"the thing\"}")
