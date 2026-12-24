## Why

The passkey pages on a site host show Persian and English together. It looks crowded, buttons wrap on a phone, and the right-to-left layout breaks. The console guide shows the same page in its pictures.

## What Changes

- Each passkey page (login, add a passkey, add a device, bot check) is in one language, also in its script and its hidden parts (SITE-75).
- The language is the link's `lang`, else the choice kept on that host, else `Accept-Language` as today (SITE-75).
- A round language button on each page switches it in place (SITE-76).
- Dalan's own links to a console and to these pages carry the user's language (CLI-206).
- The two passkey pictures of the console guide are taken again, one language each (CLI-198).

No change to passkey security, rate limits, one-time links or the login itself. The site error pages stay as they are.

## Capabilities

### New Capabilities

### Modified Capabilities

- `sites`: the language of the passkey pages (SITE-75, SITE-76, SITE-59, SITE-61).
- `client`: links to a console carry the language (CLI-206), pictures in one language (CLI-198).

## Impact

The site proxy, the client's links and cookie list, the console guide's pictures, one line of the console's Settings > Devices. New cookie on a site host: `__Secure-dalan_lang`. No new setting: it lives as long as the device mark (`Sites:PasskeyDeviceDays`).
