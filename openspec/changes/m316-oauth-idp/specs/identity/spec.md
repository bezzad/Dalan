## ADDED Requirements

### Requirement: AUTH-56 Apps that are not Dalan sites
A builder SHALL register apps that are not Dalan sites: a random client id (`dln_` + 22 base64url characters), a list of return addresses matched as exact strings (`https`, or loopback `http` on any port, RFC 8252), type `confidential` (hashed secret) or `public` (no secret, `token_endpoint_auth_method=none`). PKCE S256 SHALL be required for both. Site clients (AUTH-40) SHALL work as before.


#### Scenario: Exact return addresses
- **GIVEN** the app `dln_A` with the return address `https://levelwise.example/auth/callback`
- **WHEN** a login asks for `https://levelwise.example/auth/callback?x=1` or `https://levelwise.example/auth/`
- **THEN** it is refused on Dalan's page and nothing goes to that address

#### Scenario: A public app swaps its code without a secret
- **GIVEN** a code for the public app `dln_A`
- **WHEN** the app posts it with `client_id=dln_A`, the right `code_verifier` and no secret
- **THEN** it gets the tokens; with a wrong verifier the answer is 400 `invalid_grant`

#### Scenario: A loopback port
- **GIVEN** an app with the return address `http://127.0.0.1/callback`
- **WHEN** a login asks for `http://127.0.0.1:53121/callback`
- **THEN** it is allowed; `http://example.com/callback` is not

#### Scenario: Register an app
- **GIVEN** an approved builder (or an admin)
- **WHEN** they post a name, an optional description, the type, return and logout addresses and scopes to `/api/oauth/apps`
- **THEN** the app is made with `openid` always allowed, a confidential app's secret is shown once, and the audit log has it
- **AND** a person who is not a builder gets 403 `not_builder`, and another person's app is 404 for every door

#### Scenario: Name, logo and fixed type
- **WHEN** the owner changes the name, description, addresses or scopes, or puts a PNG, JPEG or WebP logo
- **THEN** the consent page shows the name, description, logo (served by Dalan at `/oauth/apps/{id}/logo`) and the host it returns to
- **AND** an SVG or a file too big is refused, and a change of type is 400 `client_type_fixed`

#### Scenario: Limits are settings
- **WHEN** an owner passes `Identity:OAuthAppsPerOwner` (20), `Identity:OAuthAppAddresses` (10 of each kind), `Identity:OAuthAppNameLength` (60), `Identity:OAuthAppDescriptionLength` (300) or `Identity:OAuthAppLogoKb` (256)
- **THEN** nothing is saved and the answer names the limit

#### Scenario: Logout addresses are exact
- **WHEN** an app sends a person to `/oauth/logout` with an address that is not one of its registered logout addresses
- **THEN** Dalan shows its own page and goes nowhere

#### Scenario: A public app never sends a secret
- **WHEN** a public app sends a secret to `/oauth/token`
- **THEN** it is refused; a confidential app gets a new secret on request, a public one 400 `public_client`

#### Scenario: A wrong address is never saved
- **WHEN** the owner registers `http://levelwise.example/cb` as a return or logout address
- **THEN** the answer is 400 `invalid_redirect_uri` or `invalid_post_logout_redirect_uri` and nothing is saved

#### Scenario: Only the allowed scopes
- **GIVEN** an app that allows `openid profile`
- **WHEN** a login asks for `openid email profile offline_access`
- **THEN** the consent and the tokens carry only `openid profile`, and there is no refresh token

#### Scenario: Deleting an app
- **WHEN** the owner deletes the app
- **THEN** its access and refresh tokens, codes and consents end at once, and a new login is `invalid_client` on Dalan's page

