## MODIFIED Requirements

### Requirement: OPS-26 Cookie keys survive a restart
The server SHALL keep its Data Protection key ring (passkey sessions, site logins, file view links) under the application name `Dalan` in `Dalan:KeyFolder`, or when that is empty in `$STATE_DIRECTORY/keys` (systemd's `StateDirectory`, `/var/lib/dalan`), made when missing and readable only by the service user, so a restart or a new release keeps the keys with no unit change. With neither, ASP.NET's default place SHALL be used.

#### Scenario: A cookie after a restart
- **GIVEN** a value protected by a server with `Dalan:KeyFolder` set
- **WHEN** a new server process with the same folder, started from another release folder, reads it
- **THEN** it gets the same value back

#### Scenario: Under systemd
- **GIVEN** no `Dalan:KeyFolder` and `STATE_DIRECTORY` set
- **WHEN** a value is protected, and a new process from another release folder reads it
- **THEN** it gets the same value back, and the keys are in `$STATE_DIRECTORY/keys`
