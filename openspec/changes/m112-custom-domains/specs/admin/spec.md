## ADDED Requirements

### Requirement: ADM-33 Own domains for the admin
The admin SHALL see every own domain of every site (host, site, owner id, state, last check) on the admin overview, and SHALL remove any of them (with the second factor, SEC-15). A removal SHALL leave the proxy at once and be in the audit log as `site.domain.remove` with detail `admin`. Others SHALL get 403.

#### Scenario: Admin removes a host
- **GIVEN** `www.example.ir` is active for a builder's site
- **WHEN** the admin removes it
- **THEN** it no longer reaches the site and the audit log has the removal

#### Scenario: Not an admin
- **WHEN** a builder asks for the admin list of own domains
- **THEN** the answer is 403