### Requirement: AUTH-57 Account policy per app
Every client SHALL have one account policy, kept on the server: `ANY_DALAN_ACCOUNT`, `VERIFIED_EMAIL`, `VERIFIED_PHONE`, `VERIFIED_EMAIL_OR_PHONE` or `VERIFIED_EMAIL_AND_PHONE`. Verified means proven by Dalan (AUTH-48); a contact only in `unverified_email` or `unverified_phone` counts as not verified. The server SHALL check it at authorize, token and refresh. No request parameter SHALL weaken it. Clients made before this rule SHALL get `ANY_DALAN_ACCOUNT`.

#### Scenario: Truth table
- **GIVEN** an email state and a phone state, each none, unverified or verified (nine pairs)
- **WHEN** the user logs in on apps with each policy
- **THEN** `ANY_DALAN_ACCOUNT` is met for all nine pairs
- **AND** `VERIFIED_EMAIL` only when the email is verified (3 pairs), `VERIFIED_PHONE` only when the phone is verified (3 pairs)
- **AND** `VERIFIED_EMAIL_OR_PHONE` when either is verified (5 pairs), `VERIFIED_EMAIL_AND_PHONE` only when both are (1 pair)
- **AND** an unverified contact never meets any policy but `ANY_DALAN_ACCOUNT`

#### Scenario: A request cannot weaken it
- **GIVEN** an app with `VERIFIED_PHONE` and a user with no verified phone
- **WHEN** the authorize request carries `acr_values`, `claims` or `scope` that ask for less
- **THEN** no code is made

#### Scenario: Old clients keep working
- **GIVEN** a site client made before this rule
- **WHEN** the migration runs
- **THEN** its account policy is `ANY_DALAN_ACCOUNT` and its method policy `ANY_SUPPORTED_METHOD`, and its users log in as before

### Requirement: AUTH-58 Authentication method policy per app
Every client SHALL have one method policy, apart from the account policy: `ANY_SUPPORTED_METHOD`, `EMAIL_AUTHENTICATION` (email code or link), `PHONE_AUTHENTICATION` (SMS code), `EMAIL_OR_PHONE_AUTHENTICATION` or `BOTH_EMAIL_AND_PHONE_AUTHENTICATION`. Only a proof Dalan made in this session, to the account's verified contact, within the app's `max_auth_age` (start `Identity:OAuthFreshProofSeconds`, 600) SHALL count.

#### Scenario: A password login and PHONE_AUTHENTICATION
- **GIVEN** an app with `PHONE_AUTHENTICATION` and Sara logged in on Dalan with her password
- **WHEN** the app sends her to authorize
- **THEN** Dalan asks for an SMS code to her verified phone (AUTH-60) and makes a code only after it

#### Scenario: Other logins are not email or phone proofs
- **GIVEN** an app with `EMAIL_AUTHENTICATION`
- **WHEN** Sara logged in with GitHub, Google, a password or a trusted device
- **THEN** Dalan still asks for an email code

#### Scenario: An old proof
- **GIVEN** an app with `EMAIL_AUTHENTICATION`, `max_auth_age` 600, and Sara's email proof 20 minutes ago
- **WHEN** the app sends her to authorize
- **THEN** Dalan asks for a new email code

### Requirement: AUTH-67 Impossible policy settings are refused
The dashboard and server SHALL reject unknown rules and methods unavailable on this server with a reason. Other pairs add up. Authorize SHALL return `temporarily_unavailable` for a saved rule that became impossible. The owner's client list SHALL report available methods, default proof age, scopes and active return hosts. A dashboard save SHALL apply the account rule, method rule, proof age and phone switch together or change nothing.

#### Scenario: A provider stops before Save
- **WHEN** the owner saves a new account rule and SMS authentication after the SMS provider was disabled
- **THEN** the server refuses the entire change and keeps the previous rules

#### Scenario: A method the server has turned off
- **GIVEN** a server with no SMS sender
- **WHEN** a builder saves `PHONE_AUTHENTICATION`
- **THEN** the save is refused with a reason, and nothing changes

