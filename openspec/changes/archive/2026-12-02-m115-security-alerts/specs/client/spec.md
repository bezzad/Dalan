## ADDED Requirements

### Requirement: CLI-160 The revoke page
`/revoke` SHALL be a page for everyone, logged in or not. It SHALL read the token from the address after `#` (never sent in a request line or a log), ask once with a button "End all sessions", post it to `POST /api/auth/revoke`, and say how many sessions ended. A bad link says so.

#### Scenario: Revoke
- **WHEN** the owner opens `/revoke#<token>` and presses the button
- **THEN** the page posts the token and shows how many sessions ended
