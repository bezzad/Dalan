## ADDED Requirements

### Requirement: CLI-157 "My domain" on an app's page
An app's page (CLI-140) SHALL have a "My domain" card: a field and "Add" for a host, then each host as a row with its state (waiting, active, failed with the reason in plain words), Remove (asks first), and for a waiting or failed host the records to add, each with Copy, "Check" and "Step-by-step guide" to `/guide/domain?site=<name>&domain=<host>`. It SHALL say that the passkey mode works only on the app's Dalan address. With no domains it shows one line and the field. Texts in Persian and English.

#### Scenario: Waiting host
- **GIVEN** the app `shop` has the waiting host `www.example.ir`
- **WHEN** the owner opens the app's page
- **THEN** the card shows CNAME `www` to `shop.<sites domain>` and TXT `_dalan.www` with the token, each with Copy, and a link to the guide

#### Scenario: Active host
- **WHEN** the host is active
- **THEN** its row shows "Active" and a link to `https://www.example.ir`, and no records

### Requirement: CLI-158 The domain guide
`/guide/domain?site=<name>&domain=<host>` SHALL be a setup flow (CLI-111) for a logged-in builder: open the DNS panel; the pointer record (CNAME, or A for a main domain); the TXT record; turn the CDN or proxy off; then a live box that checks by itself, first every 5 seconds and slower up to every 60, only while the tab is visible, with "Check now". The box SHALL show "TXT record found", "Domain points to Dalan" and "HTTPS certificate ready" each with its own state, and when all three are done a big tick, "Your domain is active" and a link to `https://<host>`. Common problems are listed under it in plain words. With no `domain` it shows the app's hosts to pick and the field to add one; with no `site`, the builder's apps to pick. The docs menu of an app page links to it.

#### Scenario: Live checks
- **GIVEN** the TXT is in DNS but the pointer is not
- **WHEN** the guide is open
- **THEN** "TXT record found" has a tick and "Domain points to Dalan" still waits, with the reason

#### Scenario: All done
- **WHEN** the three parts pass
- **THEN** the box turns green with "Your domain is active" and a link to `https://www.example.ir`
