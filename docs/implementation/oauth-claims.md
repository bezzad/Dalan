# Login with Dalan: claims and tokens reference (draft)

Draft for the public docs (CLI-191). Only what the server does today (main after m316 "claims and tokens"). Issuer =
`Admin:SiteUrl` = `https://dalanet.ir`. Rules: AUTH-42, AUTH-43, AUTH-61, AUTH-62, AUTH-63, AUTH-68, AUTH-70.

## Tokens

| Token | Form | Life | Where it works | Ends early when |
|---|---|---|---|---|
| Code | opaque, one use | `Identity:OAuthCodeSeconds` (60 s) | `/oauth/token` once | used twice (also ends every token made from it) |
| ID token | JWT, RS256 (or ES256, per client, AUTH-73), `kid` = RFC 7638 thumbprint | `exp` = `iat` + `Identity:OAuthTokenMinutes` (10 min) | checked by the app with the JWKS | — (the app checks `exp`) |
| Access token | opaque (43 base64url characters, not a JWT) | `Identity:OAuthTokenMinutes` (10 min) | `GET`/`POST /oauth/userinfo` only | revoked; refresh family ended; consent removed; client off; account suspended or deleted |
| Refresh token | opaque, one use, rotated | family: `Identity:OAuthRefreshDays` (30 days) from the login, never longer | `/oauth/token` with `grant_type=refresh_token` | used twice (ends the family); revoked; the same events as the access token |

Dalan keeps only SHA-256 hashes of codes, access tokens, refresh tokens and secrets. None is written to a log.

With an owner session, `GET /api/oauth/clients/{clientId}/sign-ins` returns the most recent authorize and token outcomes.
`Identity:OAuthSignInLog` defaults to 50 per client. Only known requirements and scopes are kept. Callback queries are omitted.
`POST /api/oauth/clients/{clientId}/test` checks the saved policies against that session. A missing step returns the reason,
choices and policy evidence. Success returns the signing algorithm and decoded claims. Optional `email=true` and `phone=true`
query flags request the owner's contacts within the saved permissions. There is no redirect or change to consent.

## Scopes

| Scope | Gives |
|---|---|
| `openid` | needed; the ID token, `sub` and the policy claim |
| `profile` | `name`, `preferred_username` (when set) |
| `email` | `email`, `email_verified`, only when the user ticks it on the consent screen |
| `phone` | `phone_number`, `phone_number_verified`, only when the app turned the phone on (`PUT /api/oauth/clients/{site}/phone` `{"phone_allowed":true}`) and the user ticks it |
| `offline_access` | a refresh token; the consent screen says "Staying connected without a new login" |

Any other scope is left out. A refresh may ask for the same scopes or fewer (`scope` form field); more is 400 `invalid_scope`
and the refresh token stays unused.

## Claims

"Where": I = ID token, U = userinfo. "Life": "login" = fixed at the login (a refresh keeps it); "now" = read from the account
when the token or the userinfo answer is made.

| Claim | Type | Where | Needs | Life | Meaning |
|---|---|---|---|---|---|
| `iss` | string | I | — | — | `https://dalanet.ir` |
| `sub` | string (43 base64url) | I, U | — | stable | the user's id for this client only; two clients get different values |
| `aud` | string | I | — | — | the client id (one audience, so no `azp`) |
| `exp`, `iat`, `nbf` | number (seconds) | I | — | token | `exp` = `iat` + 10 min |
| `nonce` | string | I | the app sent it | code only | never in a refreshed ID token |
| `auth_time` | number | I | — | login | the newest proof this login used; a refresh never changes it |
| `acr` | string | I | — | login | the met method policy: `https://dalanet.ir/acr/<policy-in-dashes>` |
| `amr` | string array | I | — | login | RFC 8176 `pwd`, `sms`, `otp`, `mfa`; Dalan's `email`, `github`, `google`, `totp` |
| `name` | string | I, U | `profile` | now | display name |
| `preferred_username` | string | I, U | `profile` | now | only when the user set one |
| `email` | string | I, U | `email` + tick | now | the account's email |
| `email_verified` | boolean | I, U | `email` + tick | now | true only with Dalan's own proof |
| `phone_number` | string (E.164) | I, U | `phone` + app switch + tick | now | the account's phone |
| `phone_number_verified` | boolean | I, U | `phone` + app switch + tick | now | true only with Dalan's own proof |
| `https://dalanet.ir/policy` | object | I, U | — (always) | requirements: now; `authentication_satisfied`: login | see below |

