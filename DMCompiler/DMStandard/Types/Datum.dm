/datum
	var/tmp/type as opendream_compiletimereadonly|opendream_readonly
	var/tmp/parent_type as opendream_readonly

	var/tmp/list/vars as opendream_compiletimereadonly|opendream_readonly

	var/tag as opendream_nocompiletimeset

	proc/New()
	proc/Del()

	proc/Topic(href, href_list)

	proc/Read(savefile/F)

	proc/Write(savefile/F)
