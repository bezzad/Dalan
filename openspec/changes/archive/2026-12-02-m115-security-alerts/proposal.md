# m115: security alerts with a revoke link (console stage 2, task 2.5)

## Why
Decision 15 of m100: the owner hears at once of a change that can open the account or the PC, and can end the
sessions it is about with one tap, on any device, logged in or not.

## What changes
- NTF-15 (from m100, split in four: NTF-15 to NTF-18): a new contract `ISecurityAlerts` in Notification. An alert is pushed to the
  user's devices (NTF-06); when no device takes it, it goes by email to the proven address (NTF-10). It is not an
  inbox notice, so it never becomes an SMS.
- Dalan's own alerts (Identity, NTF-17 for the device): a password change, the second factor turned on or off (Dalan has no passkey of its
  own; the second factor is its strongest proof), and a login from a new device. A new device is a browser with no
  known device cookie (`__Host-dalan_device`) of this user; the first login of an account, and the first login of each
  user after this deploy, only learns the device. A normal login sends nothing.
- NTF-16: the Dalan revoke link `/revoke#<token>` (256 random bits, only the hash kept, works once, live
  `Identity:RevokeLinkHours`, start 72): `POST /api/auth/revoke` with `token`, no session needed, ends every session
  of the user and forgets their trusted browsers (AUTH-44).
- NTF-18: the agent's door `POST /api/agent/alerts` (key or session, builder): `kind` (`console_passkey`, `new_pc`), `site`
  (a site of the user) and `token`; the server writes the text and the link
  `https://<site>.<Sites:Domain>/.console/revoke#<token>`, so a key can not send any other text or link. At most
  `Sites:AgentAlertsPerDay` (start 20) a day per user.
- CLI-160: the `/revoke` page for everyone; it posts the token and says how many sessions ended.

## New settings
`Identity:RevokeLinkHours` 72, `Identity:KnownDevicesPerUser` 20, `Sites:AgentAlertsPerDay` 20.
