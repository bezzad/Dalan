## ADDED Requirements

### Requirement: SITE-57 The pages of an unknown site show the tunnel
The short Dalan page for `site_not_found` and `demo_not_found` SHALL show the same tunnel picture as the not-found page of the client (CLI-40), drawn inside the page, with no file from another host. Other site pages (offline, timeout, login) SHALL NOT.

#### Scenario: Unknown site
- **WHEN** a visitor opens an address of a site that does not exist
- **THEN** the 404 page holds the tunnel picture and the message
