# m165: a passkey link a person can follow

## Why
Owner (2026-12-07): a friend set up `dalan console setup` on Windows. The agent printed a bare address: it was not
clear that it must be opened to make the passkey. In Chrome the "Windows Hello" choice was missing (no Windows PIN),
so Chrome tried Google Password Manager and failed.

## What changes
- AGT-34: `dalan passkey link`, `dalan passkey reset` and `dalan console setup` print the link on its own line, with
  numbered steps: open it, press "Make the passkey", on Windows pick "Windows Hello" (no such choice: set a Windows PIN
  first), and how to get a new link.
- On a desktop the link opens in the default browser (same checks as AGT-16); `--no-open` stops it.
- In a Linux or macOS terminal the address is an OSC 8 link. Windows Terminal and Git Bash link it by themselves.

## Not changing
- No new setting. The passkey page itself stays as it is.
