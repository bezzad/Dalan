## ADDED Requirements

### Requirement: SITE-57 The pages of an unknown site show the tunnel
The short Dalan page for `site_not_found` and `demo_not_found` SHALL look like the not-found page of the client (CLI-40): the tunnel picture drawn inside the page (no file from another host), the title and one sentence, in one language: Persian when the first language of `Accept-Language` is Persian, else English. The digits in the picture follow it (۴۰۴ or 404). The page SHALL NOT show the error code line. Other site pages (offline, timeout, login) SHALL NOT.

#### Scenario: Unknown site
- **WHEN** a visitor opens an address of a site that does not exist
- **THEN** the 404 page holds the tunnel picture, the title and the message in that one language, with the digits of that language
