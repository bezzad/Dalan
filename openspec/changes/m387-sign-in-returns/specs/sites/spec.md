## MODIFIED Requirements

### Requirement: SITE-32 The passkey session
A login SHALL set the cookie `__Host-dalan_passkey`: host-only, `HttpOnly`, `Secure`, `SameSite=Lax`, `Path=/`, alive `Sites:PasskeyLoginHours` (start 24) from the passkey check, however often it is used, protected by ASP.NET Core Data Protection, with the site, the passkey and the time of the check. It SHALL count only on its site and only while its passkey exists.

#### Scenario: The cookie of another site
- **WHEN** the session cookie of `vault` is sent to `diary`, a site of the same owner
- **THEN** `diary` treats the visitor as having no session

#### Scenario: The cookie
- **WHEN** a login succeeds
- **THEN** the `Set-Cookie` of `__Host-dalan_passkey` has `HttpOnly`, `Secure`, `SameSite=Lax`, `Path=/` and no `Domain`

#### Scenario: A day later
- **GIVEN** a session that is used all day
- **WHEN** 24 hours have passed since the passkey check
- **THEN** it opened the site until then, and the next page load is sent to `/.dalan/passkey`
