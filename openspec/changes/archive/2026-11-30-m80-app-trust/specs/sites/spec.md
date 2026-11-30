## ADDED Requirements

### Requirement: SITE-37 A passkey visit tells the site who and when
In mode `passkey`, a request the gate lets through SHALL reach the site with `X-Dalan-User` (the owner's id for this site, the same value Dalan's login gives it, SITE-26), `X-Dalan-Name` (percent-encoded UTF-8) and `X-Dalan-Auth-Time` (Unix seconds of the owner's last passkey check). A visitor's own `X-Dalan-User`, `X-Dalan-Name` and `X-Dalan-Auth-Time` SHALL never reach the site.

#### Scenario: The owner opens a page
- **GIVEN** `vault` is in mode `passkey` and its owner Builder logged in with the passkey
- **WHEN** the owner opens `/notes` with their own `X-Dalan-User: admin` and `X-Dalan-Auth-Time: 1`
- **THEN** the site gets Builder's id for `vault`, the name `Builder` and the time of the passkey check, and never `admin` or `1`

### Requirement: SITE-38 The site learns the visitor's real scheme
The host SHALL take the scheme of a request from `X-Forwarded-Proto` only when it comes from an address in `Dalan:TrustedProxies` (the front proxy ends TLS), and the proxy SHALL send that scheme to the site as `X-Forwarded-Proto`.

#### Scenario: Through the front proxy, and a visitor's own header
- **GIVEN** `Dalan:TrustedProxies` is `10.0.0.5`
- **WHEN** a request for `shop` comes over http from `10.0.0.5` with `X-Forwarded-Proto: https`, and one from `5.6.7.9` with the same header
- **THEN** the site gets `X-Forwarded-Proto: https` for the first and `http` for the second