#### Scenario: An unknown value
- **WHEN** a builder sends the account policy `VERIFIED_ANYTHING`
- **THEN** the answer is 400 and nothing changes

#### Scenario: The dashboard knows the methods
- **GIVEN** a server with no SMS sender and email login on
- **WHEN** the owner reads the client list
- **THEN** it has `methods.sms` false, `methods.email` true and the server's `fresh_proof_seconds`

### Requirement: AUTH-59 prompt, max_age and acr_values
Authorize SHALL take `prompt` (`none`, `login`, `consent`; `select_account` gives `account_selection_required` with `none`, else the normal login), `max_age` and `acr_values`. `prompt=login`, or a `max_age` older than the last proof, SHALL ask for a new login. `acr_values` MAY ask for a stronger method policy, never a weaker one. Discovery SHALL list `acr_values_supported` and `claims_parameter_supported` false.

#### Scenario: prompt=login
- **GIVEN** Sara is logged in on Dalan
- **WHEN** an app sends her with `prompt=login`
- **THEN** Dalan asks her to log in again and `auth_time` is the new login

#### Scenario: A weaker acr_values
- **GIVEN** an app with `PHONE_AUTHENTICATION`
- **WHEN** it sends `acr_values=https://dalanet.ir/acr/any-supported-method`
- **THEN** Dalan still asks for the SMS proof

### Requirement: AUTH-68 auth_time, acr and amr
The ID token SHALL always have `auth_time` (the newest proof this login used), `acr` (the met method policy, `https://dalanet.ir/acr/` + the policy in lower case with dashes) and `amr`, only with methods proven in this session: RFC 8176 `pwd`, `sms`, `otp`, `mfa`, and Dalan's own `email`, `github`, `google`, `totp`, listed in discovery and the docs. Nothing SHALL be guessed.

#### Scenario: An SMS login with a second factor
- **WHEN** Sara logs in with an SMS code and then her TOTP code
- **THEN** `amr` is `["sms","otp","totp","mfa"]`

#### Scenario: A trusted device skips the second factor
- **WHEN** Sara logs in with her password on a trusted device
- **THEN** `amr` is `["pwd"]`, with no `mfa`

### Requirement: AUTH-60 Finishing what the app needs inside the login
When a policy is not met, Dalan's authorize page SHALL ask only for the missing step, show the app's name, host and reason, then go on with the same authorize request by itself. A step-up proof SHALL go to the account's own verified contact and never log in another account. A contact proven there that belongs to another account SHALL be refused, never merged (merge stays AUTH-31 to AUTH-34).

#### Scenario: A — no email
- **GIVEN** an app with `VERIFIED_EMAIL` and Sara with only a verified phone
- **WHEN** she enters an email and its code on Dalan's page
- **THEN** the app gets a code at once

#### Scenario: B — an unverified contact
- **GIVEN** an app with `VERIFIED_PHONE` and Sara with an unverified phone
- **WHEN** she starts the login
- **THEN** Dalan offers the code to that phone or a change of it, and goes on after the proof

#### Scenario: C — only the missing part
- **GIVEN** an app with `VERIFIED_EMAIL_AND_PHONE` and Sara with a verified email and no phone
- **WHEN** she starts the login
- **THEN** Dalan asks only for her phone and its SMS code

#### Scenario: D — step-up
- **GIVEN** an app with `PHONE_AUTHENTICATION` and Sara logged in with her email
- **WHEN** she starts the login
- **THEN** Dalan sends the SMS code to her own verified phone and the same session gets the proof

#### Scenario: The contact is another account's
- **WHEN** Sara proves an email that another Dalan account holds
- **THEN** Dalan says it is in use, merges nothing, and keeps the login waiting

### Requirement: AUTH-69 Cancel, prompt=none and the loop guard
Cancel on a missing step SHALL return to the app with `error=access_denied` and the same `state`, saving nothing for the app. With `prompt=none` no screen SHALL show; the app gets `login_required`, `interaction_required` or `consent_required`. One authorize request SHALL allow at most `Identity:OAuthStepTries` (start 3) failed rounds of a step, then return `access_denied`.

