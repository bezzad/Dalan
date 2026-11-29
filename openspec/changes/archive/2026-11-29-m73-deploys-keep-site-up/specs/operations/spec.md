## ADDED Requirements

### Requirement: OPS-22 Visitors wait during a restart
While Dalan is not running or its `/ready` does not answer 200, the front proxy SHALL hold each request (any method) and send it to Dalan as soon as it is ready, for at most `DALAN_UPSTREAM_WAIT` (start `60s`, more than `Dalan:ShutdownTimeoutSeconds`). The proxy SHALL ask `/ready` every second straight on the upstream address, never through a public host, so OPS-06 stays. Only one Dalan process runs at a time.

#### Scenario: Request during a restart
- **GIVEN** Dalan is stopped
- **WHEN** a visitor sends a request and Dalan starts 2 s later
- **THEN** the visitor gets Dalan's 200, not 502 or 503

#### Scenario: Started but not ready
- **GIVEN** Dalan runs and `/ready` answers 503
- **WHEN** a visitor sends a request
- **THEN** Dalan gets no request until `/ready` answers 200, and then the visitor gets 200

### Requirement: OPS-23 The build cannot freeze the server
`dalan-pull.service` SHALL run with `MemoryHigh=2G`, `MemoryMax=2560M`, `MemorySwapMax=0`, `CPUWeight=20` and `OOMScoreAdjust=500`; `dalan.service` SHALL have `OOMScoreAdjust=-500`. `pull-deploy.sh` SHALL build with `MSBUILDDISABLENODEREUSE=1`, `DOTNET_CLI_USE_MSBUILD_SERVER=0` and `UseSharedCompilation=false`, so no build server stays in memory after the build. A build that goes over `MemoryMax` is killed, and the running release stays (OPS-16).

#### Scenario: The units
- **WHEN** setup installs the units with `PULL_DEPLOY=1`
- **THEN** `dalan-pull.service` has the memory cap, `CPUWeight=20` and `OOMScoreAdjust=500`, and `dalan.service` has `OOMScoreAdjust=-500`

#### Scenario: No build servers
- **WHEN** `pull-deploy.sh` runs the build
- **THEN** the build sees `MSBUILDDISABLENODEREUSE=1`, `DOTNET_CLI_USE_MSBUILD_SERVER=0` and `UseSharedCompilation=false`
