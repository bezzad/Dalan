## MODIFIED Requirements

### Requirement: SITE-48 Add and check an own domain
Adding a host SHALL answer its records: a CNAME to `<name>.<Sites:Domain>` (also for a main domain, as `@`) and TXT `_dalan.<host>` with the token. No record SHALL ever be an IP address of Dalan, so the server can move without any change in a builder's DNS. Check SHALL answer `txt`, `points` and `certificate` each on its own, with a reason when one fails (design decision 5). The pointer is right when the CNAME chain of the host has `<name>.<Sites:Domain>`, or, with no CNAME seen (a main domain with CNAME flattening), when every IPv4 of the host is one that `<name>.<Sites:Domain>` has at that moment. Only `txt` and `points` together make it active. Checks per user are limited (`Sites:CustomDomainChecksPerMinute`); add, verify, remove are audited.

#### Scenario: Records of a subdomain
- **WHEN** the owner of `shop` adds `www.example.ir`
- **THEN** the answer is state `waiting`, CNAME `www.example.ir` to `shop.<sites domain>` and TXT `_dalan.www.example.ir` with a token, and the audit log has `site.domain.add`

#### Scenario: Records of a main domain
- **WHEN** the owner of `shop` adds `example.ir`, which has its own SOA
- **THEN** the pointer is CNAME `@` to `shop.<sites domain>`, never an A record or an IP address

#### Scenario: A flattened main domain
- **GIVEN** `example.ir` has the TXT and answers only the addresses that `shop.<sites domain>` has now
- **WHEN** the owner presses Check
- **THEN** `points` is true and the host is `active`; when Dalan moves and `shop.<sites domain>` gets new addresses, the flattened host follows with no change by the owner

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
