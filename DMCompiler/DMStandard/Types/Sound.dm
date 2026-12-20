/sound
	parent_type = /datum

	var/file = null
	var/repeat = null // TODO: 2 plays it forwards and backwards in BYOND, and here like 1
	var/wait = null
	var/channel = null
	var/volume = 100
	var/frequency = 0
	var/pitch = null as opendream_unimplemented
	var/pan = 0 as opendream_unimplemented
	var/params = null as opendream_unimplemented
	var/falloff = 1

	var/atom/atom
	var/transform
	var/x = 0
	var/y = 0
	var/z = 0

	var/environment = -1 as opendream_unimplemented
	var/echo as opendream_unimplemented
	var/len = 0 as opendream_unimplemented
	var/offset

	var/priority = 0 as opendream_unimplemented
	var/status = 0 as opendream_unimplemented

	New(file, repeat, wait, channel, volume)
		if (istype(file, /sound))
			var/sound/copy_from = file

			src.file = copy_from.file
			src.wait = copy_from.wait
			src.channel = copy_from.channel
			src.volume = copy_from.volume
		else
			if(file != null)
				src.file = file
			if (wait != null) src.wait = wait
			if (channel != null) src.channel = channel
			if (volume != null) src.volume = volume

		// BYOND doesn't copy this one from another sound
		if (repeat != null) src.repeat = repeat
