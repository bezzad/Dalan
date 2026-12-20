## ADDED Requirements

### Requirement: AUTH-73 RS256 ID tokens
Dalan SHALL sign ID tokens with RS256 or ES256, chosen per client (`id_token_alg`): RS256 for a new client (OIDC Core 15.1), ES256 kept for a client made before this rule. Discovery SHALL list both, RS256 first; the JWKS SHALL hold the published keys of both. RSA keys (2048 bit) SHALL rotate and be sealed like EC keys (AUTH-65). A generic OIDC library SHALL need only the issuer, client id and secret.

#### Scenario: A new client gets RS256
- **GIVEN** a client made after this rule
- **WHEN** Sara logs in and the app swaps the code
- **THEN** the ID token header has `"alg":"RS256"` and a `kid` of an RSA key in the JWKS, and a generic library checks it with the discovery alone

#### Scenario: An old client keeps ES256
- **GIVEN** a client made before this rule
- **WHEN** the migration runs and Sara logs in
- **THEN** its ID token is still ES256, until the owner picks RS256

#### Scenario: The owner picks the algorithm
- **WHEN** the owner saves `id_token_alg` `ES256`, then `RS256`
- **THEN** the next ID token uses it; any other value is 400 `invalid_id_token_alg` and nothing changes

#### Scenario: Both kinds in the JWKS and discovery
- **WHEN** a library reads the discovery and the JWKS
- **THEN** `id_token_signing_alg_values_supported` is `["RS256","ES256"]` and the JWKS has an `RSA` and an `EC` key, never a private part

### Requirement: AUTH-74 The callback URLs Dalan accepts are shown exactly
The dashboard SHALL show each client's issuer and discovery address as discovery gives them, and the callback URLs Dalan really accepts: an app's registered addresses (exact; loopback `http` on any port), or a site client's `https://<host>/<any path>` per host (never `/.dalan/`) and `http://localhost[:port]/<any path>`. An app's addresses SHALL be checked on save like authorize, and a refusal SHALL name the rule.

#### Scenario: A site client's accepted URLs
- **GIVEN** the site `shop` with the own domain `shop.example`
- **WHEN** the owner opens its Login with Dalan card
- **THEN** it shows `https://shop.dalans.ir/…`, `https://shop.example/…` and `http://localhost:<port>/…`, the issuer and `<issuer>/.well-known/openid-configuration`

#### Scenario: An app's accepted URLs
- **GIVEN** an app with `https://levelwise.example/auth/callback`
- **WHEN** the owner opens it
- **THEN** it shows that exact address and says that `…/auth/callback/` or another path is refused

#### Scenario: A wrong address names the rule
- **WHEN** the owner saves `https://levelwise.example/cb#x`
- **THEN** the answer is 400 `invalid_redirect_uri` with the rule, and nothing is saved

### Requirement: AUTH-75 The app asks for an account requirement
An authorize request MAY carry `dalan_account`, one of the five account policies (AUTH-57). Dalan SHALL combine it with the client's policy into the weakest policy that meets both, never weaker. An unmet policy SHALL give the missing step (AUTH-60) or a standard error back to the app, never a code. The combined policy SHALL stay with the code and refresh token and be the policy claim's `account_requirement` (AUTH-70).

#### Scenario: The app asks for a verified email
- **GIVEN** an app with `VERIFIED_PHONE` and Sara with a verified phone and no email
- **WHEN** the app sends `dalan_account=VERIFIED_EMAIL` with `prompt=none`
- **THEN** it gets `error=interaction_required` and no code
- **AND** without `prompt=none` Sara is asked to add her email, and after it the ID token's policy claim has `"account_requirement":"VERIFIED_EMAIL_AND_PHONE"`

#### Scenario: A request cannot weaken
- **GIVEN** an app with `VERIFIED_EMAIL_AND_PHONE`
- **WHEN** the app sends `dalan_account=ANY_DALAN_ACCOUNT`
- **THEN** the policy stays `VERIFIED_EMAIL_AND_PHONE`

#### Scenario: An unknown value
- **WHEN** the app sends `dalan_account=verified_email`
- **THEN** it gets `error=invalid_request` with an `error_description` that lists the five values

### Requirement: AUTH-76 Recent sign-ins of a client
Dalan SHALL keep per client its last `Identity:OAuthSignInLog` (start 50) authorize and token results: time, step, result, callback URL, scopes and requirements asked. Never a code, token, secret, verifier, nonce, state or contact. Only the owner SHALL read them. Test login SHALL run a real login of the owner and show the decoded ID token claims, never the raw token.

#### Scenario: A failed login is visible
- **GIVEN** an app whose token call sent a wrong secret
- **WHEN** the owner opens its recent sign-ins
- **THEN** the newest row says `token`, `invalid_client`, the time and the callback URL, and no secret or code is in the answer

#### Scenario: Test login
- **WHEN** the owner presses Test login and allows
- **THEN** the dashboard shows the claims of the ID token (sub, the policy claim, email when given) and no token

### Requirement: AUTH-77 Clear errors for a wrong setup
An error Dalan cannot send back to the app SHALL be a page that says what to change: an unregistered callback URL (the URL sent and the rule or the registered list), an unknown or disabled client, and a request without PKCE S256. The token step's `error_description` SHALL name the failed part (client authentication, secret, verifier, `redirect_uri`). No error SHALL hold a secret, code or token.

#### Scenario: Unregistered callback URL
- **WHEN** an app sends `redirect_uri=https://levelwise.example/auth/callback/`
- **THEN** Dalan's page shows the sent URL, the registered ones and that the match is exact (the end slash counts)

#### Scenario: A wrong secret
- **WHEN** the token call has the right client id and a wrong secret
- **THEN** the answer is 401 `invalid_client` and `error_description` names the possible causes (unknown client id, wrong secret, login off) and where to get a new secret, the same text as for an unknown client (AUTH-71)
