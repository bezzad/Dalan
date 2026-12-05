## ADDED Requirements

### Requirement: SITE-57 The pages of an unknown site show the tunnel
For `site_not_found` and `demo_not_found`, the Dalan page SHALL match CLI-40: the same approved WebP embedded in HTML without an extra request, the title and one sentence, and no error code line. Other site pages (offline, timeout, login) SHALL NOT show the tunnel.

#### Scenario: Unknown site or demo
- **WHEN** a visitor opens an address of a site or demo that does not exist
- **THEN** the 404 page shows the tunnel, title and message in one language
- **AND** the language is Persian when the first language of `Accept-Language` is Persian, else English
- **AND** the artwork keeps its fixed 404, with accessible text of ۴۰۴ in Persian or 404 in English

#### Scenario: Other site pages
- **WHEN** a visitor receives an offline, timeout or login page
- **THEN** the page does not show the tunnel artwork
