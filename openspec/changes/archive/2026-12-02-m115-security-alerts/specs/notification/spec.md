## ADDED Requirements

### Requirement: NTF-15 Security alerts
A change of the Dalan password, the second factor turned on or off, a login from a new device (NTF-17), and an alert from the agent (NTF-18) SHALL send the owner a push (NTF-06); when no device takes it, an email to the proven address (NTF-10). An alert SHALL NOT be an inbox notice and SHALL NOT be an SMS. Each alert SHALL have a link that ends the sessions it is about.

#### Scenario: No push
- **GIVEN** an owner with a proven email and no push subscription
- **WHEN** they change their password
- **THEN** they get an email with a link to `/revoke#<token>`

#### Scenario: Pushed
- **GIVEN** an owner with a push subscription
- **WHEN** they turn the second factor on
- **THEN** a push with the revoke link reaches their devices and no email is sent

### Requirement: NTF-16 The Dalan revoke link
A Dalan alert SHALL link to `/revoke#<token>`: 256 random bits, only the hash kept, live `Identity:RevokeLinkHours` (start 72), once. `POST /api/auth/revoke` with `token` needs no session; it SHALL end every session of the user, forget their trusted browsers (AUTH-44), and answer `ended`. A used, old or unknown token gets 400 `bad_link`.

#### Scenario: Revoke once
- **WHEN** the token of an alert is posted
- **THEN** every session of the user ends; the same token again gets 400 `bad_link`

### Requirement: NTF-17 A login from a new device
A new device is a browser with no device cookie (`__Host-dalan_device`, random, only its hash kept) known for this user; the newest `Identity:KnownDevicesPerUser` (start 20) are kept. A user with no known device (the first login, or the first after this rule) SHALL get no alert. A normal login SHALL send nothing.

#### Scenario: Normal login
- **GIVEN** an owner who logged in on this browser before
- **WHEN** they log in again on it
- **THEN** nothing is sent; on another browser, an alert is sent

### Requirement: NTF-18 Alerts from the agent
`POST /api/agent/alerts` (a key or session of a builder) names `kind` (`console_passkey` or `new_pc`), `site` (a site the user holds) and `token` (43 to 100 base64url characters). The server SHALL write the text itself and link to `https://<site>.<Sites:Domain>/.console/revoke#<token>`, so a key can not send any other text or link. A bad kind, token or site gets 400 `bad_alert`; over `Sites:AgentAlertsPerDay` (start 20) in a day, 429 `too_many_alerts`.

#### Scenario: Agent alert
- **WHEN** the agent posts `new_pc` for a site of its user
- **THEN** the owner is alerted with a link to `/.console/revoke#<token>` on that site; for a site of another user, 400 `bad_alert`
