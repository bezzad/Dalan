## ADDED Requirements

### Requirement: OPS-30 The server gets the icon converter
`setup.sh` SHALL install Ubuntu's `librsvg2-bin` and the units `dalan-icon.socket` and `dalan-icon@.service`, and enable the socket; running it again SHALL succeed. After that, OPS-27 SHALL keep both current: a changed socket is restarted, and a changed service is used by the next file. Dalan SHALL start and be ready without them. `Relay:IconConverterSocket` SHALL NOT show in the admin settings (ADM-06).

#### Scenario: Setup
- **WHEN** `setup.sh` runs on a fresh server, and runs again
- **THEN** the package is asked for, both units are installed and the socket is enabled

#### Scenario: A changed unit
- **GIVEN** a deploy with a changed `dalan-icon.socket` and `dalan-icon@.service`
- **WHEN** `units.sh` runs
- **THEN** both are installed, systemd reloads, the socket restarts and Dalan does not

#### Scenario: Dalan first
- **GIVEN** a server with no converter
- **WHEN** Dalan starts
- **THEN** `/ready` answers 200

#### Scenario: Hidden setting
- **WHEN** an admin lists the settings
- **THEN** `Relay:MaxButtonIcons` is there with a name, help and range, and `Relay:IconConverterSocket` is not

## MODIFIED Requirements

### Requirement: OPS-27 Units and tools update themselves
After a deploy that succeeded, `pull-deploy.sh` SHALL copy the commit's `deploy/*.service|timer|path|socket|sh` to `/opt/dalan/staged`, then write `staged/stamp`. `dalan-units.path` (root) SHALL then run `units.sh`: it SHALL install only Dalan's own unit and tool names, only regular files up to 64 KB, only units the server already has, and only when changed; then reload systemd and restart what changed.

#### Scenario: A changed unit
- **GIVEN** a deploy whose `dalan.service` differs from the installed one
- **WHEN** `units.sh` runs
- **THEN** the new file is installed, systemd reloads and dalan restarts; an enabled timer or path that changed restarts

#### Scenario: Nothing changed
- **GIVEN** the same staged files again
- **WHEN** `units.sh` runs
- **THEN** systemctl is not called

#### Scenario: A name outside the list, a link or a new unit
- **GIVEN** `staged/evil.service`, a `dalan.service` that is a link, a file over 64 KB, and a `dalan-cert.timer` the server does not have
- **WHEN** `units.sh` runs
- **THEN** none of them is installed, and the journal names the new unit, which needs `install.sh`
