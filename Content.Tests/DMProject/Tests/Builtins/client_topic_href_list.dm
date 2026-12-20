// A value in a link is decoded once, so it can hold an encoded ';' or '&', or be encoded twice.
// DM tests have no client, so DMTests.Topic.cs also sends this to a client's Topic() as a clicked link.
#define TEST_HREF "part=a%3D%2523%252C%3Bb%3D%26;text=50%25+%2B"

var/global/last_href
var/global/list/last_href_list

/client/Topic(href, href_list)
	last_href = href
	last_href_list = href_list

/proc/CheckHrefList(list/href_list)
	ASSERT(href_list ~= list("part" = "a=%23%2C;b=&", "text" = "50% +"))

/proc/RunTest()
	CheckHrefList(params2list(TEST_HREF))

/proc/CheckTopic()
	ASSERT(last_href == TEST_HREF) // Without the link's '?'
	CheckHrefList(last_href_list)
	ASSERT(last_href_list ~= params2list(last_href))
	return TRUE
