// What happens to a key's association when its element is overwritten, removed or moved.
// Every expected value was read from BYOND 516.1689.

// The list's elements, then the associations of "a", "b", "c" and "x"
/proc/describe(list/L)
	var/elements = ""
	for(var/i in 1 to L.len)
		elements += "[isnull(L[i]) ? "null" : L[i]],"
	var/list/associations = list()
	for(var/key in list("a", "b", "c", "x"))
		associations += "[key]=[isnull(L[key]) ? "null" : L[key]]"
	return "len=[L.len] \[[elements]] [jointext(associations, " ")]"

/proc/RunTest()
	var/list/L

	L = list("a" = 1, "b" = 2)
	L[1] = "c"
	ASSERT(describe(L) == "len=2 \[c,b,] a=null b=2 c=null x=null") // index overwrite
	L["a"] = 9
	ASSERT(describe(L) == "len=3 \[c,b,a,] a=9 b=2 c=null x=null") // then set old key

	L = list("a" = 1, "b" = 2)
	L[1] = "a"
	ASSERT(describe(L) == "len=2 \[a,b,] a=null b=2 c=null x=null") // overwrite with same key

	L = list("a" = 1, "b" = 2)
	L[1] = "b"
	ASSERT(describe(L) == "len=2 \[b,b,] a=null b=2 c=null x=null") // overwrite with other keyed key
	L["a"] = 7
	ASSERT(describe(L) == "len=3 \[b,b,a,] a=7 b=2 c=null x=null") // then set a

	L = list("a", "a")
	L["a"] = 1
	L[1] = "x"
	ASSERT(describe(L) == "len=2 \[x,a,] a=null b=null c=null x=null") // dup, overwrite first
	L["a"] = 5
	ASSERT(describe(L) == "len=2 \[x,a,] a=5 b=null c=null x=null") // then set a

	L = list("a", "a")
	L["a"] = 1
	L[2] = "x"
	ASSERT(describe(L) == "len=2 \[a,x,] a=null b=null c=null x=null") // dup, overwrite second
	L["a"] = 5
	ASSERT(describe(L) == "len=2 \[a,x,] a=5 b=null c=null x=null") // then set a

	L = list("a", "x", "a")
	L["a"] = 1
	L -= "a"
	ASSERT(describe(L) == "len=2 \[a,x,] a=null b=null c=null x=null") // dup, remove
	L["a"] = 5
	ASSERT(describe(L) == "len=2 \[a,x,] a=5 b=null c=null x=null") // then set a

	L = list("a", "x", "a")
	L["a"] = 1
	L.Cut(1, 2)
	ASSERT(describe(L) == "len=2 \[x,a,] a=null b=null c=null x=null") // dup, cut first

	L = list("a", "x", "a")
	L["a"] = 1
	L.Cut(3, 4)
	ASSERT(describe(L) == "len=2 \[a,x,] a=null b=null c=null x=null") // dup, cut last

	L = list("a" = 1, "b" = 2)
	L.Cut(1, 2)
	L += "a"
	ASSERT(describe(L) == "len=2 \[b,a,] a=null b=2 c=null x=null") // cut then add

	L = list("a" = 1, "b" = 2)
	L.Swap(1, 2)
	ASSERT(describe(L) == "len=2 \[b,a,] a=1 b=2 c=null x=null") // swap

	L = list("a" = 1, "b" = 2)
	L.Insert(1, "a")
	ASSERT(describe(L) == "len=3 \[a,a,b,] a=1 b=2 c=null x=null") // insert dup of keyed
	L.Insert(1, "c")
	ASSERT(describe(L) == "len=4 \[c,a,a,b,] a=1 b=2 c=null x=null") // insert new

	L = list("a" = 1, "b" = 2)
	L.len = 1
	ASSERT(describe(L) == "len=1 \[a,] a=1 b=null c=null x=null") // len shrink
	L.len = 2
	ASSERT(describe(L) == "len=2 \[a,null,] a=1 b=null c=null x=null") // len grow
	L += "b"
	ASSERT(describe(L) == "len=3 \[a,null,b,] a=1 b=null c=null x=null") // add b back

	L = list("a" = 1, "b" = 2)
	L[1] = null
	ASSERT(describe(L) == "len=2 \[null,b,] a=null b=2 c=null x=null") // overwrite with null
	L += "a"
	ASSERT(describe(L) == "len=3 \[null,b,a,] a=null b=2 c=null x=null") // add a back

	L = list("a" = 1, "b" = 2)
	L[1] = 5
	ASSERT(describe(L) == "len=2 \[5,b,] a=null b=2 c=null x=null") // overwrite with number

	L = list("a" = 1)
	L += "a"
	ASSERT(describe(L) == "len=2 \[a,a,] a=1 b=null c=null x=null") // add dup of keyed
	L -= "a"
	ASSERT(describe(L) == "len=1 \[a,] a=null b=null c=null x=null") // remove one

	L = list("a" = 1)
	L["a"] = null
	ASSERT(describe(L) == "len=1 \[a,] a=null b=null c=null x=null") // set value null
	ASSERT("a" in L)

	L = list("a" = 1, "b" = 2)
	L[1] = "c"
	L += "a"
	ASSERT(describe(L) == "len=3 \[c,b,a,] a=null b=2 c=null x=null") // overwrite then add old key

	L = list("a" = 1, "b" = 2)
	L[2] = "a"
	ASSERT(describe(L) == "len=2 \[a,a,] a=1 b=null c=null x=null") // overwrite b with a (dup of keyed a)
	L[1] = "x"
	ASSERT(describe(L) == "len=2 \[x,a,] a=null b=null c=null x=null") // overwrite first a

	L = list("a" = 1, "b" = 2)
	var/list/C = L.Copy()
	C[1] = "c"
	ASSERT(describe(C) == "len=2 \[c,b,] a=null b=2 c=null x=null") // copy overwritten
	ASSERT(describe(L) == "len=2 \[a,b,] a=1 b=2 c=null x=null") // original

	L = list("a" = 1, "b" = 2)
	L.Swap(1, 1)
	ASSERT(describe(L) == "len=2 \[a,b,] a=1 b=2 c=null x=null") // swap self

	L = list("a", "b")
	L["b"] = 2
	L["a"] = 1
	ASSERT(describe(L) == "len=2 \[a,b,] a=1 b=2 c=null x=null") // set order

	L = list("a" = 1, "b" = 2, "c" = 3)
	L.Remove("b")
	ASSERT(describe(L) == "len=2 \[a,c,] a=1 b=null c=3 x=null") // remove middle

	L = list("a" = 1, "b" = 2)
	L |= "a"
	ASSERT(describe(L) == "len=2 \[a,b,] a=1 b=2 c=null x=null") // |= keyed

	L = list("a" = 1, "b" = 2)
	L.Insert(2, "x")
	L[2] = "a"
	ASSERT(describe(L) == "len=3 \[a,a,b,] a=1 b=2 c=null x=null") // insert then overwrite with keyed
	L[1] = "c"
	ASSERT(describe(L) == "len=3 \[c,a,b,] a=null b=2 c=null x=null") // overwrite first a

	L = list("a" = 1, "b" = 2)
	L[1] = L[1]
	ASSERT(describe(L) == "len=2 \[a,b,] a=null b=2 c=null x=null") // self-assign index

	L = list("a" = 1, "b" = 2)
	L.Cut()
	ASSERT(describe(L) == "len=0 \[] a=null b=null c=null x=null") // cut all
	L += "a"
	ASSERT(describe(L) == "len=1 \[a,] a=null b=null c=null x=null") // add back

	L = list("a" = 1, "b" = 2)
	L.Splice(1, 2, "c")
	ASSERT(describe(L) == "len=2 \[c,b,] a=null b=2 c=null x=null") // splice replace first