#### Scenario: E — cancel
- **WHEN** Sara presses Cancel on the missing step
- **THEN** she is back on the app with `error=access_denied` and the same `state`

#### Scenario: F — prompt=none
- **GIVEN** a policy Sara does not meet
- **WHEN** the app sends `prompt=none`
- **THEN** no Dalan screen shows and the app gets `error=interaction_required`

#### Scenario: Loop guard
- **WHEN** a step fails `Identity:OAuthStepTries` times in one request
- **THEN** the app gets `error=access_denied`

### Requirement: AUTH-61 Claims
The ID token SHALL have `iss` (`Admin:SiteUrl`), `sub` (AUTH-43), `aud`, `exp`, `iat`, `nonce` when sent, AUTH-68's claims, and `azp` with more than one audience. `email`, `email_verified` come with `email`; `phone_number`, `phone_number_verified` with `phone` (AUTH-43); `name`, `preferred_username` with `profile`, each only after consent. The access token SHALL stay opaque. userinfo SHALL answer from the account as it is now.

#### Scenario: Phone only with its scope and tick
- **GIVEN** an app that asks for `openid phone`
- **WHEN** Sara leaves the phone unticked
- **THEN** neither the ID token nor userinfo has `phone_number`

#### Scenario: The access token is opaque
- **WHEN** an app gets an access token
- **THEN** it is not a JWT and works only at userinfo

### Requirement: AUTH-70 The policy evidence claim
Every ID token and userinfo answer SHALL have the claim named Dalan's issuer plus `/policy` (`https://dalanet.ir/policy`): an object with `account_requirement`, `account_satisfied`, `authentication_requirement`, `authentication_satisfied`, `email_verified` and `phone_verified`, about the account, never its address or number.

#### Scenario: The policy claim
- **GIVEN** an app with `VERIFIED_PHONE` and `PHONE_AUTHENTICATION`
- **WHEN** Sara logs in with a fresh SMS code
- **THEN** the claim is `{"account_requirement":"VERIFIED_PHONE","account_satisfied":true,"authentication_requirement":"PHONE_AUTHENTICATION","authentication_satisfied":true,"email_verified":false,"phone_verified":true}`
- **AND** the token has no phone number

### Requirement: AUTH-62 Refresh tokens
With `offline_access` and consent, the token step SHALL also give an opaque, hashed refresh token; its family (the tokens of one code) lives `Identity:OAuthRefreshDays` (30) from the login. Each use SHALL rotate it; a replay or a reused code SHALL end the family (RFC 9700). A refresh SHALL check the client, consent, account and policies again (else `invalid_grant`), never widen scopes, keep `auth_time`, `acr`, `amr`, and carry no `nonce`.

#### Scenario: Replay
- **GIVEN** a refresh token R1 that was swapped for R2
- **WHEN** R1 comes again
- **THEN** the answer is 400 `invalid_grant`, and R2 and its access tokens no longer work

#### Scenario: The phone was removed
- **GIVEN** an app with `VERIFIED_PHONE` and Sara's refresh token
- **WHEN** she removes her phone and the app refreshes
- **THEN** the answer is 400 `invalid_grant`

#### Scenario: Refresh is not a fresh login
- **WHEN** the app refreshes an hour after the login
- **THEN** the new ID token's `auth_time` is still the login's time

#### Scenario: A wider scope
- **WHEN** the app refreshes with a scope its login did not have
- **THEN** the answer is 400 `invalid_scope` and the refresh token stays unused

#### Scenario: A narrower scope
- **WHEN** the app refreshes with `scope=profile`
- **THEN** the access token has only `profile` and there is no ID token

