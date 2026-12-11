# m225: Console v2: connected devices

## Why
Difference 9 of the final audit (`console-v2/m213/audit.md`): the approved prototype's Settings → Devices starts with
"Connected devices", one row per device with Revoke, and "This device" marked. The console had no way to see them: the
list lives in Dalan, and the console page had no call for it.

## What changes
- SITE-63 (added): on a site in mode `passkey`, `GET /.dalan/passkey/devices` lists the owner's passkeys (id, name, made,
  last used, and which one this browser uses), and `POST /.dalan/passkey/revoke` removes one. Both need the owner's
  passkey session on that site; the POST is same-origin and counted (SITE-34); the passkey of this browser cannot be
  revoked there; no key, credential id or token ever leaves the server; the removal is in the audit log.
- CON-179 (added): Settings → Devices shows "Connected devices" first, from that call, with "This device" and Revoke
  (asks first).

## Security
The calls sit on the console's own address beside SITE-61 and SITE-62, so the console page uses the passkey cookie it
already has; no new token, no call from the console process to Dalan. A GET answer has no CORS header, so another site
cannot read it. Revoke cannot lock the owner out (the current passkey stays) and a removed passkey's sessions end at once
(SITE-32).

## Not changed
The add flows (CON-167). The prototype's Notifications box (push switch, sample notification) is not built: the console
has no push notifications, so there is nothing behind it.

## New settings
None.
