## ADDED Requirements

### Requirement: SITE-45 Own domains of a site
The Sites service SHALL keep the own domains (custom hosts) of sites in `sites.domains`: the site, the host in lower case, a verify token, and when it was made, verified, last checked and stopped. A host SHALL belong to at most one site. A site SHALL have at most `Sites:CustomDomainsPerSite` hosts. Only the site's owner adds and removes them. With `Sites:CustomDomainsEnabled` off, no host is added, checked, routed or given a certificate.

#### Scenario: One host, one site
- **GIVEN** `shop.example.ir` is a host of site `alpha`
- **WHEN** the owner of site `beta` adds `shop.example.ir`
- **THEN** the call fails with 409 `domain_taken`

#### Scenario: Limit per site
- **GIVEN** `Sites:CustomDomainsPerSite` is 3 and the site has 3 hosts
- **WHEN** the owner adds a fourth
- **THEN** the call fails with `domain_limit`

#### Scenario: Turned off
- **GIVEN** `Sites:CustomDomainsEnabled` is false
- **WHEN** the owner adds a host
- **THEN** the call fails with 503 `domains_off`, and a verified host gets no answer from the site

### Requirement: SITE-46 A good host, never Dalan's own
A host SHALL be a public DNS name: Unicode names become punycode, at least two labels of `a-z`, `0-9` and `-` (1 to 63 each, not starting or ending with `-`), at most 253 characters, the last label not only digits. IP addresses, `localhost` and names under it SHALL be refused with `bad_domain`. The hosts of `Admin:SiteUrl`, `Admin:BotApiUrl` and `Sites:TunnelUrl`, `Sites:Domain`, `Sites:DemoHost`, the file view host, and every name under any of them SHALL be refused with `dalan_domain`.

#### Scenario: Good hosts
- **WHEN** the owner adds `WWW.Example.IR.` or `فروشگاه.ir`
- **THEN** `www.example.ir` and `xn--mgbai9azgqp6j.ir` are kept

#### Scenario: Bad and Dalan hosts
- **WHEN** the owner adds `1.2.3.4`, `localhost`, `example`, `-a.ir`, `dalanet.ir`, `x.dalans.ir` or `api.dalanet.ir`
- **THEN** each fails with `bad_domain` or `dalan_domain`, and nothing is kept

