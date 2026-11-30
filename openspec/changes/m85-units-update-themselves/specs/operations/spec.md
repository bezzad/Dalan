## ADDED Requirements

### Requirement: OPS-27 Units and tools update themselves
After a deploy that succeeded, `pull-deploy.sh` SHALL copy the commit's `deploy/*.service`, `*.timer`, `*.path` and `*.sh` to `/opt/dalan/staged` and then write the release name to `staged/stamp`. `dalan-units.path` (root, installed by setup) SHALL then run `units.sh`, which SHALL take only Dalan's own unit and tool names, only regular files of at most 64 KB (never a link), and only units this server already has (a new one is named in the journal and needs `install.sh`). A changed unit or tool SHALL be installed (units 644, tools 755); after changed units it SHALL run `daemon-reload`, `try-restart` dalan and caddy when theirs changed, and restart a changed timer or path that is enabled. Nothing changed: nothing runs.

#### Scenario: A changed unit
- **GIVEN** a deploy whose `dalan.service` differs from the installed one
- **WHEN** `units.sh` runs
- **THEN** the new file is installed, systemd reloads and dalan restarts

#### Scenario: A name outside the list, a link or a new unit
- **GIVEN** `staged/evil.service`, a `dalan.service` that is a link, and a `dalan-cert.timer` the server does not have
- **WHEN** `units.sh` runs
- **THEN** none of them is installed, and the new unit is named
