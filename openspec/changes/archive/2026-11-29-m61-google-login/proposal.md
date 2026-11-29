# m61: login with Google

## Why
The owner (2026-11-28): Google login will come too. Build it now behind settings; the owner adds the Google client later.

## What changes
- AUTH-54 (new): `GET /api/auth/google` and `/api/auth/google/callback`, the Google OAuth web flow (OpenID Connect), like
  GitHub (AUTH-27 to AUTH-29). Off until `Identity:Google:ClientId` and `ClientSecret` are set. A verified Google
  email of a known account is that account; a new account goes to sign-up (AUTH-53). `GET /api/auth/settings` gives
  `google_login`. A merge moves the Google id like the GitHub id.
- CLI-123 (new): a "Log in with Google" button with an inline mark, only when `google_login` is on.
- New settings (Identity:Google): `ClientId`, `ClientSecret` (empty), `CallbackUrl`
  (`https://dalanet.ir/api/auth/google/callback`), `AuthUrl`, `TokenUrl`, `UserInfoUrl` (Google's addresses),
  `StateSeconds` 600, `TimeoutSeconds` 10, `Tries` 3.
