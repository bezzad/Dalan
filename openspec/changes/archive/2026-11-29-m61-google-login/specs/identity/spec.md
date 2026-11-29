## ADDED Requirements

### Requirement: AUTH-54 Login with Google
`GET /api/auth/google` SHALL start the Google OAuth web flow with a 256-bit state in a cookie, and `/api/auth/google/callback` SHALL check the state, get the user info and forget the token. A known Google id or verified email SHALL be that account; else a new account is made (AUTH-53). Failures SHALL redirect to `/?login_error=google_...`. Off (404) until `Identity:Google:ClientId` and `ClientSecret` are set; `GET /api/auth/settings` gives `google_login`.

#### Scenario: New Google user
- **WHEN** a person comes back from Google with a verified email no account has
- **THEN** a new account with that proven email is made, logged in and sent to `/dashboard/profile?signup=1`

#### Scenario: Known email
- **GIVEN** an account with the email `sara@example.com`
- **WHEN** a person logs in with the Google account of that email
- **THEN** it is that account, with its name, and the Google id is saved on it

#### Scenario: Failures
- **WHEN** the state is wrong, the person said no, the email is not verified, or Google cannot be reached
- **THEN** the code is `google_state`, `google_denied`, `google_no_email` or `google_unavailable`
