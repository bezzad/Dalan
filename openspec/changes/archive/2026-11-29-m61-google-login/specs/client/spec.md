## ADDED Requirements

### Requirement: CLI-123 The Google login button
When `google_login` is on, the login card SHALL show a "Log in with Google" button, a link to `/api/auth/google` with an inline mark (nothing loaded from Google), after SMS for a new browser and first for a returning one. Each `google_*` login error SHALL have its own text in Persian and English.

#### Scenario: Off
- **WHEN** `google_login` is off
- **THEN** there is no Google button
