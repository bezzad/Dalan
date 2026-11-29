## ADDED Requirements

### Requirement: CLI-139 Passkey switch in My apps
The login card of each site in My apps SHALL have the switch "Only me, with my passkey" (SITE-29). Turning it on SHALL turn off "Visitors log in with Dalan first", and the other way round. The note SHALL say how to add a passkey (`dalan passkey link`).

#### Scenario: The switch
- **WHEN** the owner turns on "Only me, with my passkey" for `vault`
- **THEN** the page calls `PUT /api/sites/{id}/login` with mode `passkey`, and the Dalan login switch shows off
