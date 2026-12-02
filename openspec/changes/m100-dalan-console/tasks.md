Each stage is its own milestone and PR. A rule's ID moves to the front of its title in the PR that adds its test (proposal).

## 1. Prerequisites in the agent and the server
- [x] 1.1 Bot public or private (REL-64): milestone m101, PR #242 (`console_off` is in REL-66)
- [x] 1.2 Link a bot to a site of the same owner (REL-65): milestone m102, PR #244
- [x] 1.3 Owner-only console icon in the chat header of a linked bot (REL-67, CLI-153): milestone m103, PR #245
- [x] 1.4 The agent serves a site in-process, with no local port (AGT-24): milestone m104, PR #246
- [x] 1.5 Launcher and versions folder; restart after a crash on every system, Windows too (AGT-25): milestone m107, PR #249
- [x] 1.6 Build `dalan-windows-arm64.exe` in a release (DEL-12): milestone m106, PR #248
- [x] 1.7 Signed release manifest; the private key only in CI (DEL-11): milestone m108, PR #250
- [x] 1.8 `install.sh` / `install.ps1` on the sites domain root too, with no foreign host (AGT-29; `dalanet.ir` keeps it too): milestone m105, PR #247

## 2. Update and rollout
- [x] 2.1 `update` and `update_required` when a session opens; `Sites:AgentMinVersion`; the release's version in the agent (SITE-43, DEL-13): milestone m109, PR #251
- [x] 2.2 Background download, signature check, install when idle, rollback, `dalan update` (AGT-26, AGT-30): milestone m110, PR #253
- [x] 2.2b Blocked warning and update reports (AGT-27, AGT-28): milestone m113, PR #255
- [x] 2.3 Update reports, failure rate per version in the admin panel, automatic halt (ADM-30, ADM-31): milestone m113, PR #255
- [x] 2.4 Beta versions: the user turns them on; an admin makes a version public (ADM-32): milestone m114, PR #256
- [x] 2.5 Security alert door for the agent and Dalan's own alerts; revoke link (NTF-15 to NTF-18): milestone m115, PR #258

## 3. Console core (zero packages)
- [ ] 3.1 Console folder, owner-only modes, README, no leftover temporary file (CON-03, CON-06)
- [ ] 3.2 Sealed store: AES-GCM, key from DPAPI / Keychain / key file, atomic write, schema and migration (CON-04, CON-05)
- [ ] 3.3 Audit log in the folder, sealed lines (CON-07)
- [ ] 3.4 `dalan console`: name the PC site once, link the PC's bots, `uninstall` removes everything (CON-01, CON-02, CON-06)

## 4. Console access
- [ ] 4.1 Outer gates: SITE-29 forced on, `X-Dalan-User` is the saved owner (CON-09)
- [ ] 4.2 Console passkey: one-time code, WebAuthn register and login, ES256 and RS256, no package (CON-08, CON-10)
- [ ] 4.3 Console session and recent logins (CON-11, CON-12)
- [ ] 4.4 Only a private bot with a passkey; the server sends `console_off`, the agent cuts at once (REL-66, CON-13)
- [ ] 4.5 Alerts for passkey change and new PC, revoke link (CON-14)

## 5. Console features
- [ ] 5.1 Page: plain text output only, strict CSP, SSE with replay, POST input (CON-15, CON-16)
- [ ] 5.2 Claude Code chat, headless, per folder; `CLAUDE_CONFIG_DIR` per account (CON-17, CON-18)
- [ ] 5.3 Shell: off by default, CLI only, never root, idle close; ConPTY and forkpty by P/Invoke (CON-19 to CON-22)
- [ ] 5.4 Bot notices: done, waiting for a permission (CON-23)

## 6. Security review and release
- [ ] 6.1 Security review: path traversal, XSS in chat output, auth bypass, CSP, cookie flags, replay (CON-24)
- [ ] 6.2 Package check: zero packages in the agent; AOT and trim with no warning on every system (CON-01)
- [ ] 6.3 Beta to about 10 people; stable after zero failures; docs (DESIGN, ARCHITECTURE, PAGES, llms.txt); archive m100
