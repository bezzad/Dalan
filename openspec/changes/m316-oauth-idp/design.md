# m316 design: Login with Dalan as a full OpenID Connect provider

The full audit, the honest compliance table and the decisions with their reasons are in
`docs/implementation/oauth-progress.md`. In short:

- **Two kinds of client.** Site clients (AUTH-40, client id = site name) stay. New "apps" (AUTH-56) are not tied to a
  Dalan site: random id, exact return addresses, confidential or public. Both live in `identity.oauth_clients` (`kind`). Third-party apps (Levelwise) live on their own
  hosts, so a site-only client cannot serve them.
- **Policies on the client row**, checked on the server at authorize, token and refresh; a request can only add. Old
  rows migrate to `ANY_DALAN_ACCOUNT` + `ANY_SUPPORTED_METHOD` (their effective behavior today).
- **Proof log per session.** A session keeps today one `method`. A new table keeps each proof of a session (method,
  time), so `amr`, `auth_time`, step-up and fresh proofs come from real events, never guessed. A step-up adds a proof to
  the same session and the same user; it never logs in another account.
- **One pending authorize transaction** in the page (the query it already posts) plus a server row for the step
  counter (loop guard), so a missing step returns to the same request.
- **Opaque access tokens stay**; refresh tokens are opaque, hashed, rotated, with a family id for replay detection.
- **Subject key apart from the signing key**, made once from the current key, so key rotation never changes `sub`.
- **Claim namespace** `https://dalanet.ir/policy` = issuer (`Admin:SiteUrl`) + `/policy`; `acr` values under
  `https://dalanet.ir/acr/`.
- **Phone** goes out only with the `phone` scope, the app's switch and the user's tick (AUTH-43 changes; rule 5 is about
  bots and stays).

New settings (rule 4): `Identity:OAuthFreshProofSeconds` (600), `Identity:OAuthStepTries` (3),
`Identity:OAuthRequestMinutes` (30, how long one authorize request keeps its start and step counter),
`Identity:OAuthRefreshDays` (30), `Identity:OAuthKeyKeepDays` (7), `Identity:OAuthKeyPublishHours` (24),
`Identity:OAuthCallsPerMinute` (60); for apps (AUTH-56) `Identity:OAuthAppsPerOwner` (20), `Identity:OAuthAppAddresses` (10),
`Identity:OAuthAppNameLength` (60), `Identity:OAuthAppDescriptionLength` (300), `Identity:OAuthAppLogoKb` (256).
