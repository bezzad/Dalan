## 0. Audit and rules (this change)
- [x] 0.1 Audit of the current provider; `docs/implementation/oauth-progress.md`
- [x] 0.2 Rules AUTH-56 to AUTH-71, CLI-190 to CLI-192; AUTH-42, AUTH-43 changed
- [x] 0.3 One skipped test per new rule (`OAuthIdpPendingTests.cs`), so DEL-02 holds

## 1. Provider core (next milestone)
- [x] 1.1 Apps (columns on `oauth_clients`, kind `app`) and migration, owner API `/api/oauth/apps` (AUTH-56); policies on both client kinds, old rows ANY (AUTH-57)
- [x] 1.2 Proof log per session; amr, acr, auth_time, prompt, max_age (AUTH-58, AUTH-59, AUTH-68) for site clients; apps follow with 1.1
- [x] 1.3 invalid_client 401, iss in the response, rate limits, proof log, amr (AUTH-59, AUTH-66, AUTH-68, AUTH-71)

## 2. Policies and user flow
- [x] 2.1 Account policy check at authorize, token (AUTH-57); refresh (AUTH-62) must call `AccountPolicies.IsMet`
- [x] 2.2 Missing-step flow A to F in `authorize.ts`, step-up, loop guard (AUTH-60, AUTH-69); impossible settings (AUTH-67, server; the dashboard part is CLI-190)
- [x] 2.3 Claims and the policy claim, `phone` scope (AUTH-61, AUTH-70); the app's phone switch is an owner API until CLI-190

## 3. Tokens
- [x] 3.1 Refresh with rotation and replay (AUTH-62); revoke and account events (AUTH-63)
- [x] 3.2 Logout (AUTH-64); key rotation and the separate sub key (AUTH-65)

## 4. Dashboard, docs, showcase
- [x] 4.1a Login with Dalan rules on a site client's page (CLI-190 part 1)
- [x] 4.1b My apps: Login with Dalan apps (CLI-190 part 2, after AUTH-56) with logo, description, fixed type, addresses and allowed scopes
- [x] 4.1c Save site rules together, list return hosts and scopes and cover credential changes in browser tests (CLI-190, AUTH-67)
- [x] 4.2 Public docs and tested examples (CLI-191); CORS for browser public apps (AUTH-72)
- [x] 4.3 Built with Dalan from a data file; Levelwise unpublished until 5.1 (CLI-192)

## 5. Levelwise and the gate
- [ ] 5.1 Levelwise integrates from the public docs only; every doc gap goes back to 4.2
- [ ] 5.2 Final report; archive

Open, 2026-12-25: a real login of Levelwise has not run yet (`docs/implementation/levelwise-integration-report.md`). The
showcase entry of Levelwise (PR 739) says only that it is served through Dalan. AUTH-42 and AUTH-43 in the main spec keep the
old text until this change is archived.
