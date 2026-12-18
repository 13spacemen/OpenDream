/callee
	var/proc
	var/args
	var/const/type = /callee
	var/callee/caller as /callee|null|opendream_readonly
	
	var/name as text|null|opendream_readonly
	var/desc as text|null|opendream_readonly
	var/category as text|null|opendream_readonly
	var/invisibility = 0 as num|opendream_readonly
	
	var/file as text|null|opendream_readonly
	var/line as num|null|opendream_readonly
	
	var/src
	var/usr