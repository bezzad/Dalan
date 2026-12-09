## ADDED Requirements

### Requirement: OPS-28 Every deploy path shows the version
Every deploy of the site SHALL give the shown version of OPS-17, worked out by `deploy/version.sh` on the full history of main, as the third argument of `deploy.sh`, so `version.env` holds `v<main>.<major>.<revision>` and the footer (CLI-72) shows it: the server's own build (OPS-16) and the fallback from the owner's computer (DEL-06, its command in `docs/SERVER.md`).

#### Scenario: Server build
- **WHEN** the server builds and deploys main
- **THEN** `deploy.sh` gets the version of the commit (not only its 12 characters), and the footer shows it

#### Scenario: From the owner's computer
- **WHEN** the owner runs the fallback command of `docs/SERVER.md`
- **THEN** it passes `deploy/version.sh` of the commit to `deploy.sh`
