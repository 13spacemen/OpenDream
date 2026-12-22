
// \... at the end keeps the line open for what's output next. It has no text of its own.
/proc/RunTest()
	var/x = 5
	var/path = "no_newline_test.txt"
	fdel(path)
	ASSERT("[x]\..." != "5")
	ASSERT("[("[x], \...")]" == "5, ")

	ASSERT("\[1\] \"a\" .\." == ascii2text(91) + "1" + ascii2text(93) + " " + ascii2text(34) + "a" + ascii2text(34) + " ..")

	var/out = file(path)
	out << "one, \..."
	out << "two[x], \..."
	out << "three"
	out << "four \... five"
	out << "six"

	var/text = replacetext(file2text(path), ascii2text(13), "")
	fdel(path)
	ASSERT(text == "one, two5, three\nfour  five\nsix\n")