A missing claim never means "verified". Read `email_verified` and `phone_number_verified` only when present, and the
policy claim always.

### The policy claim `https://dalanet.ir/policy`

```json
{"account_requirement":"VERIFIED_PHONE","account_satisfied":true,
 "authentication_requirement":"PHONE_AUTHENTICATION","authentication_satisfied":true,
 "email_verified":false,"phone_verified":true}
```

| Field | Type | Meaning |
|---|---|---|
| `account_requirement` | string | the current client policy combined with the requirement bound at authorize when `dalan_account` was sent (AUTH-75) |
| `account_satisfied` | boolean | the account meets it now |
| `authentication_requirement` | string | the client's method policy now (`ANY_SUPPORTED_METHOD` … `BOTH_EMAIL_AND_PHONE_AUTHENTICATION`) |
| `authentication_satisfied` | boolean | the login (its `acr`) covers it |
| `email_verified` | boolean | the account has an email proven by Dalan |
| `phone_verified` | boolean | the account has a phone proven by Dalan |

It never holds an address or a number, so it needs no scope.

## Refresh

`POST /oauth/token` `grant_type=refresh_token&refresh_token=…` with the client's secret (Basic or form). Each answer has a new
refresh token; the old one is spent. A spent one that comes again ends the family (every access and refresh token of that
login): 400 `invalid_grant`. A refresh checks again: the client is on and its site is the owner's, the consent still covers
the scopes, the account is not suspended, the account policy is met, the login's method policy still covers the client's.
A tick taken back on the consent, or the app's phone switch turned off, drops that claim. Any failure: 400 `invalid_grant`,
and the person logs in again.

## Revocation (RFC 7009)

`POST /oauth/revoke` `token=…` (`token_type_hint` is read by no one; both kinds are tried), with the client's secret.
A refresh token ends its family; an access token ends alone. Always 200, also for an unknown token or another client's
(nothing changes then). Wrong client authentication: 401 `invalid_client` (with `WWW-Authenticate: Basic` after Basic).

## What ends tokens at once

| Event | Effect |
|---|---|
| The user removes the site in "Login and security" | every code, access and refresh token of that user for that client |
| The owner turns the client off, or the site goes to a new owner | every token of that client |
| An admin suspends the account | every token of the account (lifting it brings none back) |
| The account is deleted | every token (database cascade) |
| A contact changes, goes or loses its proof | userinfo shows it at once; the next refresh checks the account policy again |

## Discovery

`/.well-known/openid-configuration` lists: `scopes_supported` (above), `grant_types_supported` (`authorization_code`,
`refresh_token`), `claims_supported` (every claim above), `acr_values_supported`, `amr_values_supported`,
`prompt_values_supported`, `claims_parameter_supported: false`, `revocation_endpoint`,
`revocation_endpoint_auth_methods_supported`, `end_session_endpoint` (`/oauth/logout`, AUTH-64).

## Signing keys (AUTH-65)

ID tokens are RS256 or ES256, per client (AUTH-73; clients made before it keep ES256). `/oauth/jwks` lists, for each algorithm, the key that signs now, a new key from the moment it is made (it signs only
`Identity:OAuthKeyPublishHours`, 24, later) and an old key for `Identity:OAuthKeyKeepDays` (7) after it stopped. A new key comes
every `Identity:OAuthKeyRotateDays` (90). Pick the key by the token's `kid`; fetch the JWKS again when a `kid` is unknown. `sub`
never changes with the key.

## Logout (AUTH-64)

Send the browser to `/oauth/logout?id_token_hint=<ID token>&post_logout_redirect_uri=<an address of your site>&state=<value>`
(`client_id` instead of the hint works too). Dalan asks the person "Log out of Dalan too?"; Dalan's session ends only on Yes.
Then the browser comes back to the address with the same `state`. An address that is not your site's, or a hint Dalan did not
give to you, is refused on Dalan's page. Your own session and tokens are yours to end (revoke the refresh token).
