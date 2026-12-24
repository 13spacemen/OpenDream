// Old games color whole messages with these, like SS13's "\blue<B>[message]</B>"
// BYOND shows the rest of the message in the color, and eats one space after the macro

/proc/RunTest()
	ASSERT("\blue<B>hi</B>" == "<font color=blue><B>hi</B>")
	ASSERT("\red The" == "<font color=red>The")
	ASSERT("a \green  b" == "a <font color=lime> b") // The macro is brighter than HTML's green
	ASSERT("\magenta a\white b" == "<font color=magenta>a<font color=white>b")

	// These aren't macros, but a new line and a tab
	ASSERT("\navy" == "\n" + "avy")
	ASSERT("\teal" == "\t" + "eal")
