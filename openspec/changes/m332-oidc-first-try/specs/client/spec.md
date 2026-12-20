## ADDED Requirements

### Requirement: CLI-193 Rules a developer can read
The rules form (CLI-190) SHALL show each account requirement with its exact claim value ("Verified email — `VERIFIED_EMAIL`") and offer the ID token algorithm: RS256 (recommended) or ES256. With the `email` scope and a requirement without a verified email, it SHALL recommend "Verified email" with a button that picks it. A new app with `email` SHALL start with `VERIFIED_EMAIL`. The form SHALL name `dalan_account` (AUTH-75).

#### Scenario: Claim values
- **WHEN** the owner opens the rules of an app in English and in Persian
- **THEN** each account choice shows its `VERIFIED_…` value left to right, and the preview shows the policy claim with the chosen value

#### Scenario: The recommendation
- **GIVEN** an app with the `email` scope and `VERIFIED_PHONE`
- **WHEN** the owner opens its rules
- **THEN** a note recommends "Verified email", and its button picks it without saving

### Requirement: CLI-194 Quick start for Sign in with Dalan
`/guide/login` SHALL start its reference with a quick start in both languages: register, an env block to copy, the exact callback rules, recommended rules for email login, a six-step test checklist, a symptom → cause → fix table, and setups for PocketBase, Auth.js, a Node.js server (openid-client) and Python (Authlib). It SHALL say the secret is only for server-to-server calls, never in a browser or a static build. `/llms.txt` SHALL hold the same.

#### Scenario: The quick start
- **WHEN** a reader opens `/guide/login#quick-start` in English and in Persian
- **THEN** it has the env block with the real issuer, the callback rules, the checklist, the symptom table and the four setups, and no real secret
