## ADDED Requirements

### Requirement: AUTH-55 An own domain is a return address too
An active own domain of a site (SITE-48) SHALL be an allowed return address of the site's login, as `https://<host>/...` with the same checks as the site's own host (AUTH-40), also for the proxy's `/.dalan/callback` (SITE-52). A waiting or removed host SHALL not be.

#### Scenario: Active own domain
- **GIVEN** `www.example.ir` is active for `shop`, which has Login with Dalan on
- **WHEN** a login of client `shop` asks to return to `https://www.example.ir/cb`
- **THEN** it is allowed

#### Scenario: Waiting own domain
- **GIVEN** `www.example.ir` is added to `shop` but not active
- **WHEN** a login of client `shop` asks to return to `https://www.example.ir/cb`
- **THEN** it is refused with `invalid_redirect_uri`

## MODIFIED Requirements

### Requirement: AUTH-40 A site's login client
The owner of a site (SITE-16) SHALL turn on "Login with Dalan" for it and get a client id (the site name) and a secret, shown once and kept only as a hash; a new secret SHALL replace the old one. Allowed return addresses SHALL be on the site's own host, `https://<name>.<Sites:Domain>/...`, on an active own domain of the site (AUTH-55), or `http://localhost:<port>/...` for tests. Turning it off, or deleting the site, SHALL end it. Each change SHALL be in the audit log.

#### Scenario: Turn on
- **WHEN** the owner of `shop` turns on Login with Dalan
- **THEN** the answer has client id `shop` and a secret, once; the list shows it on, with no secret

#### Scenario: A foreign return address
- **WHEN** a login asks to return to `https://other.dalans.ir/cb` with client `shop`
- **THEN** it is refused on Dalan's page and nothing goes to that address
