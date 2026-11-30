## ADDED Requirements

### Requirement: OPS-27 Units and tools update themselves
After a deploy that succeeded, `pull-deploy.sh` SHALL copy the commit's `deploy/*.service|timer|path|sh` to `/opt/dalan/staged`, then write `staged/stamp`. `dalan-units.path` (root) SHALL then run `units.sh`: it SHALL install only Dalan's own unit and tool names, only regular files up to 64 KB, only units the server already has, and only when changed; then reload systemd and restart what changed.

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
