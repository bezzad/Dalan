# m82: Add a passkey on this device, with one tap

## Why
Owner (2026-11-30): today a passkey is added only with a one-time link from the terminal (`dalan passkey link`, SITE-31),
sent to the other device by hand. A passkey made on Linux lives in Chrome's Google Password Manager, so the owner's iPhone
could not use it, and making one for the iPhone needed the terminal again. A customer cannot do that. The standard way (as
on GitHub): log in once the normal way, the site offers a passkey, and the system's own window saves it on this device
(iCloud Keychain on iPhone and Mac, Google on Android).

## What changes
- SITE-39, SITE-41: the passkey login page has "Add this device". It sends the visitor through Dalan's login (SITE-26, AUTH-41). Only
  the site's owner, with a fresh Dalan login (`Sites:PasskeyAddLoginMinutes`, start 5), comes back with a one-time link
  made by the server, and the system window saves the passkey on this device. No terminal, no link to carry.
- SITE-40: every new passkey puts a notice in the owner's inbox (pushed, else SMS: NTF-12, NTF-13), with the site, the
  device name and the address, so a passkey the owner did not add is seen at once.
- CLI-142: My apps has "Add a passkey on this device" for a site in mode passkey.
- CLI-139 (modified): the note names "Add this device" first; `dalan passkey link` stays for the terminal and bots.

## Decisions (owner OK-ed the plan 2026-11-30)
- The passkey is as safe as the Dalan login (SMS, or Dalan's own login), as on GitHub, where a passkey is added after the
  password. The fresh login and the notice make a stolen, old session not enough and not silent.
- No consent screen for the owner: the site is the owner's own and gets nothing from this login (no login cookie is set).
- New setting: `Sites:PasskeyAddLoginMinutes` (start 5, 1 to 60).
