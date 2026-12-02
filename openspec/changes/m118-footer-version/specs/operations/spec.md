## ADDED Requirements

### Requirement: OPS-28 Every deploy path shows the version
A deploy from CI (`deploy.sh`, started by hand with deploy on) SHALL give the shown version of OPS-17, worked out by `deploy/version.sh` on the full history of main, as the third argument, so `version.env` holds `v<main>.<major>.<revision>` and the footer (CLI-72) shows it, like a release the server builds itself (OPS-16).

#### Scenario: Deploy from CI
- **WHEN** the CI deploy job runs
- **THEN** `deploy.sh` gets the version of the commit (not only its 12 characters), and the footer shows it
