// fcopy_rsc() copies a file into the resource cache when it's called,
// so changing or deleting the file afterwards leaves the copy as it was.

/proc/RunTest()
	var/path = "fcopy_rsc_test.txt"
	fdel(path)

	text2file("abc", path)
	var/first = fcopy_rsc(path)
	ASSERT(isfile(first))
	fdel(path)
	ASSERT(!fexists(path))
	ASSERT(file2text(first) == "abc\n")

	// The file written again makes another copy, and the first keeps its text
	text2file("def", path)
	var/second = fcopy_rsc(path)
	ASSERT(file2text(second) == "def\n")
	ASSERT(file2text(first) == "abc\n")

	// Changed after it was copied, the copy doesn't change
	text2file("ghi", path)
	ASSERT(file2text(path) == "def\nghi\n")
	ASSERT(file2text(second) == "def\n")

	fdel(path)
