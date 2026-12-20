// The repeat argument of sound(), which was ignored: the sound ended once its file did

/proc/RunTest()
	var/sound/S = sound(null)
	ASSERT(isnull(S.repeat))
	S = new /sound
	ASSERT(isnull(S.repeat))

	S = sound(null, 1)
	ASSERT(S.repeat == 1)
	S = sound(null, repeat = 2, channel = 5)
	ASSERT(S.repeat == 2)
	S = new /sound(null, 1)
	ASSERT(S.repeat == 1)

	S = sound(null, 0)
	ASSERT(S.repeat == 0)
	ASSERT(!isnull(S.repeat))
	S = sound(null, repeat = null)
	ASSERT(isnull(S.repeat))

	// Another sound's isn't copied
	S = sound(sound(null, 1))
	ASSERT(isnull(S.repeat))
	S = sound(sound(null), 1)
	ASSERT(S.repeat == 1)
