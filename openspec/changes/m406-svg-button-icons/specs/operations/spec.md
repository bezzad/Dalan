## ADDED Requirements

### Requirement: OPS-31 The icon converter leaves the server
`setup.sh` SHALL stop and disable `dalan-icon.socket`, stop every running `dalan-icon@` service, delete both unit files and the socket's folder, and remove Ubuntu's package `librsvg2-bin`; on a server without them it SHALL do nothing and succeed. `units.sh` and `install.sh` SHALL NOT bring them back. The normal `server-setup` run after the merge (OPS-21) SHALL do it, with no step for the owner. The eight settings of the old icons SHALL NOT show in the admin panel.

#### Scenario: A server that has them
- **GIVEN** a server with the socket enabled and both units installed
- **WHEN** `setup.sh` runs, and runs again
- **THEN** the socket is stopped and disabled, both files are gone, systemd reloaded, the package is removed, Dalan was not restarted for it, and the second run changes nothing

#### Scenario: A fresh server
- **WHEN** `setup.sh` runs on a server that never had them
- **THEN** it succeeds and asks for no `librsvg2` package

#### Scenario: A deploy after it
- **GIVEN** the old unit files are still in `/opt/dalan/staged`
- **WHEN** `units.sh` runs
- **THEN** neither unit is installed

#### Scenario: Settings
- **GIVEN** an admin had changed `Relay:MaxButtonIcons`
- **WHEN** Dalan starts and an admin lists the settings
- **THEN** Dalan is ready, none of the eight old keys is there, and `Relay:MaxIconSvgKb`, `Relay:MaxMessageIconsKb` and `Relay:MaxSyncPageKb` are there with a name, help and range

## REMOVED Requirements

### Requirement: OPS-30 The server gets the icon converter
**Reason**: no picture is drawn on the server any more.
**Migration**: OPS-31 removes the units by the normal automatic setup.
