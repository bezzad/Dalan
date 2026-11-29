## ADDED Requirements

### Requirement: CLI-129 Kiri in the site guide
The device picker of `/guide/site` (CLI-111) SHALL have Kiri after Docker (owner, 2026-11-29). Kiri SHALL build the same image from Dalan's own `agent.Dockerfile` and run it with the same flags as Docker, with the `kiri` command in place of `docker`. Its note SHALL say to install Kiri first from its own site. Step 4 SHALL say the restart policy keeps it online and its log is `kiri logs dalan`.

#### Scenario: Kiri commands
- **WHEN** a builder picks Kiri in `/guide/site` with the port 8080 and the name `shop`
- **THEN** step 1 is `kiri build -t dalan <site>/agent.Dockerfile`, and step 3 is `kiri run -d --name dalan --restart unless-stopped --network host -v dalan:/data dalan http 8080 --name shop`
