## MODIFIED Requirements

### Requirement: OPS-26 Cookie keys survive a restart
The server SHALL keep its Data Protection key ring (passkey sessions, site login tickets, file view links) in the folder `Dalan:KeyFolder`, or when that is empty in `keys` under systemd's `STATE_DIRECTORY` (`/var/lib/dalan` on the server, from the unit's `StateDirectory`), made when missing and readable only by the service user, under the application name `Dalan`, so a restart or a new release reads the same keys with no change to the unit. When both are empty ASP.NET's default place SHALL be used (development and tests).

#### Scenario: A cookie after a restart
- **GIVEN** a value protected by a server with `Dalan:KeyFolder` set
- **WHEN** a new server process with the same folder, started from another release folder, reads it
- **THEN** it gets the same value back

#### Scenario: Under systemd
- **GIVEN** no `Dalan:KeyFolder` and `STATE_DIRECTORY` set
- **WHEN** a value is protected, and a new process from another release folder reads it
- **THEN** it gets the same value back, and the keys are in `$STATE_DIRECTORY/keys`
