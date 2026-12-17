/savefile
	var/cd
	var/list/dir
	var/eof
	var/name
	var/byond_build = 0
	var/byond_version = 0
	var/const/type = /savefile
	var/tmp/parent_type as opendream_readonly
	var/tmp/list/vars as opendream_readonly
	var/tag

	proc/New(filename, timeout)
	proc/Flush()
	proc/ExportText(path = cd, file)

	proc/ImportText(path = cd, source)
		set opendream_unimplemented = TRUE

	proc/Lock(timeout)
		set opendream_unimplemented = TRUE

	proc/Unlock()
		set opendream_unimplemented = TRUE
