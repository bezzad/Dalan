## ADDED Requirements

### Requirement: AGT-31 Restart after an update
`dalan service restart` SHALL start the installed service again (systemd user unit, launchd agent, or the Windows Run-key agent) so it runs the newest file; with no service installed it SHALL say so and do nothing. `dalan update` and `install.sh` SHALL run it after the new version is ready, so the new version runs at once and the console page of the user shows it.

#### Scenario: Update with a service
- **GIVEN** the Linux service is installed
- **WHEN** `dalan service restart` runs
- **THEN** `systemctl --user restart dalan` is called and nothing else is changed

#### Scenario: No service
- **WHEN** `dalan service restart` runs and no service is installed
- **THEN** nothing is restarted and the output says the service is not installed
