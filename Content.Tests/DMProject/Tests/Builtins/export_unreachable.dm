// world.Export() to a server that can't be reached gives a list without content, not a runtime

/proc/RunTest()
	// .invalid is reserved, so it never has an address
	var/list/response = world.Export("http://nohost.invalid/index.php?playlist=bar")

	ASSERT(islist(response))
	ASSERT(response["STATUS"] == "0 (null)")
	ASSERT(("CONTENT" in response) && isnull(response["CONTENT"]))
	ASSERT(isnull(file2text(response["CONTENT"])))
