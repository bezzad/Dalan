## ADDED Requirements

### Requirement: SITE-73 API keys of a site
A site's owner MAY turn on API keys for the site and make up to `Sites:ApiKeysPerSite` keys, each with a name. Then a request SHALL need a live key in the `X-Api-Key` header; any other SHALL get 401 and SHALL NOT reach the agent. The server SHALL keep only a hash of each key and show the key once. The app SHALL get the key's name in `X-Dalan-Key-Name` and never the key; a visitor's own header of that name SHALL be dropped.

#### Scenario: With and without a key
- **GIVEN** API keys are on for `shop` and there is a key named `partner`
- **WHEN** a caller sends no key, then the right one
- **THEN** the first answer is 401; the second reaches the app with `X-Dalan-Key-Name: partner` and without the key

#### Scenario: Deleted key
- **WHEN** the owner deletes a key and its caller calls again
- **THEN** the answer is 401

### Requirement: SITE-74 Limit per API key
Each key of SITE-73 SHALL have a limit of requests per minute, `Sites:ApiKeyRequestsPerMinute` at the start, which the owner can change. A request over it SHALL get 429 with `Retry-After` and SHALL NOT reach the agent. One key over its limit SHALL NOT slow another.

#### Scenario: Over the limit
- **GIVEN** two keys, the first with a limit of 2 a minute
- **WHEN** the first calls 3 times in a minute and the second calls once
- **THEN** the third call of the first gets 429 with `Retry-After`, and the second key's call reaches the app
