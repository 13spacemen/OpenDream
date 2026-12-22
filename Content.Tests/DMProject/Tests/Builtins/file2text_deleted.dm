
// A deleted file has no text, even if it was read before
/proc/RunTest()
	var/path = "file2text_deleted_test.txt"
	fdel(path)
	ASSERT(file2text(path) == null)

	text2file("one", path)
	ASSERT(findtext(file2text(path), "one"))
	fdel(path)
	ASSERT(file2text(path) == null)
	ASSERT(file2text(file(path)) == null)

	text2file("two", path)
	ASSERT(findtext(file2text(path), "two"))
	ASSERT(!findtext(file2text(path), "one"))
	fdel(path)
