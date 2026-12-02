## ADDED Requirements

### Requirement: AGT-29 Install from the sites domain
`/install.sh`, `/install.ps1`, `/agent.Dockerfile` and `/downloads/<file>` on the root host of the sites domain (`Sites:DemoHost`, which is the sites domain itself in production) SHALL serve the same files as AGT-10, with that host's address in the scripts, so a first install needs no international internet (DEL-09) and no second domain. Dalan's own address (AGT-10) keeps them too.

#### Scenario: Install
- **WHEN** a user runs `curl -fsSL https://dalans.ir/install.sh | sh`
- **THEN** the script downloads the agent from `https://dalans.ir/downloads/`, and that address serves the file