#### Scenario: A tick taken back
- **GIVEN** Sara allowed her phone, then takes the tick back (or the app's phone switch is turned off)
- **WHEN** the app refreshes
- **THEN** the new tokens have no phone number

### Requirement: AUTH-63 Revocation and account changes
`POST /oauth/revoke` (RFC 7009) SHALL end an access token, or a refresh token with its family, of the calling client; an unknown token, or another client's, SHALL still be 200 and change nothing; wrong client authentication SHALL be 401 `invalid_client`. Removing a consent, turning a client off, suspending or deleting the account SHALL end every token of that pair at once. A changed or removed contact SHALL show in userinfo at once.

#### Scenario: Revoke a refresh token
- **WHEN** the app revokes its refresh token
- **THEN** the token step refuses it with `invalid_grant`, and its access tokens fail at userinfo

#### Scenario: Consent removed
- **WHEN** Sara removes `shop` from Sites you allowed
- **THEN** every token `shop` holds for her stops working at once

#### Scenario: Another client's token
- **WHEN** `blog` revokes a refresh token of `shop`
- **THEN** the answer is 200 and the token still works for `shop`

#### Scenario: Suspension
- **GIVEN** Sara's account is suspended, then the suspension is lifted
- **THEN** none of her earlier tokens works again

### Requirement: AUTH-64 Logout
Discovery SHALL list `end_session_endpoint` `/oauth/logout` (RP-Initiated Logout 1.0) with `id_token_hint`, `client_id`, `post_logout_redirect_uri` (a return address of the app, AUTH-40, AUTH-55, AUTH-56) and `state`. For this browser's user it SHALL ask "Log out of Dalan too?", end the session only on Yes, then return with `state`. A hint of another person SHALL end nothing; a foreign address or a bad hint SHALL never be followed.

#### Scenario: Logout with a registered address
- **WHEN** the app sends Sara to `/oauth/logout` with her ID token and its registered address
- **THEN** after Yes her Dalan session ends and she is back on the app with the same `state`

#### Scenario: An address not registered
- **WHEN** the address is not one of the app's
- **THEN** Dalan shows its own page and goes nowhere

### Requirement: AUTH-65 Signing keys
A new ID token key (RFC 7638 `kid`) SHALL come every `Identity:OAuthKeyRotateDays` (90; 0 never) and sign only `Identity:OAuthKeyPublishHours` (24) after it is in the JWKS. An old key SHALL stay there `Identity:OAuthKeyKeepDays` (7), then its private part is deleted. The `sub` key and session tokens SHALL keep the root key `Identity:OAuthSigningKey`; rotated keys are sealed with a key derived from it. No private key SHALL be in a log or an answer.

#### Scenario: Rotation keeps sub
- **GIVEN** Sara's `sub` on `shop`
- **WHEN** the signing key is rotated
- **THEN** her `sub` on `shop` is the same, and a token of the old key still checks until the old key leaves the JWKS

#### Scenario: Published before it signs
- **WHEN** a new key is made
- **THEN** it is in the JWKS at once, and ID tokens use it only 24 hours later

### Requirement: AUTH-66 Protocol hardening
Token and revoke SHALL answer wrong or missing client authentication with 401 `invalid_client` (RFC 6749 5.2). Every authorization response that goes back to the app, a code or an error, SHALL carry `iss` (RFC 9207), and discovery `authorization_response_iss_parameter_supported` true. A code SHALL stay one use, short (`Identity:OAuthCodeSeconds`), bound to client, return address and PKCE challenge. The consent post SHALL keep its Origin check (CSRF); a login SHALL start a new session.

#### Scenario: Wrong client secret
- **WHEN** an app sends a wrong secret to `/oauth/token`
- **THEN** the answer is 401 `invalid_client`

#### Scenario: iss in the response
- **WHEN** Dalan returns a code to an app
- **THEN** the address has `iss` equal to the discovery `issuer`

### Requirement: AUTH-71 Limits, enumeration and logs of the provider
Authorize, token, userinfo, revoke and logout SHALL have a per-address limit (`Identity:OAuthCallsPerMinute`, start 60), token also per client (`Identity:OAuthTokenCallsPerClient`, start 600); over it is 429 with `Retry-After`. No answer SHALL tell whether an email or phone has an account. No secret, code, token, verifier or one-time code SHALL be written to a log. Every call SHALL be in the access log (ADM-01), every client change in the audit log (ADM-09).

#### Scenario: Over the limit
- **WHEN** one address calls `/oauth/token` more than the limit in a minute
- **THEN** the answer is 429 with `Retry-After`

#### Scenario: No secret in the log
- **WHEN** a full login, refresh and revoke run
- **THEN** the server log holds none of the code, the tokens, the secret or the verifier

### Requirement: AUTH-72 Browser apps read the token answer
A public app (AUTH-56) SHALL be able to run in a browser on its own origin: the answers of `/oauth/token` and `/oauth/revoke` SHALL carry `Access-Control-Allow-Origin` with the request's `Origin` only when that origin is the origin of one of the app's return addresses (a loopback `http` address on any port), with `Vary: Origin`, and never `Access-Control-Allow-Credentials`. The discovery document and the JWKS SHALL allow every origin. A confidential client and a site client SHALL never get this header, so their secret stays on their server.

#### Scenario: A single-page app swaps its code
- **GIVEN** the public app `dln_A` with the return address `https://spa.example/callback`
- **WHEN** a page on `https://spa.example` posts its code to `/oauth/token`
- **THEN** the answer has `Access-Control-Allow-Origin: https://spa.example`; from `https://evil.example` it has none

#### Scenario: A confidential client from a browser
- **WHEN** a page posts to `/oauth/token` for a confidential app or a site client
- **THEN** the answer has no `Access-Control-Allow-Origin`

## MODIFIED Requirements

### Requirement: AUTH-42 Token, user info and discovery
`POST /oauth/token` (`authorization_code` or `refresh_token`; a confidential client's secret by Basic auth or form, a public client's `client_id`; `code_verifier`) SHALL give an ID token (signed JWT, ES256, `iss` Dalan's address, `aud` the client, `sub`, `nonce`, the claims of AUTH-61), an opaque access token for `GET /oauth/userinfo` (`Identity:OAuthTokenMinutes`, start 10), and with `offline_access` a refresh token (AUTH-62). `/.well-known/openid-configuration` and its JWKS SHALL describe exactly what works. A wrong verifier, used code or wrong refresh token: 400 `invalid_grant`; wrong client authentication: 401 `invalid_client` (AUTH-66).

#### Scenario: Code for tokens
- **GIVEN** a code from AUTH-41
- **WHEN** the site sends it with its secret and verifier
- **THEN** the answer has an ID token whose signature checks with the JWKS key and whose `aud` is `shop`

#### Scenario: Code used twice
- **WHEN** the same code is sent again
- **THEN** the answer is 400 `invalid_grant`

### Requirement: AUTH-43 What a site may know
A site or app SHALL get the phone number only with the `phone` scope, when the app turned it on and the user ticked it (AUTH-61); never otherwise. Its `sub` SHALL be a stable id made for that client, so two clients cannot match their users. `name` and `preferred_username` come with `profile`; `email` and `email_verified` only with `email` and when the user ticked it on the consent screen. "Login and security" SHALL list the sites the user allowed; removing one SHALL make the next login ask again. Every authorize and token call SHALL be in the access log.

#### Scenario: Two sites
- **WHEN** Sara logs in on `shop` and on `blog`
- **THEN** the two `sub` values differ, and neither site gets her phone

#### Scenario: Email not ticked
- **GIVEN** `shop` asks for `email` and Sara leaves it unticked
- **WHEN** the site reads the ID token and userinfo
- **THEN** there is no `email`
