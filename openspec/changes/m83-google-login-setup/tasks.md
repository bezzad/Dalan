# Tasks

Owner asked 2026-11-30 (thread "Fix account merge and complete sign-up"): a separate task to turn on Google login later.
Steps in detail: docs/SERVER.md, "Log in with Google".

- [x] 1. The `server-setup` workflow takes `GOOGLE_CLIENT_ID` and `GOOGLE_CLIENT_SECRET` (OPS-26); tests
- [x] 2. docs/SERVER.md: the steps for the owner
- [ ] 3. The owner: check from the server that `oauth2.googleapis.com` answers (step 1 of the doc)
- [ ] 4. The owner: Google Cloud project, Branding, Audience (External, published), Web client with the redirect URI
  `https://dalanet.ir/api/auth/google/callback` (steps 2 and 3)
- [ ] 5. The owner: the two GitHub secrets, then run `server-setup` (step 4)
- [ ] 6. Check: the login card shows "Log in with Google" and a test login works; then archive this change

## Open, 2026-12-25
Steps 3 to 6 need the owner. Before the archive this rule needs a new ID: OPS-26 in the main spec is "Cookie keys survive a
restart" (tests of both rules carry the same ID).
