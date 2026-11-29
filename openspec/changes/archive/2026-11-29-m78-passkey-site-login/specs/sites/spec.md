## ADDED Requirements

### Requirement: SITE-29 Only the owner, with a passkey
A site's login mode SHALL be `off`, `dalan` (SITE-26) or `passkey`, set by `PUT /api/sites/{id}/login` with `{"mode":"passkey","fresh":["/admin"]}` (`{"on":true}` stays `dalan`). In mode `passkey` the proxy SHALL pass a request only with a passkey session of the site's owner (SITE-32). Without one, a `GET` or `HEAD` that is not a WebSocket upgrade SHALL be sent (302) to `/.dalan/passkey?r=<path and query>`; any other request and every WebSocket upgrade SHALL get 401 `passkey_required`.

#### Scenario: A stranger opens the site
- **GIVEN** `vault` is in mode `passkey`
- **WHEN** a visitor with no session opens `/notes?id=1`
- **THEN** they are sent to `/.dalan/passkey?r=%2Fnotes%3Fid%3D1` and the agent gets nothing

#### Scenario: A call or an upgrade with no session
- **WHEN** a visitor with no session posts to `/api`, or asks a WebSocket upgrade of `/live`
- **THEN** both get 401 `passkey_required`

### Requirement: SITE-30 Passkeys of the owner
The relying party id SHALL be the host of `Sites:Domain`, so one passkey opens all the owner's sites in mode `passkey`. Registration and login SHALL require user verification; registration SHALL ask for a discoverable credential and no attestation. The origin in the client data SHALL be exactly the site's address. A passkey SHALL count only for its owner's sites. An owner MAY have many passkeys; the user handle SHALL be random and stay the owner's.

#### Scenario: Login with the passkey
- **GIVEN** the owner of `vault` registered a passkey
- **WHEN** the visitor asks `/.dalan/passkey/login/options`, signs the challenge with that passkey and posts it to `/.dalan/passkey/login`
- **THEN** the answer sets the session cookie, and the next request reaches the site

#### Scenario: Wrong origin, another owner, no user verification
- **WHEN** the signed client data names `https://evil.<Sites:Domain>`, or the passkey is another owner's, or the authenticator did not verify the user
- **THEN** the login fails with 400 `passkey_failed` and no cookie is set

### Requirement: SITE-31 Registration only with a one-time link
A passkey SHALL be added only with a link from `POST /api/sites/passkeys/links` (builder; body `{"site":"vault"}`, else the owner's first site): `<site address>/.dalan/passkey/register#<token>`. The token SHALL be random, kept only as its SHA-256 hash, live `Sites:PasskeyLinkMinutes` (start 15) and work once. Another user's site gets 404 `site_not_found`, a caller with no site 409 `no_site`. A finished registration also starts a session.

#### Scenario: The link works once
- **GIVEN** a link of the owner of `vault`
- **WHEN** a passkey is registered with it, and then the same link is used again
- **THEN** the first registration is saved; the second gets 400 `link_used_or_expired`

#### Scenario: An old link, or another owner's site
- **WHEN** the link is older than `Sites:PasskeyLinkMinutes`, or it is opened on a site of another owner
- **THEN** the registration fails with 400 `link_used_or_expired` and no passkey is saved

### Requirement: SITE-32 The passkey session
A login SHALL set the cookie `__Host-dalan_passkey`: host-only, `HttpOnly`, `Secure`, `SameSite=Lax`, `Path=/`, alive `Sites:PasskeyLoginHours` (start 12), protected by ASP.NET Core Data Protection, with the site, the passkey and the time of the check. It SHALL count only on its site and only while its passkey exists.

#### Scenario: The cookie of another site
- **WHEN** the session cookie of `vault` is sent to `diary`, a site of the same owner
- **THEN** `diary` treats the visitor as having no session

#### Scenario: The cookie
- **WHEN** a login succeeds
- **THEN** the `Set-Cookie` of `__Host-dalan_passkey` has `HttpOnly`, `Secure`, `SameSite=Lax`, `Path=/` and no `Domain`

### Requirement: SITE-33 Revoke every passkey
`GET /api/sites/passkeys` SHALL list the caller's passkeys (id, name, created, last used). `DELETE /api/sites/passkeys/{id}` SHALL remove one and `DELETE /api/sites/passkeys` all of them and every unused link. Every session made with a removed passkey SHALL end at once.

#### Scenario: Revoke all
- **GIVEN** the owner has two passkeys and a live session on `vault`
- **WHEN** the owner calls `DELETE /api/sites/passkeys`
- **THEN** the list is empty, the next request with the old cookie is sent to `/.dalan/passkey`, and an unused link fails

### Requirement: SITE-34 Passkey calls are limited and logged
The `POST` calls under `/.dalan/passkey` SHALL be at most `Sites:PasskeyCallsPerMinute` (start 20) per visitor address per minute; more get 429 `too_many_attempts`. Each login and registration, done or failed, SHALL be in the audit log on the site's owner with the site and the visitor's address (`site.passkey.login`, `site.passkey.login_failed`, `site.passkey.register`, `site.passkey.register_failed`). A login SHALL be in the access log (ADM-01) as the owner.

#### Scenario: Too many tries
- **GIVEN** `Sites:PasskeyCallsPerMinute` is 3
- **WHEN** one address posts 4 logins to `vault` in a minute
- **THEN** the fourth gets 429 `too_many_attempts`, and the three failed tries are in the audit log

### Requirement: SITE-35 No call from another origin
On a site in mode `passkey`, a request other than `GET`, `HEAD` or `OPTIONS`, and every WebSocket upgrade, whose `Origin` header is not the site's own address SHALL get 403 `cross_origin`, also with a session. All sites share the sites domain, so `SameSite` alone does not stop a sibling site.

#### Scenario: A call from another site
- **GIVEN** the owner has a passkey session on `vault`
- **WHEN** a page of `evil.<Sites:Domain>` posts to `vault` with the owner's cookie
- **THEN** the answer is 403 `cross_origin` and the agent gets nothing

### Requirement: SITE-36 Fresh passkey check for sensitive paths
A site in mode `passkey` MAY have fresh paths. For a path equal to one or under it, a session whose check is older than `Sites:PasskeyFreshMinutes` (start 5) SHALL count as no session: 302 to `/.dalan/passkey?r=<path>&fresh=1` for a page load, else 401 `fresh_passkey_required`.

#### Scenario: A sensitive path
- **GIVEN** `vault` has the fresh path `/admin` and the owner logged in 6 minutes ago
- **WHEN** the owner opens `/notes` and then `/admin/users`
- **THEN** `/notes` reaches the site; `/admin/users` goes to `/.dalan/passkey?r=%2Fadmin%2Fusers&fresh=1`
