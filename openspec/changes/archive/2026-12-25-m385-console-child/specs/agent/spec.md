## ADDED Requirements

### Requirement: AGT-38 The console runs as its own program
For a console site `dalan run` SHALL run its own file as `console start --tunnel` (contract v1, `docs/CONSOLE-CONTRACT.md`). The first line on its stdin SHALL carry a new random 256-bit proof, which SHALL be nowhere else but in the header `X-Tunnel-Proof` of a request to the console. `dalan` SHALL send it visitor requests only between its `ready` event and `stopped` or its end, at the port of that event; at any other time the visitor SHALL get the page "does not answer".

#### Scenario: Before ready
- **WHEN** a visitor's request comes while the console starts, or after its `stopped`
- **THEN** nothing connects to the console's port, and the visitor gets status 502

#### Scenario: Another contract
- **WHEN** the console's `ready` names another contract version
- **THEN** `dalan` ends it, says so and sends it nothing

#### Scenario: A console set up before this version
- **GIVEN** a config whose console site has no `host`
- **WHEN** the tunnel opens
- **THEN** the host is taken from the site's address and saved, and the console starts with it

### Requirement: AGT-39 The console's life under dalan
The console's stdin SHALL stay open while `dalan` lives; when `dalan` stops it SHALL close it and end a console that is not gone in `stop_wait` seconds. After exit code 2 the console SHALL stay off; after any other but 0 it SHALL start again after `first_wait` seconds (1), doubling to `max_wait` (30). The times are `console_times` of the config file. The other sites SHALL stay online through all of it.

#### Scenario: A crash
- **GIVEN** a console site and the site `shop`
- **WHEN** the console is killed
- **THEN** `shop` goes on answering, and the console answers again after the pause, with a new proof

#### Scenario: The console cannot start
- **WHEN** the console exits with code 2
- **THEN** `dalan` says so once, does not start it again, and the other sites stay online

#### Scenario: An update waits for work
- **GIVEN** a downloaded update that the server offered
- **WHEN** the console answers `busy`, or does not answer in `busy_wait` seconds
- **THEN** `dalan` keeps running and asks again later (CON-67)

#### Scenario: The console installs an update
- **GIVEN** the launcher runs `dalan`
- **WHEN** the console exits after its Check for update (CON-53)
- **THEN** `dalan` ends too, with the code that makes the launcher switch

## MODIFIED Requirements

### Requirement: AGT-20 The agent's own headers
A site in the config file MAY have `headers`: the agent SHALL add them to every visitor request of that site, after dropping the visitor's headers of the same names, and SHALL never send them to Dalan. A value `@<file>` SHALL be the trimmed text of that file (`~/` is the home folder). A header the agent may not set SHALL stop it at start with a message. `dalan http` SHALL keep a site's saved headers.

#### Scenario: Only the agent's value reaches the app
- **GIVEN** `mysite` has `"headers": {"X-App-Key": "@~/app-key"}` and the file holds `s3cret`
- **WHEN** a visitor sends `X-App-Key: a guess`
- **THEN** the app gets `X-App-Key: s3cret` only

#### Scenario: A header the agent may not set
- **WHEN** a site's headers have `Host`, `Content-Length`, `Transfer-Encoding`, `Connection`, `Upgrade`, `Cookie` or `X-Tunnel-Proof`, a name starting with `X-Dalan-` or `X-Forwarded-`, an empty or multi-line value, or a file that cannot be read
- **THEN** the agent stops at start and says which site and header
