/database
	parent_type = /datum
	var/_binobj as opendream_unimplemented
	proc/Close()
	proc/Error()
	proc/ErrorMsg()
	New(filename)
	proc/Open(filename)

/database/query
	var/database/database as opendream_unimplemented
	proc/Add(text, ...)
	proc/Clear()
	Close()
	proc/Columns(column)
	Error()
	ErrorMsg()
	proc/Execute(database)
	proc/GetColumn(column)
	proc/GetRowData()
	New(text, ...)
	proc/NextRow()
	proc/RowsAffected()

	proc/Reset()
		set opendream_unimplemented = TRUE
