## ADDED Requirements

### Requirement: AGT-18 Raspberry Pi and Docker
The agent SHALL be built for ARM64 Linux (`dalan-linux-arm64`, a Raspberry Pi with a 64-bit system), and `install.sh` SHALL take it. A 32-bit ARM system SHALL be told to install the 64-bit one. `GET /agent.Dockerfile` SHALL build an image of the agent from this server's own files, with its settings in `/data`.

#### Scenario: Raspberry Pi
- **WHEN** a user runs the install line on a Raspberry Pi with the 64-bit system
- **THEN** the script downloads `dalan-linux-arm64`

#### Scenario: 32-bit
- **WHEN** a user runs it on `armv7l`
- **THEN** it says to install the 64-bit Raspberry Pi OS and downloads nothing

#### Scenario: Docker
- **WHEN** someone asks for `/agent.Dockerfile` on `https://dalan.test`
- **THEN** it has `https://dalan.test/downloads/dalan-linux-${TARGETARCH}` and `ENTRYPOINT ["dalan"]`, and `/downloads/dalan-linux-amd64` gives the x64 file
