## ADDED Requirements

### Requirement: AGT-20 The agent's own headers
A site in the config file MAY have `headers`: the agent SHALL add them to every visitor request of that site, after dropping the visitor's headers of the same names, and SHALL never send them to Dalan. A value `@<file>` SHALL be the trimmed text of that file (`~/` is the home folder). A header the agent may not set SHALL stop it at start with a message. `dalan http` SHALL keep a site's saved headers.

#### Scenario: Only the agent's value reaches the app
- **GIVEN** `mysite` has `"headers": {"X-App-Key": "@~/app-key"}` and the file holds `s3cret`
- **WHEN** a visitor sends `X-App-Key: a guess`
- **THEN** the app gets `X-App-Key: s3cret` only

#### Scenario: A header the agent may not set
- **WHEN** a site's headers have `Host`, `Content-Length`, `Transfer-Encoding`, `Connection`, `Upgrade` or `Cookie`, a name starting with `X-Dalan-` or `X-Forwarded-`, an empty or multi-line value, or a file that cannot be read
- **THEN** the agent stops at start and says which site and header

### Requirement: AGT-21 The agent never hangs
A WebSocket connect that gets no answer in 20 seconds SHALL fail, and a WebSocket with no answer to a ping for 20 seconds SHALL count as lost, so the agent connects again (AGT-06). After a loss, the agent SHALL write `Online again.` when its sites are back.

#### Scenario: A silent network
- **GIVEN** a port that takes the TCP connection and never answers
- **WHEN** the agent connects its WebSocket there
- **THEN** the connect fails after about 20 seconds

#### Scenario: Back after a loss
- **WHEN** the server ends the agent's session and the agent opens a new one
- **THEN** its output has `Online again.`

### Requirement: AGT-22 A proxy for a network that blocks Dalan
The config file MAY have `proxy` (`http`, `https`, `socks4`, `socks4a` or `socks5` address); the agent SHALL reach Dalan through it for every call and the WebSocket. Without it the system's proxy SHALL be used, as before. Any other value SHALL stop the agent with a message. When Dalan cannot be reached, the agent SHALL say once per run how to set a proxy.

#### Scenario: Dalan cannot be reached
- **WHEN** the agent fails to reach Dalan three times
- **THEN** its output has the proxy hint exactly once

### Requirement: AGT-23 Status names the sites this computer does not serve
`dalan status` SHALL add to the line of each site of the account that is not in this computer's config file: `(not on this computer: dalan http <port> --name <site>)`.

#### Scenario: A site made in My apps
- **GIVEN** the builder has `mysite`, served by this computer, and `shop`, made in My apps
- **WHEN** they run `dalan status`
- **THEN** the line of `shop` ends with `(not on this computer: dalan http <port> --name shop)` and the line of `mysite` does not
