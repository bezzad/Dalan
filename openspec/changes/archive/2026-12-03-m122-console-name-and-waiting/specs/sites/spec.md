## ADDED Requirements

### Requirement: SITE-53 Which names are free
`GET /api/sites/free?names=a,b,c` SHALL, for a builder, answer `{"free": [...]}`: the asked names that are good (SITE-02, not reserved) and that no other builder owns, in the order asked. A name the caller already owns is free. At most `Sites:MaxFreeNameChecks` names; more is 400 `too_many_names`. It SHALL claim nothing.

#### Scenario: Taken and reserved
- **GIVEN** another builder owns `console`, and `www` is reserved
- **WHEN** a builder asks for `console,shell,www,terminal`
- **THEN** the answer is `["shell","terminal"]` and no site is made
