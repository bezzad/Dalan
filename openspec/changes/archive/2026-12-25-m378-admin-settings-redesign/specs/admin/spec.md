## MODIFIED Requirements

### Requirement: ADM-06 List the settings
`GET /api/admin/settings` SHALL list every editable setting with `key`, `value`, `start` (from the file and environment), `changed`, `kind` (`number`, `switch`, `text`) and `restart` (read only at start). `changed` SHALL be true only when the stored value differs from the start value by its kind; a switch SHALL be `true` or `false` in both. Editable SHALL be every leaf under `Admin`, `Identity`, `Relay`, `Notification` and `Sites`, plus `Dalan:IpRequestLimit` and `Dalan:IpLimitWindowSeconds`. Secrets and start-only safety settings SHALL NOT be listed.

#### Scenario: Limits are listed
- **WHEN** an admin lists the settings
- **THEN** the list holds `Admin:AccessLogRetentionDays` with value `180`, kind `number`, and `Relay:BotOnlineSeconds`, `Relay:ClientStatusRefreshSeconds`, `Relay:LatestCommandWins` (kind `switch`) and `Notification:Push:AllowedHosts` (kind `text`)

#### Scenario: Secrets are never listed
- **GIVEN** `Notification:SmsIr:ApiKey` is set
- **WHEN** an admin lists the settings
- **THEN** no entry has the key, `Identity:SigningKey`, `Notification:Push:PrivateKey`, `Dalan:TrustedProxies` or `Identity:AdminPhones`, and no value in the answer is the API key

#### Scenario: Start-only setting
- **WHEN** an admin lists the settings
- **THEN** `Notification:Push:Workers` has `restart` true and `Relay:MaxTextLength` has `restart` false

#### Scenario: The start value set again is not a change
- **GIVEN** `Identity:AutoBuilder` starts on, and `Relay:MaxTextLength` starts at 4096
- **WHEN** an admin sets the first to `true` and the second to `4096`
- **THEN** both have `changed` false, and the first has value and start `true`

### Requirement: ADM-19 Described settings with ranges
`GET /api/admin/settings` SHALL give, with each setting, its group, name and help in Persian and English, its unit, its `min` and `max` for a number, `risky`, and for a text its `control` (`text`, `url`, `email`, `list`, `choice`, `flags`) with the `options` of the last two, from a description file kept with the catalog. A number that is an id SHALL have control `id`. A setting with no description SHALL still be listed, with its key as the name. `PUT` of a number outside its range SHALL get 400 `out_of_range` and change nothing. `GET /api/admin/overview` SHALL give the counts of CLI-82. Both SHALL need an admin (ADM-05).

#### Scenario: Described
- **WHEN** an admin reads the settings
- **THEN** `Admin:AccessLogRetentionDays` has group "Admin", a name and help in both languages, unit "days" and a `min` and `max`

#### Scenario: Out of range
- **GIVEN** `Admin:AccessLogRetentionDays` has `min` 30
- **WHEN** an admin sets it to 5
- **THEN** the answer is 400 `out_of_range` and the value stays

#### Scenario: Every key described
- **WHEN** the tests list the catalog's keys
- **THEN** each has a description, or the test names the missing ones

#### Scenario: Controls
- **WHEN** an admin reads the settings
- **THEN** `Identity:DeleteConfirmWords` has control `list`, and `Identity:SignupFields` has control `flags` with the options `username`, `password` and `contact`, named in both languages
