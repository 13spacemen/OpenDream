// Old games color whole messages with these, like SS13's "\blue<B>[message]</B>"
// BYOND shows the rest of the message in the color, and eats one space after the macro

/proc/RunTest()
	ASSERT("\blue<B>hi</B>" == "<font color=blue><B>hi</B>")
	ASSERT("\red The" == "<font color=red>The")
	ASSERT("a \green  b" == "a <font color=green> b")
