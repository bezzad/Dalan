## ADDED Requirements

### Requirement: CON-179 Connected devices in Settings → Devices
Settings → Devices SHALL start with "Connected devices": one row per passkey of the owner from `GET
/.dalan/passkey/devices` (SITE-63), with its name and when it was added and last used; this browser's row SHALL have a
"This device" badge, every other row a small Revoke that asks first and then posts `/.dalan/passkey/revoke`. A console not
opened through Dalan SHALL say so in the box. No sample device.

#### Scenario: Revoke the old laptop
- **GIVEN** the owner's passkeys "iPhone" (this device) and "Old laptop"
- **WHEN** the owner presses Revoke on "Old laptop" and confirms
- **THEN** the row goes, a toast says it was revoked, and "iPhone" stays with "This device"
