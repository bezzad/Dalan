# m99: ready for a private repository

## Why
The owner will make `bezzad/Dalan` private. In a private repository GitHub Actions minutes are not free: GitHub Free
gives $12 a month (2,000 Linux minutes), a Mac minute costs about 10 Linux minutes and a Windows minute about 2. Every
pull request now runs the full CI, with two Mac, one Windows and one ARM agent job, and keeps about 250 MB of artifacts
for 1 to 3 days (GitHub Free stores 500 MB). Environment secrets are not available in a private repository on GitHub
Free.

## What changes
- DEL-01, DEL-08, DEL-10: a normal CI run is Linux only. A change of only docs (`openspec/`, `docs/`, `*.md`, the
  OPS-17 rule) runs only the checks and the client tests. The agent for Mac, Windows and ARM Linux and the Docker image
  are built only in a release (deploy on). Only a release keeps the release files; the tests file is deleted when the
  tests are done.
- Docs: a private clone (SERVER.md), repository secrets instead of environment secrets (SERVER.md), the deploy key
  stays read-only (SERVER.md), CI cost and when to release (TESTING.md), CLAUDE.md rule 11, ARCHITECTURE.md decision 84.
- No change on the server: it already takes main over SSH with a read-only deploy key, which works for a private
  repository. User installs (`install.sh`, `install.ps1`, `dalan.mjs`) already take everything from the Dalan server
  (DEL-09). No branch protection, rulesets or Pages are used.
- No new setting.
