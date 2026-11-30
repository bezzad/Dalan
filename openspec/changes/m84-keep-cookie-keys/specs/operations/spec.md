## ADDED Requirements

### Requirement: OPS-26 Cookie keys survive a restart
The server SHALL keep its Data Protection key ring (passkey sessions, site login tickets, file view links) in the folder `Dalan:KeyFolder`, made when missing and readable only by the service user, under the application name `Dalan`, so a restart or a new release reads the same keys. When the setting is empty ASP.NET's default place SHALL be used (development and tests). The unit SHALL set it to `/var/lib/dalan/keys`.

#### Scenario: A cookie after a restart
- **GIVEN** a value protected by a server with `Dalan:KeyFolder` set
- **WHEN** a new server process with the same folder, started from another release folder, reads it
- **THEN** it gets the same value back
