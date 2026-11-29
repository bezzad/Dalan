# Tasks

Owner asked 2026-11-28 (thread "Fix account merge and complete sign-up"). After m58 (merge). Next: m60 complete
sign-up (uses AUTH-48 unproven values), m61 Google login.

- [x] 1. Tests: AUTH-47 to AUTH-50, AUTH-39, SITE-28 (server), CLI-119, CLI-120 (client)
- [x] 2. Migration: users get first_name, last_name, national_id, phone_verified_at, email_verified_at,
      unverified_phone, unverified_email; email_links table; proven rows get created_at as verified time
- [x] 3. Server: profile endpoint, email link send and prove, IIdentityCheck and the built-in one, builder rule, SITE-28
- [x] 4. Client: account screen (red phone, email link state, profile form), the /verify-email page, texts fa and en
- [ ] 5. CI green, final review, merge, deploy, archive
