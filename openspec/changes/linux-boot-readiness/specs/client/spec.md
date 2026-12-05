## ADDED Requirements

### Requirement: CLI-178 Linux workload startup
The site and bot guides SHALL cover startup without login in Persian and English. The site guide SHALL distinguish Agent readiness from the local application's startup and the result of a request from another device. Docker and Kiri instructions SHALL distinguish the container restart policy from engine startup. The console guide SHALL refer to the same Agent readiness instructions.

#### Scenario: A site or bot owner checks the workload after boot

- **WHEN** the owner opens either guide in Persian or English
- **THEN** it explains how to start the workload, and how to verify the site's response or an actual bot reply before signing in to the host


## MODIFIED Requirements

### Requirement: CLI-148 A token or key fills every command after it
A token or key SHALL be masked in interactive commands that use it, and SHALL stay in memory when following the corresponding guide from a bot's page. The bot service setup SHALL accept the token through a hidden prompt into a private file, and SHALL reference the file from the unit. It SHALL display no token in the service commands or status. The startup command SHALL follow the chosen library.

#### Scenario: The keep-running file

- **GIVEN** the owner has chosen a bot and a library in the guide
- **WHEN** the startup commands are shown
- **THEN** the unit refers to a private token file and uses the chosen library's start command without exposing the token

#### Scenario: From the bot's page
- **GIVEN** a builder made a new token on `/bots/mofidbot`
- **WHEN** they press "Step by step" on that page
- **THEN** `/guide/bot?bot=mofidbot` opens with `@mofidbot` chosen and its token in step 2, with no "Replace token"

### Requirement: CLI-129 Kiri in the site guide
The device picker of `/guide/site` (CLI-111) SHALL have Kiri after Docker (owner, 2026-11-29). Kiri SHALL build the same image from Dalan's own `agent.Dockerfile` and run it with the same flags as Docker, with the `kiri` command in place of `docker`. Its note SHALL say to install Kiri first from its own site. Step 4 SHALL explain that the restart policy requires the engine to start first, advise checking engine startup separately, and show `kiri logs dalan`.

#### Scenario: Kiri commands
- **WHEN** a builder picks Kiri in `/guide/site` with the port 8080 and the name `shop`
- **THEN** step 1 is `kiri build -t dalan <site>/agent.Dockerfile`, and step 3 is `kiri run -d --name dalan --restart unless-stopped --network host -v dalan:/data dalan http 8080 --name shop`
