## ADDED Requirements

### Requirement: SITE-72 Webhook signature check
A site's owner MAY add up to `Sites:SignatureChecksPerSite` checks, each with a path, a header name, a secret and a form (HMAC-SHA256 of the raw body, hex or base64, with an optional prefix). A request to that path SHALL reach the agent only when its signature is right, compared in constant time; any other SHALL get 401. The secret SHALL be kept encrypted and SHALL never be shown again after it is saved.

#### Scenario: Right signature
- **GIVEN** a check on `/hook` with a secret
- **WHEN** a request comes with the right signature of its body
- **THEN** the app gets it unchanged

#### Scenario: Wrong or missing signature
- **WHEN** a request to `/hook` has a wrong signature or none
- **THEN** the answer is 401 and the agent gets nothing

#### Scenario: Another path
- **WHEN** a request comes to `/about`
- **THEN** no signature is asked
