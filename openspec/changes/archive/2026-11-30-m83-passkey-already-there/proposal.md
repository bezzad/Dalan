# m83: Say why a password manager refuses a new passkey

## Why
Owner (2026-11-30): on the iPhone, "Add this device" with Chrome's password manager failed with "It did not work. Try again."
Chrome already held the owner's passkey (made on Linux, synced by Google), and the page lists the owner's passkeys
(`excludeCredentials`, SITE-30), so the browser refused with `InvalidStateError`. That is right, but the page did not say so.

## What changes
- SITE-42: on the add-passkey page, `InvalidStateError` says this password manager already has a passkey of the owner's, so
  the owner can log in with it or pick another password manager.
