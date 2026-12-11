## MODIFIED Requirements

### Requirement: AUTH-16 Login settings for the client
`GET /api/auth/settings` SHALL need no session and SHALL return `dev_login` (is the development login on), `email_login` (is an email provider set, NTF-10), `github_login` (are `Identity:GitHub:ClientId` and `Identity:GitHub:ClientSecret` set, AUTH-27), `password_min_length`, `name_max_length` and `next_seconds` (the longer of `Identity:GitHub:StateSeconds` and `Identity:Google:StateSeconds`: how long the client keeps a return address for a round trip, CLI-186), so the client hard-codes none of them.

#### Scenario: Read
- **WHEN** a client with no session calls `GET /api/auth/settings`
- **THEN** the response is 200 with `dev_login`, `email_login`, `github_login`, `password_min_length` 8, `name_max_length` 64 and `next_seconds` 600

#### Scenario: GitHub on
- **GIVEN** `Identity:GitHub:ClientId` and `Identity:GitHub:ClientSecret` are set
- **WHEN** a client calls `GET /api/auth/settings`
- **THEN** `github_login` is true; with either one empty it is false
