## Decisions

- **One question.** A 401 or a redirect only makes the page ask `./`. A redirect to `/.dalan/passkey` is the end of the sign-in. A page of the console means its own cookie was renewed by that answer (`cookie_ttl` is shorter than 24 hours now): the call goes again once with the new csrf token. No answer, a 5xx or a 401 of the console itself (CON-26, CON-467) says nothing, so the page stays.
- **Straight to the passkey page**, not a reload: the service worker never touches that address, so neither its kept shell nor its handling of a redirect can stand in the way. The return address is built from the page's own base and `#view`; the gate checks it again (SITE-30).
- **One trip.** While a load is on its way nothing starts another for 20 seconds. A hidden page waits until it is seen, because a phone stops it half way.
- **What goes along.** Text and the chat's identity in `localStorage` under this tab's name, so they also survive an app the phone closed on the passkey page; a window with no name takes the newest. Files need their bytes, so they go to IndexedDB, as an `ArrayBuffer`: WebKit refused the `File` itself in the tests. Both are removed as the page comes back, and by Sign out (CON-80).
- **Never twice.** A message on its way comes back as the parked message of CON-317: the same id, and not at all when the history already shows it. A message the page gave up before it left (no ack twice, as after a phone's sleep) waits in the box.
- **Without Dalan** (`localhost`, CON-471) there is no passkey page: the page loads itself again, as before.

## Risks

- Forms of the Settings pages are not kept; the page itself is.
- A browser that refuses IndexedDB: the page stays with the files and its Sign in button (CON-466).
