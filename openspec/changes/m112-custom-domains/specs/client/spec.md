## ADDED Requirements

### Requirement: CLI-157 "My domain" on an app's page
An app's page (CLI-140) SHALL have a "My domain" card: each host with its state (waiting, active, failed with the reason in plain words) and Remove (asks first); a waiting or failed host also shows its records with Copy, Check and a link to `/guide/domain?site=<name>&domain=<host>`; then the field to add one. It SHALL say that the passkey mode works only on the Dalan address. Persian and English.

#### Scenario: Waiting host
- **GIVEN** the app `shop` has the waiting host `www.example.ir`
- **WHEN** the owner opens the app's page
- **THEN** the card shows CNAME `www` to `shop.<sites domain>` and TXT `_dalan.www` with the token, each with Copy, and a link to the guide

#### Scenario: Active host
- **WHEN** the host is active
- **THEN** its row shows "Active" and a link to `https://www.example.ir`, and no records

### Requirement: CLI-159 The domain guide
`/guide/domain?site=<name>&domain=<host>` SHALL be a setup flow (CLI-111) for a builder: open the DNS panel, the pointer record, the TXT record, the CDN off, then a live box. The box SHALL check by itself (5 seconds, slower up to 60, only while the tab is visible, plus "Check now") and show TXT, pointer and HTTPS each with its own state; all done shows "Your domain is active" and the link. Without a domain or app it asks for them first.

#### Scenario: Live checks
- **GIVEN** the TXT is in DNS but the pointer is not
- **WHEN** the guide is open
- **THEN** "TXT record found" has a tick and "Domain points to Dalan" still waits, with the reason

#### Scenario: All done
- **WHEN** the three parts pass
- **THEN** the box turns green with "Your domain is active" and a link to `https://www.example.ir`
