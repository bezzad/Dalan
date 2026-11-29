## ADDED Requirements

### Requirement: CLI-121 The sign-up step of the login form
On `name_required` or `signup_required` the code step of the login form SHALL show a sign-up step under the code: name, username, password (with the eye of CLI-112), and an email after an SMS code or a mobile number after an email code. "Log in" then sends the code again with these fields. Each field error SHALL show in the user's language. Texts in Persian and English.

#### Scenario: New number
- **GIVEN** a person who sent the right SMS code for a new number
- **WHEN** the server answers `signup_required`
- **THEN** the form shows name, username, password and email, and the code stays filled

### Requirement: CLI-122 Complete sign-up after GitHub
`/dashboard/profile?signup=1` SHALL show on top a "Complete sign-up" card with username, password and mobile number, saved with `POST /api/account/username`, `POST /api/account/password` and `POST /api/account/phone` (no code, AUTH-52). The card SHALL say that the number is verified later by SMS.

#### Scenario: After GitHub
- **WHEN** a new GitHub user lands on `/dashboard/profile?signup=1`
- **THEN** the card with the three fields is on top
