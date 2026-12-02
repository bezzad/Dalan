## ADDED Requirements

### Requirement: CON-28 One command sets it up
`dalan console setup [--name NAME] [--no-service]` SHALL, on Linux, as a logged-in user and never as root: keep the
site (SITE-24), turn its passkey on (SITE-29), set the console's `url`, `auth dalan` and `enable`, add the current
folder as a project when there is none, save the site as the agent's console site, install the service (AGT-14)
unless `--no-service`, and print the address and, with no passkey yet, a passkey link (SITE-31). A second run SHALL
keep the same site.

#### Scenario: First run
- **GIVEN** a logged-in agent and no console site
- **WHEN** the user runs `dalan console setup --name mypc`
- **THEN** the site `mypc` is theirs with login mode `passkey`, the console is on with `auth dalan` and the url
  `https://mypc.<sites domain>`, the config has `mypc` as the console site, and the output has a passkey link

#### Scenario: Second run
- **GIVEN** `dalan console setup --name mypc` ran before
- **WHEN** the user runs `dalan console setup`
- **THEN** the site is still `mypc` and nothing else is made

### Requirement: CON-29 The agent serves the console
When a saved site is the console site, `dalan run` (and so `dalan start` and the service) SHALL start the console's
server inside the agent, on the console's loopback port, before it opens the tunnel; a console that cannot start
(root, port taken) SHALL be reported and SHALL NOT stop the other sites.

#### Scenario: Service
- **GIVEN** a config with a console site on port 8792
- **WHEN** `dalan run` starts
- **THEN** `127.0.0.1:8792` answers as the console, with no `dalan console serve`
