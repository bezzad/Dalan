# m173: a new device for the console, only from a device that has the passkey or from the computer

## Why
Owner (2026-12-07): a friend had a console and a passkey on the phone, not synced anywhere. On a desktop the friend could not
find how to add the desktop and did not understand the console. Also, anyone who logs in to the Dalan account (an SMS code is
enough) could add a passkey today (the web button, "Log in with Dalan" on the passkey page, the Telegram bot, or a key with
`dalan passkey link`) and so reach the terminal of the owner's computer. Owner's decisions: a new device only with a QR shown by
a device that already has the passkey, live 5 minutes; on the computer `dalan passkey link` still works, but asks for sudo.

## What changes
- SITE-60: once the owner has a passkey or a locked console, a passkey link is made only from a passkey session (SITE-61) or
  with the computer's proof (SITE-62). The web button, "Log in with Dalan" (SITE-39, SITE-55), the Telegram bot (TG-27) and a
  bare key get `passkey_proof_required`. The first passkey of an owner is made as before.
- SITE-61: `/.dalan/passkey/device` on a passkey site: for a browser logged in with the passkey, a QR of a one-time link that lives
  `Sites:PasskeyQrMinutes` (5), a count down and "New code"; and a field to approve a computer with its code (SITE-62).
- SITE-62: the console lock. `dalan console setup` locks the console to the computer: a secret only root can read (the proof) and
  a token for the tunnel. The first lock is free when the owner has no passkey; else the computer shows a code and a device with the
  passkey approves it on the device page. A locked console site goes online only with the tunnel token (no other computer takes it).
- AGT-35: `dalan console setup` asks for the sudo password (Windows: the Administrator prompt) once to keep the proof in a root-only
  file and lock the console; with no sudo it says so and goes on (the QR still works).
- AGT-36: `dalan passkey link|reset` asks for sudo when Dalan wants the proof, and prints the link with a QR in the terminal.
- CON-96: console Settings has "Add a device": it opens the device page.
- CLI-181: the user menu has "My consoles" when the user has a console; `/consoles` lists them with Open console, Add a device and
  the lock state.
- CLI-182: the console guide has the step "Add a new device".
- CLI-183: My bots shows a builder with no console a card about the console and "Install console".
- CLI-142 changes: My apps opens the device page in place of making a link.

## New settings
- `Sites:PasskeyQrMinutes` (5): life of the QR link and of a computer's approval code.

## Not changing
- The first passkey (setup's link, `Sites:PasskeyLinkMinutes` 15).
- Removing passkeys from My apps or `dalan passkey reset` (a locked owner still needs the proof for the next link).

## Known limits
- A console set up before m173 is not locked until `dalan console setup` runs again on its computer (one approval with the phone).
- An owner who loses every device with the passkey and the computer asks support.
