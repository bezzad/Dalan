## ADDED Requirements

### Requirement: SITE-28 A site remembers its first connection
When an agent opens a session for a site (SITE-04) and the site has no `connected_at`, the server SHALL set it to now. A site whose name was only reserved (My apps) SHALL keep `connected_at` empty. The funnel (ADM-26) reads it.

#### Scenario: First connection
- **GIVEN** a site `blog` reserved in My apps
- **WHEN** the agent opens a session for `blog`, and later again
- **THEN** `connected_at` is the time of the first session and does not change
