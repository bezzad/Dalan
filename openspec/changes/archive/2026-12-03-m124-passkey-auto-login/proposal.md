# m124: Passkey login with no tap, and no public "Add this device"

## Why
Owner (2026-12-03): the passkey page of an owner-only site (for example the console site) always shows "Add this device"
and waits for a tap on "Log in". No big site does that. The door is safe (only the owner, with a fresh Dalan login, gets a
link, SITE-41), but it should not be shown to every visitor. It should work as on GitHub: a browser that has a passkey gets
the system's passkey window at once; a new device first proves the owner with the normal login, and only then is offered
a passkey for this device.

## What changes
- SITE-54 (new): after a passkey login or a new passkey, the site host keeps a device mark cookie
  (`__Host-dalan_passkey_device`, `Sites:PasskeyDeviceDays`, start 400). It is only a hint and opens nothing.
- SITE-55 (new): `/.dalan/passkey` with the mark is the login page; it asks for the passkey at once, with no tap
  where the browser allows it (iOS 17.4 and later, Chrome, Firefox), and has no "Add this device". After a cancel it shows
  "Try again" and "Log in with Dalan". Without the mark there is no page: the browser goes straight to Dalan's login of
  SITE-39. A stranger only ever sees Dalan's own login and `owner_only` (SITE-41).
- SITE-56 (new), SITE-39 (modified): the page after Dalan's login is "Add a passkey for this device"; it opens the system window at once,
  and has "I have a passkey on another device" (the passkey login, for a phone over QR or another password manager).

## Decisions
- The owner check stays on the server, as in m82: Dalan's authorize step lets only the owner through, with a Dalan login
  newer than `Sites:PasskeyAddLoginMinutes` (SITE-41). The mark changes only which page comes first.
- The mark is per site host (`__Host-`), so no sibling site can read or set it. A second site of the owner on a device
  with a passkey goes once through Dalan's login and then picks "I have a passkey on another device"; after that it has the mark.
- New setting: `Sites:PasskeyDeviceDays` (start 400, 1 to 400; browsers keep a cookie at most 400 days).
