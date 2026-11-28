## ADDED Requirements

### Requirement: SITE-28 A site needs a proven phone
Claiming a site name (SITE-03, `POST /api/sites`, a reserve) and opening a tunnel SHALL need a proven phone (AUTH-48): else 403 `phone_required`. With `Identity:NationalIdCheck` on it SHALL also need a national id (403 `national_id_required`) that the check matches (AUTH-50; else 403 `national_id_mismatch`, or 503 `national_id_unknown` when it cannot answer). An admin SHALL need neither. Demos are not sites and need neither.

#### Scenario: Email user
- **GIVEN** a builder with an email and no proven phone
- **WHEN** they claim `mysite`
- **THEN** the answer is 403 `phone_required` and no site is made

#### Scenario: Proven phone
- **GIVEN** a builder with a proven phone
- **WHEN** they claim `mysite`
- **THEN** the site is theirs
