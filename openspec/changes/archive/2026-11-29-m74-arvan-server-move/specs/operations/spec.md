## MODIFIED Requirements

### Requirement: OPS-09 One-command server setup
`deploy/setup.sh` SHALL prepare a fresh Ubuntu server for the first deploy: the `dalan` and `deploy` users, PostgreSQL with a `dalan` role and database, Caddy and the systemd units. The `deploy` user MAY only restart the `dalan` service with root rights. Running it again SHALL succeed. The server MUST NOT download anything from a foreign host for it.

#### Scenario: Fresh server
- **WHEN** `setup.sh` runs on a fresh server
- **THEN** the `dalan`, `caddy` and backup units are installed and enabled, and Caddy gets the domains

#### Scenario: Server with no swap
- **GIVEN** a server with no swap, of any memory size, and `SWAP_MB` (start 2048) more than 0
- **WHEN** `setup.sh` runs, and runs again
- **THEN** a swap file of `SWAP_MB` is made once and kept after a reboot

#### Scenario: New domains
- **GIVEN** the server was set up for other domains
- **WHEN** `setup.sh` runs with new domains
- **THEN** Caddy and the server's links use the new domains, and `dalan.env` is unchanged

#### Scenario: Deploy user rights
- **WHEN** `setup.sh` is done
- **THEN** the sudoers file lets `deploy` run only `systemctl restart dalan`
