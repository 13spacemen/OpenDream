// world.Export() to a server that can't be reached returns, and doesn't runtime

/proc/RunTest()
	// .invalid is reserved, so it never has an address
	var/list/response = world.Export("http://nohost.invalid/index.php?playlist=bar")

	ASSERT(islist(response))
	ASSERT(response["STATUS"] == "0 (null)")
	ASSERT(("CONTENT" in response) && isnull(response["CONTENT"]))
	ASSERT(isnull(file2text(response["CONTENT"])))

	ASSERT(isnull(world.Export("byond://nohost.invalid:1234?ping")))
