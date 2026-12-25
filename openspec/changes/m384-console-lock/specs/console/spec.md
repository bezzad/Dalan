## ADDED Requirements

### Requirement: CON-467 Every request needs the passkey's time
With `auth dalan` the console SHALL answer a request only when it carries `X-Dalan-Auth-Time` (SITE-37) with a whole number above 0; otherwise 401. This SHALL hold for the page, its files, the API, streams and uploads, also with a good cookie and while the last answer of the public address (CON-26) still counts.

#### Scenario: The passkey is turned off
- **GIVEN** an open console with a good cookie
- **WHEN** the owner runs `dalan passkey off mypc` and the page sends its next request
- **THEN** it gets 401

#### Scenario: The owner with the passkey
- **WHEN** the owner opens the console, reads a stream, saves a setting and uploads a file
- **THEN** each request is answered

## MODIFIED Requirements

### Requirement: CON-26 Behind Dalan's passkey
With `auth dalan` the console SHALL answer only a request from the local agent (CON-85) forwarded for its `url` after a passkey check (CON-467), while that site still sends a visitor to Dalan's passkey page (SITE-29); otherwise 401.

#### Scenario: Wrong host
- **WHEN** a request is forwarded for another host
- **THEN** it gets 401

### Requirement: CON-85 The agent proves itself
The agent SHALL make a random secret at each start, keep it only in memory, and add it as the header
`X-Dalan-Console-Agent` to every request it forwards to its console site (replacing one a visitor sent); it SHALL add
it to no other site. With `auth dalan`, only a loopback request with that header SHALL count as from the local agent,
on every system. So a console run by hand in its own process (`dalan console serve`) SHALL refuse every request there.

#### Scenario: A visitor's own header
- **WHEN** a visitor sends `X-Dalan-Console-Agent: guess`
- **THEN** the console gets the agent's value, not `guess`

#### Scenario: Another program on the PC
- **WHEN** another program, also one of the same user, connects to the console's port with no header or a wrong one
- **THEN** it gets 401 "not from the local Dalan agent"
