// IGNORE: DM tests have no client, so DMTests.ClientRefcount.cs logs one in and runs these procs with it
// A client holds one reference to its eye and one to its statobj, however they are set

// Not name: movables have no appearance in OpenDream's test environment
/mob/refcount_watched
	var/id
	var/list/deleted

/mob/refcount_watched/Del()
	deleted += id
	..()

/proc/refcount_watched_mob(id, list/deleted)
	var/mob/refcount_watched/M = new
	M.id = id
	M.deleted = deleted
	return M

// The mob /client/New() makes. Each test leaves it for another, and nothing else holds it.
/world
	mob = /mob/first_login

var/global/list/first_login_events = list()

/mob/first_login/Logout()
	first_login_events += "Logout"
	..()

/mob/first_login/Del()
	first_login_events += "Del"
	..()

/proc/ClientEyeTest(client/C)
	var/list/deleted = list()
	var/mob/body = refcount_watched_mob("body", deleted)
	C.mob = body // The eye follows the mob
	ASSERT(C.eye == body)
	// The first mob lost its last references, and was only deleted once its Logout() was done
	ASSERT(jointext(first_login_events, ",") == "Logout,Del")

	var/held = refcount(body)
	C.eye = refcount_watched_mob("camera", deleted)
	ASSERT(refcount(body) == held - 1) // Setting client.eye used to release the old eye twice
	ASSERT(!("camera" in deleted)) // The eye holds the camera

	C.eye = body
	ASSERT(refcount(body) == held)
	ASSERT("camera" in deleted) // Nothing else held it

	// The player looks elsewhere and leaves the body for another mob, so only this proc holds the body now
	C.eye = refcount_watched_mob("second camera", deleted)
	C.mob = refcount_watched_mob("next body", deleted)
	ASSERT(refcount(body) == 1)
	var/mob/also_body = body
	also_body = null // With a reference released one time too many, the body was deleted here
	ASSERT(!("body" in deleted))

	body = null
	ASSERT("body" in deleted)
	return TRUE

/proc/ClientStatObjTest(client/C)
	var/list/deleted = list()
	var/mob/body = refcount_watched_mob("body", deleted)
	var/held = refcount(body)
	C.mob = body // The eye and statobj follow the mob
	ASSERT(C.eye == body)
	ASSERT(C.statobj == body)
	ASSERT(jointext(first_login_events, ",") == "Logout,Del")
	ASSERT(refcount(body) == held + 3) // The client's mob, eye and statobj. A new mob used to become the statobj without a reference.

	C.statobj = null
	ASSERT(refcount(body) == held + 2)
	C.statobj = body
	ASSERT(refcount(body) == held + 3)

	// The player leaves the body for another mob, and the eye and statobj go with them
	C.mob = refcount_watched_mob("next body", deleted)
	ASSERT(C.statobj == C.mob)
	ASSERT(refcount(body) == held)
	var/mob/also_body = body
	also_body = null // With a reference released one time too many, the body was deleted here
	ASSERT(!("body" in deleted))

	body = null
	ASSERT("body" in deleted)
	return TRUE