### Requirement: SITE-47 Add and check an own domain
Adding a host SHALL answer the records to add: for a subdomain a CNAME from the host to `<name>.<Sites:Domain>`, for a main domain (the host has its own SOA in DNS; with no answer, two labels) an A record to `Sites:PublicIPv4`, and in both cases a TXT record `_dalan.<host>` with the token. A main domain SHALL be refused with `apex_not_supported` while `Sites:PublicIPv4` is empty. "Check" SHALL ask DNS and answer each part on its own: `txt` (the token is there), `points` (a CNAME to the site's own `<name>.<Sites:Domain>`, or only A records equal to `Sites:PublicIPv4` and no CNAME to another site), and `certificate` (a TLS handshake to `Sites:CertificateProbe` with the host gives a valid certificate; not checked, so true, when the setting is empty). Only `txt` and `points` together SHALL make the host active (`verified_at`). A failed part SHALL say why: `txt_missing`, `txt_wrong`, `points_missing`, `points_other_site`, `points_elsewhere` or `dns_error`. Checks SHALL be limited to `Sites:CustomDomainChecksPerMinute` per user (429 `too_many_checks`). Add, the first verify and remove SHALL be in the audit log.

#### Scenario: Records of a subdomain
- **WHEN** the owner of `shop` adds `www.example.ir`
- **THEN** the answer is state `waiting`, CNAME `www.example.ir` to `shop.<sites domain>` and TXT `_dalan.www.example.ir` with a token, and the audit log has `site.domain.add`

#### Scenario: Both records right
- **GIVEN** DNS has the TXT with the token and the CNAME to `shop.<sites domain>`
- **WHEN** the owner presses Check
- **THEN** `txt` and `points` are true, the state is `active`, and the audit log has `site.domain.verify`

#### Scenario: Only the TXT
- **GIVEN** DNS has the TXT but the host points to another address
- **WHEN** the owner presses Check
- **THEN** `txt` is true, `points` is false with `points_elsewhere`, and the host stays `waiting`

#### Scenario: Too many checks
- **GIVEN** `Sites:CustomDomainChecksPerMinute` is 2
- **WHEN** the owner presses Check three times in a minute
- **THEN** the third answer is 429 `too_many_checks`

### Requirement: SITE-48 An own domain goes to its site
A request whose host is an active own domain SHALL go to its site exactly as `<name>.<Sites:Domain>` does (SITE-08 to SITE-12): the same login gate, traffic list, per-address limits and pages. The proxy SHALL find the site in memory, with no database call per request. A host that is waiting, failed or removed SHALL not reach any site.

#### Scenario: Active host
- **GIVEN** `www.example.ir` is active for `shop` and its agent is online
- **WHEN** a visitor asks for `https://www.example.ir/hello`
- **THEN** the agent of `shop` answers it, and the request shows in the traffic of `shop`

#### Scenario: Waiting host
- **GIVEN** `www.example.ir` is added but not active
- **WHEN** a visitor asks for it
- **THEN** it does not reach `shop`

### Requirement: SITE-49 Certificate for an active own domain
`GET /api/sites/tls?domain=<host>` (SITE-17) SHALL answer 200 for an active own domain of an existing site, only to a caller on the server itself; for a waiting, failed or unknown host 404.

#### Scenario: Active and waiting
- **GIVEN** `www.example.ir` is active and `shop.example.ir` is waiting
- **WHEN** the front proxy asks about both
- **THEN** the answers are 200, then 404

### Requirement: SITE-50 Own domains are checked again
Every `Sites:CustomDomainRecheckHours` the server SHALL check each active host again (TXT and pointer). When one is gone the host SHALL stop (not active, state `failed` with the reason), leave the proxy, and the owner SHALL get an inbox notice with the host and the reason. A DNS error SHALL change nothing. When an admin deletes a site, its hosts go with it and the owner gets a notice for each.

#### Scenario: TXT removed
- **GIVEN** `www.example.ir` is active and its TXT record is removed
- **WHEN** the recheck runs after `Sites:CustomDomainRecheckHours`
- **THEN** the host is `failed` with `txt_missing`, it no longer reaches `shop`, and the owner has a notice

#### Scenario: DNS does not answer
- **GIVEN** `www.example.ir` is active and DNS does not answer
- **WHEN** the recheck runs
- **THEN** the host stays active

#### Scenario: Site deleted
- **GIVEN** `www.example.ir` is active for `shop`
- **WHEN** `shop` is deleted
- **THEN** the host is gone and does not reach any site

### Requirement: SITE-51 Login modes on an own domain
On an own domain the Dalan login on the proxy (SITE-26) SHALL use the host the visitor opened for its return address and cookies. A site in mode passkey (SITE-29) SHALL answer every request on an own domain with 307 to the same path and query on `<name>.<Sites:Domain>`, because a passkey belongs to the sites domain.

#### Scenario: Dalan login
- **GIVEN** `shop` asks for Dalan's login and `www.example.ir` is active
- **WHEN** a visitor opens `https://www.example.ir/page`
- **THEN** Dalan's login is asked with `redirect_uri` `https://www.example.ir/.dalan/callback`

#### Scenario: Passkey site
- **GIVEN** `shop` is in mode passkey and `www.example.ir` is active
- **WHEN** a visitor opens `https://www.example.ir/admin?x=1`
- **THEN** the answer is 307 to `https://shop.<sites domain>/admin?x=1`

## MODIFIED Requirements

### Requirement: SITE-17 Certificate only for a real site
`GET /api/sites/tls?domain=<host>` SHALL answer 200 only when the host is `name.<Sites:Domain>` and the name is claimed, the host is `Sites:DemoHost` and demos are on, or the host is an active own domain (SITE-49), and only to a caller on the server itself (the front proxy asks before it gets a certificate, OPS-15). Every other call SHALL answer 404.

#### Scenario: Claimed and unknown names
- **GIVEN** the claimed site `mysite`
- **WHEN** the front proxy asks about `mysite.<sites domain>`, then `nobody.<sites domain>`
- **THEN** the answers are 200, then 404

#### Scenario: The demo host
- **WHEN** the front proxy asks about the demo host
- **THEN** the answer is 200 when demos are on, else 404

#### Scenario: From the internet
- **WHEN** a client on the internet asks about `mysite.<sites domain>`
- **THEN** the answer is 404
